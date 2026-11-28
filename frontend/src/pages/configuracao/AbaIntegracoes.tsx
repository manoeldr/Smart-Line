// Aba "Integrações" da tela de Configurações — só Administrador e Desenvolvedor.
// Comunicação com aplicações externas (a primeira é o sistema de visão). Dois blocos:
// as câmeras (o código de cada uma, em que ponto da linha está e como falar com o sistema
// de visão para ver a imagem e zerar) e as chaves de API que as aplicações externas usam para
// enviar dados ao SmartLine. A chave só aparece uma vez, ao ser gerada. Atualiza a cada 10 s.
import { useEffect, useState } from 'react'
import {
  integracoesService, visaoService,
  type ChaveApiDto, type ChaveApiGeradaDto, type EquipamentoVisaoDto,
} from '../../services/visaoService'
import { clienteService } from '../../services/clienteService'
import { linhaService } from '../../services/linhaService'
import { mensagemErro } from '../../services/api'
import { useParametroUrl } from '../../hooks/useParametroUrl'
import EquipamentoVisaoModal, { type LinhaParaCamera } from '../../modals/EquipamentoVisaoModal'
import ConfirmModal from '../../components/ConfirmModal'
import Carregando from '../../components/Carregando'
import { posicaoNaLinha } from '../visao/contadores'
import { tempoDesde, dataHora } from '../../utils/tempo'
import { btnPrimary, btnPrimarySm, btnSecondarySm, btnDangerSm } from '../../styles/buttons'
import { inputBase } from '../../styles/inputs'
import { cardPadded } from '../../styles/cards'
import { modalOverlayNested, modalPanel, modalHeader, modalTitle, modalSubtitle, modalBody, modalFooter } from '../../styles/modals'
import { table, tableHeadRow, tableHeadCell, tableBodyRow, tableBodyCell, tableBodyCellMuted, tableActionsCell } from '../../styles/tables'

const INTERVALO_MS = 10000
const ROTA_LEITURAS = '/api/v1/integracoes/visao/leituras'

const aviso = 'bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400'

// Todas as linhas de todos os clientes, para escolher onde a câmera está.
async function carregarLinhas(): Promise<LinhaParaCamera[]> {
  const clientes = await clienteService.getAll()
  const porCliente = await Promise.all(clientes.map(async cliente => {
    const linhas = await linhaService.getLinhasByCliente(cliente.id)
    return linhas.map(l => ({
      id: l.id,
      nome: l.nome,
      cliente: cliente.nome,
      maquinas: l.maquinas
        .filter(m => m.ativo)
        .sort((a, b) => a.ordem - b.ordem)
        .map(m => ({ id: m.id, nome: m.maquinaNome })),
    }))
  }))
  return porCliente.flat()
}

