import { useState, useEffect } from 'react'
import type { Linha, MaquinaLinha } from '../../types'
import { sessaoService, type SessaoDto } from '../../services/sessaoService'
import { producaoService } from '../../services/producaoService'
import { leituraExtraService } from '../../services/leituraExtraService'
import { ehFalhaDeRede } from '../../services/api'
import { ehIdLocal, traduzirId } from '../../services/fila'
import { marcarSemConexao } from '../../services/conexaoServidor'
import { useAuth } from '../../contexts/AuthContext'
import SelecaoMaquina from './SelecaoMaquina'
import TelaMedicao from './TelaMedicao'
import MedicoesEmAndamento from './MedicoesEmAndamento'
import { tabButton } from '../../styles/tables'
import { useSearchParams } from 'react-router-dom'

interface SessaoAtiva {
  maquina: MaquinaLinha
  linha: Linha
  sessao: SessaoDto
  leiturasIniciais: Record<string, number>
}

const STORAGE_KEY = 'sessaoAtiva'
const ESTADO_MEDICAO_KEY = 'estadoMedicao'

/** A medição guardada neste computador (a tela de Medição salva a cada mudança). */
function lerSessaoGuardada(): SessaoAtiva | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    return raw ? JSON.parse(raw) as SessaoAtiva : null
  } catch { return null }
}

