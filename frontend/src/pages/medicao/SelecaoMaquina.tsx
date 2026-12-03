// Tela inicial da Medição: seleciona linha e máquina, depois abre o modal de configuração
// da sessão (forma de coleta, velocidade nominal/sobrevelocidade herdadas da linha,
// produção até então, campos extras a coletar, valores iniciais e previsão de término).
// Máquinas com medeProducao=false pulam velocidade/sobrevelocidade/produção inicial —
// não faz sentido pedir esses dados de uma máquina sem contador de produção.
// Na forma "Semi Auto" o conteúdo do modal é o ConfigurarSemiAuto (WISE, canais, sensores):
// a coleta é iniciada ali mesmo e a tela volta para a seleção, pronta para iniciar outra.
// Na forma "Automático" é o ConfigurarAutomatico (tabela de PLC, IP, DB, teste de leitura), do mesmo jeito.
import { useEffect, useState } from 'react'
import { useAuth } from '../../contexts/AuthContext'
import { linhaService } from '../../services/linhaService'
import { configuracaoService, type CampoMaquinaDto } from '../../services/configuracaoService'
import type { Linha, MaquinaLinha } from '../../types'
import Switch from '../../components/Switch'
import ConfigurarSemiAuto from './ConfigurarSemiAuto'
import ConfigurarAutomatico from './ConfigurarAutomatico'
import { useParametroUrl } from '../../hooks/useParametroUrl'
import { btnPrimary, btnSecondarySm, btnToggle } from '../../styles/buttons'
import { inputMdFull, label } from '../../styles/inputs'
import { modalOverlay, modalPanel, modalHeader, modalTitle, modalSubtitle, modalBody, modalFooter } from '../../styles/modals'
import { cardPadded } from '../../styles/cards'
import Carregando from '../../components/Carregando'

interface Props {
  onIniciar: (
    maquina: MaquinaLinha,
    linha: Linha,
    leiturasIniciais: Record<string, number>,
    params: {
      velocidadeNominal: number
      sobreVelocidade: number
      previsaoTermino: string | null
      tipoColeta: string
      campoMaquinaIds: string[]
    }
  ) => void
  // Uma coleta IoT foi iniciada por aqui (a tabela de medições em andamento recarrega)
  onMudou?: () => void
  loading?: boolean
}

type TipoColeta = 'Manual' | 'SemiAutomatico' | 'Automatico'