export default function AbaIntegracoes() {
  const [equipamentos, setEquipamentos] = useState<EquipamentoVisaoDto[]>([])
  // Câmeras sem comunicação agora (vem da mesma consulta das telas de Visão)
  const [semComunicacao, setSemComunicacao] = useState<Set<string>>(new Set())
  const [chaves, setChaves] = useState<ChaveApiDto[]>([])
  const [linhas, setLinhas] = useState<LinhaParaCamera[]>([])
  const [carregado, setCarregado] = useState(false)
  const [erro, setErro] = useState<string | null>(null)
  const [agora, setAgora] = useState(new Date())
  const [recarregar, setRecarregar] = useState(0)

  // Modais abertos na URL para o F5 reabri-los (?camera=nova ou o id; ?remover=; ?revogar=)
  const [cameraUrl, setCameraUrl] = useParametroUrl('camera')
  const [removerId, setRemoverId] = useParametroUrl('remover')
  const [revogarId, setRevogarId] = useParametroUrl('revogar')

  const [nomeChave, setNomeChave] = useState('')
  const [gerando, setGerando] = useState(false)
  const [erroChave, setErroChave] = useState<string | null>(null)
  // A chave recém-gerada, enquanto o aviso de "copie agora" está aberto. Não vai para a URL:
  // é a única vez que o texto dela existe na tela.
  const [gerada, setGerada] = useState<ChaveApiGeradaDto | null>(null)
  const [copiada, setCopiada] = useState(false)
  const [erroAcao, setErroAcao] = useState<string | null>(null)

  useEffect(() => {
    let ativo = true
    async function carregar() {
      try {
        const [eqs, situacoes, chs] = await Promise.all([
          integracoesService.equipamentos(), visaoService.situacao(), integracoesService.chaves(),
        ])
        if (!ativo) return
        setEquipamentos(eqs)
        setSemComunicacao(new Set(situacoes.filter(s => s.semComunicacao).map(s => s.id)))
        setChaves(chs)
        setAgora(new Date())
        setErro(null)
        setCarregado(true)
      } catch (e) {
        if (ativo) setErro(mensagemErro(e, 'Não foi possível carregar as integrações.'))
      }
    }
    carregar()
    const id = setInterval(carregar, INTERVALO_MS)
    return () => {
      ativo = false
      clearInterval(id)
    }
  }, [recarregar])

  // Linhas e máquinas mudam pouco: carregadas uma vez ao abrir a aba
  useEffect(() => {
    let ativo = true
    carregarLinhas().then(ls => { if (ativo) setLinhas(ls) }).catch(() => { /* o modal abre sem linhas para escolher */ })
    return () => { ativo = false }
  }, [])

  const emEdicao = cameraUrl && cameraUrl !== 'nova' ? equipamentos.find(e => e.id === cameraUrl) ?? null : null
  const modalCameraAberto = cameraUrl === 'nova' || emEdicao !== null
  const paraRemover = equipamentos.find(e => e.id === removerId) ?? null
  const paraRevogar = chaves.find(c => c.id === revogarId) ?? null

  async function remover(equipamento: EquipamentoVisaoDto) {
    setRemoverId(null)
    setErroAcao(null)
    try {
      await integracoesService.removerEquipamento(equipamento.id)
      setRecarregar(n => n + 1)
    } catch (e) {
      setErroAcao(mensagemErro(e, 'Não foi possível remover a câmera.'))
    }
  }

  async function gerarChave() {
    setGerando(true)
    setErroChave(null)
    try {
      const nova = await integracoesService.gerarChave(nomeChave.trim())
      setGerada(nova)
      setCopiada(false)
      setNomeChave('')
      setRecarregar(n => n + 1)
    } catch (e) {
      setErroChave(mensagemErro(e, 'Não foi possível gerar a chave.'))
    } finally {
      setGerando(false)
    }
  }

  async function copiarChave() {
    if (!gerada) return
    try {
      await navigator.clipboard.writeText(gerada.chave)
      setCopiada(true)
    } catch {
      // Sem acesso à área de transferência: a chave está no campo, é só selecionar e copiar
      setCopiada(false)
    }
  }

  async function revogar(chave: ChaveApiDto) {
    setRevogarId(null)
    setErroAcao(null)
    try {
      await integracoesService.revogarChave(chave.id)
      setRecarregar(n => n + 1)
    } catch (e) {
      setErroAcao(mensagemErro(e, 'Não foi possível revogar a chave.'))
    }
  }

  if (!carregado && !erro) return <div className="p-10 flex justify-center"><Carregando tamanho={28} /></div>

  return (
    <div className="flex flex-col gap-4">
      {erro && <div className={aviso}>{erro}</div>}
      {erroAcao && <div className={aviso}>{erroAcao}</div>}

      {/* Câmeras do sistema de visão */}
      <div className={cardPadded}>
        <div className="flex items-start justify-between gap-4 mb-3">
          <div>
            <p className="text-sm font-medium text-texto">Câmeras do sistema de visão</p>
            <p className="text-xs text-texto-3 mt-0.5">
              Cada câmera fica num trecho de transporte da linha. Com alguma câmera cadastrada, a seção Visão aparece no menu.
            </p>
          </div>
          <button onClick={() => setCameraUrl('nova')} className={`${btnPrimarySm} flex-shrink-0`}>Adicionar câmera</button>
        </div>

        {equipamentos.length === 0 ? (
          <p className="text-xs text-texto-3 py-2">Nenhuma câmera cadastrada.</p>
        ) : (
          <table className={table}>
            <thead>
              <tr className={tableHeadRow}>
                <th className={tableHeadCell}>Código</th>
                <th className={tableHeadCell}>Nome</th>
                <th className={tableHeadCell}>Linha</th>
                <th className={tableHeadCell}>Posição</th>
                <th className={tableHeadCell}>Comunicação</th>
                <th className={tableHeadCell}>Imagem e zerar</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {equipamentos.map(e => (
                <tr key={e.id} className={tableBodyRow}>
                  <td className={`${tableBodyCell} font-medium`}>{e.codigo}</td>
                  <td className={tableBodyCellMuted}>{e.nome ?? '—'}</td>
                  <td className={tableBodyCellMuted}>{e.linha ? `${e.cliente} · ${e.linha}` : 'Nenhuma'}</td>
                  <td className={tableBodyCellMuted}>{e.linha ? posicaoNaLinha(e.depoisDaMaquina) : '—'}</td>
                  <td className={tableBodyCell}>
                    {!e.ultimaLeituraEm
                      ? <span className="text-texto-3">Nunca enviou</span>
                      : semComunicacao.has(e.id)
                        ? <span className="text-red-600 dark:text-red-400">Sem comunicação · última {tempoDesde(e.ultimaLeituraEm, agora)}</span>
                        : <span className="text-green-700 dark:text-green-400">Comunicando · {tempoDesde(e.ultimaLeituraEm, agora)}</span>}
                  </td>
                  <td className={tableBodyCellMuted}>
                    {!e.enderecoSistema ? 'Sem endereço' : e.temChaveSistema ? e.enderecoSistema : `${e.enderecoSistema} · sem chave`}
                  </td>
                  <td className={tableActionsCell}>
                    <button onClick={() => setCameraUrl(e.id)} className={btnSecondarySm}>Editar</button>
                    <button onClick={() => setRemoverId(e.id)} className={btnDangerSm}>Remover</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      {/* Chaves de API */}
      <div className={cardPadded}>
        <p className="text-sm font-medium text-texto">Chaves de API</p>
        <p className="text-xs text-texto-3 mt-0.5 mb-3">
          A aplicação externa manda a chave no cabeçalho <code className="text-texto-2">X-Api-Key</code> ao enviar dados para{' '}
          <code className="text-texto-2">http://&lt;este servidor&gt;:5278{ROTA_LEITURAS}</code>. Uma chave serve para todas as câmeras do mesmo sistema de visão.
        </p>

        <div className="flex items-end gap-2 mb-3">
          <div className="w-72">
            <label className="text-xs text-texto-2 mb-1 block" htmlFor="nome-chave">Para quem é a chave</label>
            <input
              id="nome-chave"
              value={nomeChave}
              onChange={e => setNomeChave(e.target.value)}
              maxLength={60}
              placeholder="ex.: Sistema de visão — Linha 1"
              className={inputBase}
            />
          </div>
          <button onClick={gerarChave} disabled={gerando || !nomeChave.trim()} className={btnPrimarySm}>
            {gerando ? 'Gerando...' : 'Gerar chave'}
          </button>
        </div>
        {erroChave && <div className={`${aviso} mb-3`}>{erroChave}</div>}

        {chaves.length === 0 ? (
          <p className="text-xs text-texto-3 py-2">Nenhuma chave gerada.</p>
        ) : (
          <table className={table}>
            <thead>
              <tr className={tableHeadRow}>
                <th className={tableHeadCell}>Nome</th>
                <th className={tableHeadCell}>Chave</th>
                <th className={tableHeadCell}>Gerada em</th>
                <th className={tableHeadCell}>Último uso</th>
                <th className={tableHeadCell}>Situação</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {chaves.map(c => (
                <tr key={c.id} className={tableBodyRow}>
                  <td className={`${tableBodyCell} font-medium`}>{c.nome}</td>
                  <td className={`${tableBodyCellMuted} font-mono`}>••••{c.final}</td>
                  <td className={tableBodyCellMuted}>{dataHora(c.criadaEm)}</td>
                  <td className={tableBodyCellMuted}>{c.ultimoUsoEm ? tempoDesde(c.ultimoUsoEm, agora) : 'Nunca usada'}</td>
                  <td className={tableBodyCell}>
                    {c.revogadaEm
                      ? <span className="text-texto-3">Revogada em {dataHora(c.revogadaEm)}</span>
                      : <span className="text-green-700 dark:text-green-400">Ativa</span>}
                  </td>
                  <td className={tableActionsCell}>
                    {!c.revogadaEm && <button onClick={() => setRevogarId(c.id)} className={btnDangerSm}>Revogar</button>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </div>

      {modalCameraAberto && (
        <EquipamentoVisaoModal
          key={emEdicao?.id ?? 'nova'}
          equipamento={emEdicao}
          linhas={linhas}
          onFechar={() => setCameraUrl(null)}
          onSalvo={() => {
            setCameraUrl(null)
            setRecarregar(n => n + 1)
          }}
        />
      )}

      <ConfirmModal
        open={paraRemover !== null}
        titulo="Remover câmera"
        mensagem={paraRemover
          ? `Remover a câmera ${paraRemover.codigo}? As leituras já recebidas dela são apagadas junto e não voltam.`
          : ''}
        onConfirmar={() => paraRemover && remover(paraRemover)}
        onCancelar={() => setRemoverId(null)}
      />

      <ConfirmModal
        open={paraRevogar !== null}
        titulo="Revogar chave"
        mensagem={paraRevogar
          ? `Revogar a chave "${paraRevogar.nome}"? Quem usa essa chave para de conseguir enviar dados na hora, e ela não volta a valer.`
          : ''}
        onConfirmar={() => paraRevogar && revogar(paraRevogar)}
        onCancelar={() => setRevogarId(null)}
      />

      {/* A chave recém-gerada: única vez em que o texto aparece */}
      {gerada && (
        <div className={modalOverlayNested}>
          <div className={`${modalPanel} w-[520px]`}>
            <div className={modalHeader}>
              <p className={modalTitle}>Chave gerada</p>
              <p className={modalSubtitle}>{gerada.nome}</p>
            </div>
            <div className={modalBody}>
              <div className="bg-amber-50 dark:bg-amber-950 border border-amber-200 dark:border-amber-800 px-3 py-2 text-xs text-amber-700 dark:text-amber-300">
                Copie a chave agora. Ela não aparece de novo: o sistema guarda só o que é preciso para conferi-la. Se perder, gere outra e revogue esta.
              </div>
              <input
                readOnly
                value={gerada.chave}
                onFocus={e => e.target.select()}
                aria-label="Chave gerada"
                className="w-full h-9 px-3 border border-borda-forte bg-campo text-xs font-mono text-texto focus:outline-none focus:ring-2 focus:ring-accent-500"
              />
            </div>
            <div className={modalFooter}>
              <button onClick={copiarChave} className={btnSecondarySm}>{copiada ? 'Copiada' : 'Copiar'}</button>
              <button onClick={() => setGerada(null)} className={btnPrimary}>Já copiei</button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