export default function Medicao() {
  const { clienteId } = useAuth()
  const [sessaoAtiva, setSessaoAtiva] = useState<SessaoAtiva | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [restaurando, setRestaurando] = useState(true)
  // Abas como nas Configurações: "Medição atual" (com medição manual própria) ou "Nova medição",
  // e "Medições em andamento" (todas as da linha do topo, com quem iniciou e o Finalizar).
  // A aba fica na URL (?aba=) para o F5.
  const [params, setParams] = useSearchParams()
  const abaAtiva: 'atual' | 'andamento' = params.get('aba') === 'andamento' ? 'andamento' : 'atual'
  const setAbaAtiva = (aba: 'atual' | 'andamento') => setParams(aba === 'atual' ? {} : { aba }, { replace: true })
  const [versaoAndamento, setVersaoAndamento] = useState(0)

  // Ao entrar na tela, pergunta ao SERVIDOR (não só ao navegador) se o usuário tem uma sessão
  // ativa pendente — sobrevive a reiniciar o servidor, trocar de dispositivo ou limpar o navegador.
  // A sessão pode pertencer a um cliente DIFERENTE do que está selecionado no momento (Admin/
  // Desenvolvedor trocam de cliente livremente) — por isso montamos linha/máquina direto da
  // resposta do backend, sem depender de buscar as linhas do cliente atualmente selecionado.
  useEffect(() => {
    async function restaurar() {
      if (!clienteId) { setRestaurando(false); return }

      // Medição iniciada sem servidor e que ainda não chegou lá: o servidor não sabe dela, então
      // ela vem do que está guardado aqui (a fila a envia quando a conexão voltar).
      const guardada = lerSessaoGuardada()
      if (guardada && ehIdLocal(guardada.sessao.id) && ehIdLocal(traduzirId(guardada.sessao.id))) {
        setSessaoAtiva(guardada)
        setRestaurando(false)
        return
      }

      try {
        let ativa
        try {
          ativa = await sessaoService.getSessaoAtivaDoUsuario()
        } catch (e) {
          // Sem servidor agora: a medição guardada aqui continua (os apontamentos vão para a fila).
          if (!ehFalhaDeRede(e) || !guardada) throw e
          marcarSemConexao()
          setSessaoAtiva(guardada)
          return
        }
        if (!ativa) { setRestaurando(false); return }

        const linha: Linha = {
          id: ativa.linhaId,
          clienteId: '',
          nome: ativa.linhaNome,
          ativo: true,
          maquinas: [],
        }

        const maquina: MaquinaLinha = {
          id: ativa.maquinaLinhaId,
          linhaId: ativa.linhaId,
          maquinaId: ativa.maquinaId,
          maquinaNome: ativa.maquinaNome,
          tipoColeta: 'Manual',
          velocidadeNominal: ativa.velocidadeNominal,
          sobreVelocidade: ativa.sobreVelocidade ?? 0,
          critica: ativa.critica,
          medeProducao: ativa.medeProducao,
          ordem: 0,
          ativo: true,
          status: 'Rodando',
          oee: null,
          sessaoAtiva: true,
          sessaoAtivaId: ativa.sessaoId,
          ultimaSessaoFim: null,
          // Só o card do Overview usa; aqui a máquina é montada para a tela de Medição
          producao: 0,
          refugo: 0,
          tempoRodandoMs: 0,
          tempoParadoMs: 0,
        }

        const leituras = ativa.leituras.map(l => ({
          hora: new Date(l.hora).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }),
          valor: l.producao !== null ? String(l.producao) : '',
          inicial: l.inicial,
          extras: Object.fromEntries(Object.entries(l.extras).map(([k, v]) => [k, String(v)])),
        }))

        const estadoDetalhado = {
          sessaoId: ativa.sessaoId,
          status: ativa.status,
          leituras,
          segundosTotalParado: Math.floor(ativa.segundosTotalParadoMs / 1000),
          paradaAtiva: ativa.paradaAtivaId ? {
            id: ativa.paradaAtivaId,
            sessaoId: ativa.sessaoId,
            motivoId: null,
            inicio: ativa.paradaAtivaInicio,
            fim: null,
            fotoPath: null,
          } : null,
          leiturasSalvas: leituras.map(l => l.hora),
        }
        localStorage.setItem(ESTADO_MEDICAO_KEY, JSON.stringify(estadoDetalhado))

        const sessaoDto: SessaoDto = {
          id: ativa.sessaoId,
          maquinaLinhaId: ativa.maquinaLinhaId,
          usuarioId: '',
          inicio: ativa.inicio,
          fim: null,
          previsaoTermino: ativa.previsaoTermino,
          status: 'EmAndamento',
          tipoColeta: 'Manual',
          velocidadeNominal: ativa.velocidadeNominal,
          sobreVelocidade: ativa.sobreVelocidade,
          camposSelecionados: ativa.camposSelecionados,
        }

        const novaSessaoAtiva: SessaoAtiva = { maquina, linha, sessao: sessaoDto, leiturasIniciais: {} }
        localStorage.setItem(STORAGE_KEY, JSON.stringify(novaSessaoAtiva))
        setSessaoAtiva(novaSessaoAtiva)
      } catch (e) {
        console.error('[restaurar] ERRO:', e)
      } finally {
        setRestaurando(false)
      }
    }
    restaurar()
  }, [clienteId])

  async function handleIniciar(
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
  ) {
    setErro(null)
    setLoading(true)
    try {
      const sessao = await sessaoService.abrir({
        maquinaLinhaId: maquina.id,
        velocidadeNominal: params.velocidadeNominal,
        sobreVelocidade: params.sobreVelocidade,
        previsaoTermino: params.previsaoTermino,
        tipoColeta: params.tipoColeta,
        campoMaquinaIds: params.campoMaquinaIds,
      })
      // A leitura inicial (o contador e os campos extras no momento do início) vai para o
      // servidor como a primeira leitura da sessão, na hora do início: é dela que a produção
      // do turno ("última − inicial") parte. Antes ficava só na tela, e a primeira hora de
      // produção se perdia no cálculo. Sem servidor, entra na fila atrás do iniciar.
      const inicio = new Date(sessao.inicio)
      const gravacoes: Promise<unknown>[] = []
      if (maquina.medeProducao && leiturasIniciais.producao !== undefined) {
        gravacoes.push(producaoService.registrar(sessao.id, leiturasIniciais.producao, 0, inicio))
      }
      for (const [campoId, valor] of Object.entries(leiturasIniciais)) {
        if (campoId !== 'producao') gravacoes.push(leituraExtraService.registrar(sessao.id, campoId, valor, inicio))
      }
      try {
        await Promise.all(gravacoes)
      } catch {
        // A medição já começou; a leitura inicial pode ser conferida na tela (o servidor
        // guarda as seguintes normalmente).
        console.error('Erro ao gravar a leitura inicial')
      }

      const nova: SessaoAtiva = { maquina, linha, sessao, leiturasIniciais }
      localStorage.setItem(STORAGE_KEY, JSON.stringify(nova))
      setSessaoAtiva(nova)
    } catch (e: unknown) {
      setErro(e instanceof Error ? e.message : 'Erro ao iniciar medição')
    } finally {
      setLoading(false)
    }
  }

  function handleFinalizar() {
    localStorage.removeItem(STORAGE_KEY)
    localStorage.removeItem(ESTADO_MEDICAO_KEY)
    setSessaoAtiva(null)
  }

  if (restaurando) {
    return (
      <div className="flex items-center justify-center h-48 text-sm text-texto-3">
        Carregando...
      </div>
    )
  }

  const abas = [
    { id: 'atual' as const, label: sessaoAtiva ? 'Medição atual' : 'Nova medição' },
    { id: 'andamento' as const, label: 'Medições em andamento' },
  ]

  return (
    <div className="flex flex-col h-full">
      <div className="border-b border-borda flex flex-shrink-0">
        {abas.map(aba => (
          <button key={aba.id} onClick={() => setAbaAtiva(aba.id)} className={tabButton(abaAtiva === aba.id)}>
            {aba.label}
          </button>
        ))}
      </div>

      {abaAtiva === 'andamento' ? (
        <div className="flex-1 overflow-auto p-4">
          <MedicoesEmAndamento versao={versaoAndamento} onFinalizada={() => setVersaoAndamento(v => v + 1)} />
        </div>
      ) : sessaoAtiva ? (
        <div className="flex-1 min-h-0">
          <TelaMedicao
            maquina={sessaoAtiva.maquina}
            linha={sessaoAtiva.linha}
            sessao={sessaoAtiva.sessao}
            leiturasIniciais={sessaoAtiva.leiturasIniciais}
            onFinalizar={handleFinalizar}
          />
        </div>
      ) : (
        <div className="flex-1 flex flex-col overflow-auto">
          {erro && (
            <div className="max-w-lg mx-auto mt-4 px-4">
              <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">
                {erro}
              </div>
            </div>
          )}
          <SelecaoMaquina onIniciar={handleIniciar} loading={loading} onMudou={() => setVersaoAndamento(v => v + 1)} />
        </div>
      )}
    </div>
  )
}