export default function SelecaoMaquina({ onIniciar, onMudou, loading: loadingExterno }: Props) {
  const { clienteId, linhaId } = useAuth()
  const [linhas, setLinhas] = useState<Linha[]>([])
  // A linha é a escolhida no topo (cliente · linha); aqui só se escolhe a máquina
  const linhaSelecionada = linhas.find(l => l.id === linhaId) ?? null
  const [maquinaSelecionada, setMaquinaSelecionada] = useState<MaquinaLinha | null>(null)
  const [loadingLinhas, setLoadingLinhas] = useState(false)
  // "Configurar medição" aberto fica na URL (?configurar=<máquina>) para o F5 reabri-lo.
  const [configurarUrl, setConfigurarUrl] = useParametroUrl('configurar')
  const modalOpen = configurarUrl !== null && maquinaSelecionada?.id === configurarUrl
  const setModalOpen = (aberto: boolean) => setConfigurarUrl(aberto && maquinaSelecionada ? maquinaSelecionada.id : null)
  const [recarregar, setRecarregar] = useState(0)
  const [sucesso, setSucesso] = useState<string | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)

  // Campos do modal de configuração
  const [velocidadeNominal, setVelocidadeNominal] = useState('')
  const [sobreVelocidade, setSobreVelocidade] = useState('0')
  const [previsaoTermino, setPrevisaoTermino] = useState('')
  const [tipoColeta, setTipoColeta] = useState<TipoColeta>('Manual')
  const [producaoInicial, setProducaoInicial] = useState('')

  // Campos de coleta extras da máquina
  const [camposDisponiveis, setCamposDisponiveis] = useState<CampoMaquinaDto[]>([])
  const [loadingCampos, setLoadingCampos] = useState(false)
  const [camposSelecionados, setCamposSelecionados] = useState<Set<string>>(new Set())
  const [valoresIniciaisExtras, setValoresIniciaisExtras] = useState<Record<string, string>>({})

  useEffect(() => {
    if (!clienteId) return
    async function carregar() {
      setLoadingLinhas(true)
      try {
        const data = await linhaService.getLinhasByCliente(clienteId!)
        setLinhas(data)

        // Depois do F5 com o "Configurar medição" aberto: seleciona a linha e a máquina de novo
        // (o modal reabre sozinho). Se a máquina já está em medição, só fecha.
        const configurar = new URLSearchParams(window.location.search).get('configurar')
        if (configurar) {
          const linha = data.find(l => l.maquinas.some(m => m.id === configurar))
          const maquina = linha?.maquinas.find(m => m.id === configurar)
          if (linha && maquina && !maquina.sessaoAtiva) {
            selecionarMaquina(maquina)
          } else {
            setConfigurarUrl(null)
          }
        }
      } finally {
        setLoadingLinhas(false)
      }
    }
    carregar()
  }, [clienteId, recarregar, setConfigurarUrl])

  function handleMaquinaChange(maquinaId: string) {
    selecionarMaquina(linhaSelecionada?.maquinas.find(m => m.id === maquinaId) ?? null)
  }

  async function selecionarMaquina(maquina: MaquinaLinha | null) {
    setMaquinaSelecionada(maquina)
    if (maquina) {
      // Velocidade nominal e sobrevelocidade vêm pré-preenchidas da configuração da linha, mas são editáveis aqui
      setVelocidadeNominal(String(maquina.velocidadeNominal ?? ''))
      setSobreVelocidade(String(maquina.sobreVelocidade ?? 0))
      setPrevisaoTermino('')
      setProducaoInicial('')
      setTipoColeta('Manual')
      setCamposSelecionados(new Set())
      setValoresIniciaisExtras({})

      setLoadingCampos(true)
      try {
        const campos = await configuracaoService.getCamposMaquina(maquina.maquinaId)
        setCamposDisponiveis(campos.filter(c => c.ativo))
      } finally {
        setLoadingCampos(false)
      }
    }
  }

  function handleAbrirModal() {
    setSucesso(null)
    setAviso(null)
    setModalOpen(true)
  }

  // Coleta IoT iniciada: volta para a seleção (dá para iniciar outra máquina).
  function handleColetaIniciada(mensagem: string, avisoIniciar?: string | null) {
    setModalOpen(false)
    setSucesso(mensagem)
    setAviso(avisoIniciar ?? null)
    setMaquinaSelecionada(null)
    setRecarregar(r => r + 1)
    onMudou?.()
  }

  function toggleCampo(campoId: string) {
    setCamposSelecionados(prev => {
      const novo = new Set(prev)
      if (novo.has(campoId)) {
        novo.delete(campoId)
        setValoresIniciaisExtras(v => {
          const copia = { ...v }
          delete copia[campoId]
          return copia
        })
      } else {
        novo.add(campoId)
      }
      return novo
    })
  }

  function handleValorInicialExtra(campoId: string, valor: string) {
    setValoresIniciaisExtras(prev => ({ ...prev, [campoId]: valor }))
  }

  function handleConfirmar() {
    if (!maquinaSelecionada || !linhaSelecionada) return

    // Converte a hora escolhida (HH:MM) para um ISO completo. Se já passou hoje, assume amanhã.
    let previsaoISO: string | null = null
    if (previsaoTermino) {
      const hoje = new Date()
      const [hh, mm] = previsaoTermino.split(':').map(Number)
      const dt = new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate(), hh, mm, 0)
      if (dt <= new Date()) dt.setDate(dt.getDate() + 1)
      previsaoISO = dt.toISOString()
    }

    const leiturasIniciais: Record<string, number> = {}
    if (maquinaSelecionada.medeProducao) {
      leiturasIniciais.producao = Number(producaoInicial) || 0
    }
    for (const campoId of camposSelecionados) {
      leiturasIniciais[campoId] = Number(valoresIniciaisExtras[campoId]) || 0
    }

    onIniciar(
      maquinaSelecionada,
      linhaSelecionada,
      leiturasIniciais,
      {
        velocidadeNominal: Number(velocidadeNominal) || 0,
        sobreVelocidade: Number(sobreVelocidade) || 0,
        previsaoTermino: previsaoISO,
        tipoColeta,
        campoMaquinaIds: Array.from(camposSelecionados),
      }
    )
    setModalOpen(false)
  }

  const podeAbrirModal = !!maquinaSelecionada && !maquinaSelecionada.sessaoAtiva && !loadingExterno
  // Sem contador de produção, não há velocidade nominal pra validar. A previsão de término é
  // obrigatória na medição Manual: é ela que encerra uma medição esquecida aberta.
  const podeConfirmar = (maquinaSelecionada?.medeProducao
    ? !!velocidadeNominal && Number(velocidadeNominal) > 0
    : true) && !!previsaoTermino

  // Seletor "Forma de medição" — compartilhado entre o conteúdo Manual, o IoT e o Automático.
  const seletorForma = (
    <div>
      <label className="text-xs text-texto-2 mb-2 block">Forma de medição</label>
      <div className="grid grid-cols-3 gap-2">
        {(['Manual', 'SemiAutomatico', 'Automatico'] as TipoColeta[]).map(t => (
          <button
            key={t}
            onClick={() => setTipoColeta(t)}
            className={btnToggle(tipoColeta === t, 'blue')}
          >
            {t === 'Manual' ? 'Manual' : t === 'SemiAutomatico' ? 'IoT' : 'Automático'}
          </button>
        ))}
      </div>
    </div>
  )

  return (
    <>
      <div className="w-full max-w-3xl mx-auto mt-8 px-4">
        <div className={`${cardPadded} !p-8`}>
          <h2 className="text-lg font-medium text-texto mb-6">Nova medição</h2>

          {sucesso && (
            <div className="bg-green-50 dark:bg-green-950 border border-green-200 dark:border-green-800 px-3 py-2 mb-4 text-xs text-green-700 dark:text-green-400">
              {sucesso} Acompanhe pelo Overview.
            </div>
          )}
          {aviso && (
            <div className="bg-amber-50 dark:bg-amber-950 border border-amber-200 dark:border-amber-800 px-3 py-2 mb-4 text-xs text-amber-700 dark:text-amber-400">
              {aviso} A medição começou normalmente e a produção fica certa do mesmo jeito.
            </div>
          )}

          {/* Máquina */}
          <div className="flex flex-col gap-2 mb-6">
            <label className={`${label} !text-sm`}>Máquina</label>
            <select
              value={maquinaSelecionada?.id ?? ''}
              onChange={e => handleMaquinaChange(e.target.value)}
              disabled={!linhaSelecionada || loadingLinhas}
              className={`${inputMdFull} !h-12 !text-base`}
            >
              <option value="">{loadingLinhas ? 'Carregando...' : 'Selecionar máquina'}</option>
              {linhaSelecionada?.maquinas
                .sort((a, b) => a.ordem - b.ordem)
                .map(m => (
                  <option key={m.id} value={m.id} disabled={m.sessaoAtiva}>
                    {m.maquinaNome}{m.sessaoAtiva ? (m.acompanhamentoId ? ' (coleta automática)' : ' (sessão ativa)') : ''}{m.critica ? ' ★' : ''}
                  </option>
                ))}
            </select>
          </div>

          {/* Sessão ativa */}
          {maquinaSelecionada?.sessaoAtiva && (
            <div className="bg-amber-50 dark:bg-amber-950 border border-amber-200 dark:border-amber-800 px-3 py-2 mb-4 text-xs text-amber-700 dark:text-amber-400">
              Esta máquina já possui uma sessão ativa no momento.
            </div>
          )}

          <button onClick={handleAbrirModal} disabled={!podeAbrirModal} className={`w-full ${btnPrimary} !h-12 !text-base`}>
            {loadingExterno ? 'Iniciando...' : 'Configurar medição'}
          </button>
        </div>
      </div>

      {/* Modal de configuração */}
      {modalOpen && maquinaSelecionada && (
        <div className={modalOverlay}>
          <div className={`${modalPanel} w-[680px] max-h-[90vh]`}>

            <div className={modalHeader}>
              <p className={modalTitle}>Configurar medição</p>
              <p className={modalSubtitle}>{maquinaSelecionada.maquinaNome}</p>
            </div>

            {tipoColeta === 'SemiAutomatico' ? (
              <ConfigurarSemiAuto
                key={maquinaSelecionada.id}
                maquina={maquinaSelecionada}
                seletorForma={seletorForma}
                onCancelar={() => setModalOpen(false)}
                onIniciada={handleColetaIniciada}
              />
            ) : tipoColeta === 'Automatico' ? (
              <ConfigurarAutomatico
                key={maquinaSelecionada.id}
                maquina={maquinaSelecionada}
                seletorForma={seletorForma}
                onCancelar={() => setModalOpen(false)}
                onIniciada={handleColetaIniciada}
              />
            ) : (
            <>
            <div className={modalBody}>
              {seletorForma}

              {/* Velocidade — só faz sentido se a máquina mede produção */}
              {maquinaSelecionada.medeProducao && (
                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <label className={label}>Velocidade nominal (prod/h)</label>
                    <input
                      type="number" min="0"
                      value={velocidadeNominal}
                      onChange={e => setVelocidadeNominal(e.target.value)}
                      placeholder="Ex: 1200"
                      className={inputMdFull}
                    />
                  </div>
                  <div>
                    <label className={label}>Sobre velocidade (%)</label>
                    <input
                      type="number" min="0" max="100"
                      value={sobreVelocidade}
                      onChange={e => setSobreVelocidade(e.target.value)}
                      placeholder="Ex: 10"
                      className={inputMdFull}
                    />
                  </div>
                </div>
              )}

              {/* Produção inicial — só faz sentido se a máquina mede produção */}
              {maquinaSelecionada.medeProducao && (
                <div>
                  <label className={label}>Produção até então</label>
                  <input
                    type="number" min="0"
                    value={producaoInicial}
                    onChange={e => setProducaoInicial(e.target.value)}
                    placeholder="Leitura atual do contador"
                    className={inputMdFull}
                  />
                </div>
              )}

              {/* Campos a coletar — escolha primeiro o quê medir */}
              <div>
                <label className="text-xs text-texto-2 mb-2 block">Campos a coletar</label>

                {/* Produção fixo — só aparece se a máquina mede produção */}
                {maquinaSelecionada.medeProducao && (
                  <div className="flex items-center justify-between gap-2 py-1.5">
                    <span className="text-xs text-texto">
                      Produção <span className="text-[10px] text-texto-3">(sempre coletado)</span>
                    </span>
                    <Switch checked disabled />
                  </div>
                )}

                {loadingCampos ? (
                  <Carregando tamanho={16} className="mt-1" />
                ) : camposDisponiveis.length === 0 ? (
                  <p className="text-xs text-texto-3 mt-1">Nenhum campo extra cadastrado para esta máquina</p>
                ) : (
                  camposDisponiveis.map(c => (
                    <div key={c.id} className="flex items-center justify-between gap-2 py-1.5">
                      <span className="text-xs text-texto">
                        {c.nome} {c.unidade && <span className="text-texto-3">({c.unidade})</span>}
                      </span>
                      <Switch checked={camposSelecionados.has(c.id)} onChange={() => toggleCampo(c.id)} />
                    </div>
                  ))
                )}
              </div>

              {/* Leituras iniciais dos campos extras selecionados — só depois de escolher o quê medir */}
              {camposDisponiveis
                .filter(c => camposSelecionados.has(c.id))
                .map(c => (
                  <div key={c.id}>
                    <label className={label}>
                      {c.nome} até então {c.unidade && `(${c.unidade})`}
                    </label>
                    <input
                      type="number"
                      value={valoresIniciaisExtras[c.id] ?? ''}
                      onChange={e => handleValorInicialExtra(c.id, e.target.value)}
                      placeholder="Leitura atual"
                      className={inputMdFull}
                    />
                  </div>
                ))}

              {/* Previsão de término */}
              <div>
                <label className={label}>Previsão de término *</label>
                <input
                  type="time"
                  value={previsaoTermino}
                  onChange={e => setPrevisaoTermino(e.target.value)}
                  className={inputMdFull}
                  required
                />
                <p className="text-[10px] text-texto-3 mt-1">
                  Obrigatória. Ao atingir este horário, a medição será finalizada automaticamente após 5 minutos
                </p>
              </div>
            </div>

            <div className={modalFooter}>
              <button onClick={() => setModalOpen(false)} className={btnSecondarySm}>
                Cancelar
              </button>
              <button onClick={handleConfirmar} disabled={!podeConfirmar || !!loadingExterno} className={btnPrimary}>
                {loadingExterno ? 'Iniciando...' : 'Iniciar medição'}
              </button>
            </div>
            </>
            )}
          </div>
        </div>
      )}
    </>
  )
}