// Modal de edição de cliente — dados básicos + gestão de Linhas de produção.
// Cada linha pode ter várias máquinas associadas, reordenáveis via drag and drop.
// Auditor usa esse mesmo modal em modo "somenteLinhas" (sem editar nome/estado do cliente).
// Segue o padrão "staged changes": linhas e máquinas só são persistidas no banco ao clicar em Salvar.
import { useState, useEffect, useRef } from 'react'
import {
  DndContext, closestCenter, PointerSensor, useSensor, useSensors,
  type DragEndEvent
} from '@dnd-kit/core'
import {
  SortableContext, verticalListSortingStrategy, useSortable, arrayMove
} from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import { configuracaoService, type ClienteConfDto, type LinhaConfDto, type MaquinaConfDto } from '../services/configuracaoService'
import { linhaMaquinaService, type MaquinaLinhaConfDto } from '../services/linhaMaquinaService'
import ConfirmModal from '../components/ConfirmModal'
import MaquinaLinhaSemiModal from './MaquinaLinhaSemiModal'
import { useAlterarUrl } from '../hooks/useParametroUrl'
import { btnPrimary, btnPrimaryXs, btnSecondarySm, btnIcon, btnIconDanger } from '../styles/buttons'
import { inputBase, label } from '../styles/inputs'
import Switch from '../components/Switch'
import { badgeStatus, badgeCritica, badgeNovo } from '../styles/badges'
import { modalOverlay, modalOverlayNested, modalContainerSm, modalPanel, modalHeader, modalTitle, modalFooter } from '../styles/modals'
import Carregando from '../components/Carregando'

interface Props {
  open: boolean
  cliente: ClienteConfDto | null
  somenteLinhas?: boolean
  onFechar: () => void
  onSalvo: () => void
}

const ESTADOS_BR = ['AC','AL','AM','AP','BA','CE','DF','ES','GO','MA','MG','MS','MT','PA','PB','PE','PI','PR','RJ','RN','RO','RR','RS','SC','SE','SP','TO']

// Gera um ID temporário para itens ainda não salvos no banco (staged changes)
function tempId() {
  return `temp-${Date.now()}-${Math.random().toString(36).slice(2)}`
}

interface LinhaStaged extends LinhaConfDto {
  isNew: boolean
  isDeleted: boolean
}

interface MaquinaLinhaStaged extends MaquinaLinhaConfDto {
  isNew: boolean
  isDeleted: boolean
}

// Item arrastável de máquina dentro de uma linha (drag and drop via @dnd-kit)
function SortableMaquinaItem({ item, onEditar, onRemover, onConfigurarSemi }: { item: MaquinaLinhaStaged; onEditar: () => void; onRemover: () => void; onConfigurarSemi?: () => void }) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: item.id })
  const style = {
    transform: CSS.Transform.toString(transform),
    transition,
    opacity: isDragging ? 0.5 : 1,
  }

  return (
    <div
      ref={setNodeRef}
      style={style}
      className="flex items-center gap-2 py-2 px-2 border-b border-borda-suave bg-superficie even:bg-superficie-2"
    >
      <button {...attributes} {...listeners} className="cursor-grab text-texto-3 hover:text-texto-2 touch-none">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <line x1="8" y1="6" x2="16" y2="6"/><line x1="8" y1="12" x2="16" y2="12"/><line x1="8" y1="18" x2="16" y2="18"/>
        </svg>
      </button>
      <div className="flex-1">
        <p className="text-xs text-texto">
          {item.maquinaNome} {item.isNew && <span className={badgeNovo}>(novo)</span>}
        </p>
        <p className="text-[10px] text-texto-3">
          {item.velocidadeNominal} un/h {item.sobreVelocidade > 0 && `+ ${item.sobreVelocidade}%`}
          {!item.medeProducao && <span className="ml-1.5 text-amber-600 dark:text-amber-400">sem contagem de produção</span>}
        </p>
        {!item.isNew && (
          <p className="text-[10px] text-texto-3">
            IoT: parada após {item.tempoDeteccaoParadaSegundos ?? 60} s
            {' · '}{item.regrasPersonalizadas ? <span className="text-accent-600 dark:text-accent-400">regras personalizadas</span> : 'regras do catálogo'}
          </p>
        )}
      </div>
      {item.critica && <span className={badgeCritica}>Crítica</span>}
      {onConfigurarSemi && (
        <button onClick={onConfigurarSemi} title="IoT: tempo de parada e regras desta máquina" className="text-[10px] text-accent-600 dark:text-accent-400 hover:underline">
          IoT
        </button>
      )}
      <button onClick={onEditar} title="Editar velocidade, sobrevelocidade, crítica e contagem" className={btnIcon}>
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="M12 20h9"/><path d="M16.5 3.5a2.121 2.121 0 0 1 3 3L7 19l-4 1 1-4L16.5 3.5z"/></svg>
      </button>
      <button onClick={onRemover} className={btnIconDanger}>
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6"/><path d="M14 11v6"/></svg>
      </button>
    </div>
  )
}

// Ação pendente de confirmação — genérico o bastante pra remover linha ou máquina
type AcaoPendente = { tipo: 'linha'; linha: LinhaStaged } | { tipo: 'maquina'; linhaId: string; maquinaLinhaId: string } | null

export default function ConfiguracaoClienteModal({ open, cliente, somenteLinhas, onFechar, onSalvo }: Props) {
  const [form, setForm] = useState({ nome: cliente?.nome ?? '', estado: cliente?.estado ?? '' })
  const [salvando, setSalvando] = useState(false)
  // Trava síncrona contra clique duplo — o estado `salvando` só reflete no botão após
  // o próximo render, então dois cliques quase simultâneos podiam disparar salvarTudo() duas vezes.
  const salvandoRef = useRef(false)

  // Linhas de produção (staged) — key é linha.id, guarda também as máquinas expandidas
  const [linhas, setLinhas] = useState<LinhaStaged[]>([])
  const [loadingLinhas, setLoadingLinhas] = useState(false)
  const [linhaExpandida, setLinhaExpandida] = useState<string | null>(null)
  const [maquinasPorLinha, setMaquinasPorLinha] = useState<Record<string, MaquinaLinhaStaged[]>>({})
  const [loadingMaquinas, setLoadingMaquinas] = useState<string | null>(null)

  const [modalNovaLinhaOpen, setModalNovaLinhaOpen] = useState(false)
  const [novaLinhaNome, setNovaLinhaNome] = useState('')

  const [modalAdicionarMaquinaOpen, setModalAdicionarMaquinaOpen] = useState(false)
  const [linhaAlvo, setLinhaAlvo] = useState<string | null>(null)
  const [todasMaquinas, setTodasMaquinas] = useState<MaquinaConfDto[]>([])
  const [formMaquina, setFormMaquina] = useState({ maquinaId: '', critica: false, velocidadeNominal: '', sobreVelocidade: '0', medeProducao: true, tempoDeteccao: '60' })

  // Confirmação de remoção (substitui o confirm() nativo do navegador)
  const [acaoPendente, setAcaoPendente] = useState<AcaoPendente>(null)

  // Semi Automático de uma máquina já salva na linha (grava na hora, pelo próprio modal)
  const [semiItem, setSemiItemEstado] = useState<MaquinaLinhaStaged | null>(null)

  // Linha expandida e "Semi Auto" aberto ficam na URL (?linha=, ?semi=) para o F5 reabri-los.
  const alterarUrl = useAlterarUrl()
  function setSemiItem(item: MaquinaLinhaStaged | null) {
    setSemiItemEstado(item)
    alterarUrl({ semi: item?.id ?? null })
  }
  function fechar() {
    alterarUrl({ linha: null, semi: null })
    onFechar()
  }

  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 5 } }))

  // Ao abrir o modal (ou trocar de cliente), reseta form e recarrega linhas
  useEffect(() => {
    if (!open || !cliente) return
    setForm({ nome: cliente.nome, estado: cliente.estado ?? '' })
    setMaquinasPorLinha({})
    setLinhaExpandida(null)
    carregarLinhas()
  }, [open, cliente])

  async function carregarLinhas() {
    if (!cliente) return
    setLoadingLinhas(true)
    try {
      const todas = await configuracaoService.getLinhas()
      const doCliente = todas.filter(l => l.clienteId === cliente.id && l.ativo)
      setLinhas(doCliente.map(l => ({ ...l, isNew: false, isDeleted: false })))

      // Depois do F5: expande de novo a linha que estava aberta e reabre o "Semi Auto".
      const url = new URLSearchParams(window.location.search)
      const linhaUrl = doCliente.find(l => l.id === url.get('linha'))
      if (linhaUrl) await expandirLinha(linhaUrl.id, url.get('semi'))
      else alterarUrl({ linha: null, semi: null })
    } finally {
      setLoadingLinhas(false)
    }
  }

  // Expande uma linha que já existe no banco, carregando as máquinas dela (e reabre o "Semi Auto").
  async function expandirLinha(linhaId: string, semiId: string | null) {
    setLinhaExpandida(linhaId)
    setLoadingMaquinas(linhaId)
    try {
      const maquinas = (await linhaMaquinaService.getMaquinas(linhaId)).map(m => ({ ...m, isNew: false, isDeleted: false }))
      setMaquinasPorLinha(prev => ({ ...prev, [linhaId]: maquinas }))
      const item = semiId ? maquinas.find(m => m.id === semiId) : undefined
      if (item) setSemiItemEstado(item)
      else if (semiId) alterarUrl({ semi: null })
    } finally {
      setLoadingMaquinas(null)
    }
  }

  // Expande/recolhe uma linha; carrega as máquinas dela sob demanda (lazy load)
  async function toggleExpandirLinha(linha: LinhaStaged) {
    if (linhaExpandida === linha.id) {
      setLinhaExpandida(null)
      alterarUrl({ linha: null })
      return
    }
    setLinhaExpandida(linha.id)
    alterarUrl({ linha: linha.isNew ? null : linha.id })
    if (!maquinasPorLinha[linha.id]) {
      if (linha.isNew) {
        setMaquinasPorLinha(prev => ({ ...prev, [linha.id]: [] }))
        return
      }
      setLoadingMaquinas(linha.id)
      try {
        const maquinas = await linhaMaquinaService.getMaquinas(linha.id)
        setMaquinasPorLinha(prev => ({
          ...prev,
          [linha.id]: maquinas.map(m => ({ ...m, isNew: false, isDeleted: false }))
        }))
      } finally {
        setLoadingMaquinas(null)
      }
    }
  }

  // ── Linhas — staged: nova linha só existe em memória até Salvar ──
  function adicionarLinhaLocal() {
    if (!novaLinhaNome.trim() || !cliente) return
    const id = tempId()
    setLinhas(prev => [...prev, { id, nome: novaLinhaNome.trim(), clienteId: cliente.id, clienteNome: cliente.nome, ativo: true, isNew: true, isDeleted: false }])
    setModalNovaLinhaOpen(false)
    setNovaLinhaNome('')
  }

  function executarRemocaoLinha(linha: LinhaStaged) {
    if (linha.isNew) {
      setLinhas(prev => prev.filter(l => l.id !== linha.id))
      setMaquinasPorLinha(prev => {
        const copia = { ...prev }
        delete copia[linha.id]
        return copia
      })
    } else {
      setLinhas(prev => prev.map(l => l.id === linha.id ? { ...l, isDeleted: true } : l))
    }
    if (linhaExpandida === linha.id) setLinhaExpandida(null)
  }

  // ── Máquinas dentro de uma linha — mesmo padrão staged ──
  // Máquina em edição (nula = adicionando): o mesmo modal, com a máquina travada
  const [editandoMaquinaLinha, setEditandoMaquinaLinha] = useState<MaquinaLinhaStaged | null>(null)

  function abrirEditarMaquina(linhaId: string, item: MaquinaLinhaStaged) {
    setLinhaAlvo(linhaId)
    setEditandoMaquinaLinha(item)
    setFormMaquina({
      maquinaId: item.maquinaId,
      critica: item.critica,
      velocidadeNominal: String(item.velocidadeNominal),
      sobreVelocidade: String(item.sobreVelocidade),
      medeProducao: item.medeProducao,
      tempoDeteccao: String(item.tempoDeteccaoParadaSegundos ?? 60),
    })
    setModalAdicionarMaquinaOpen(true)
  }

  // Grava a edição no item (vira "atualizar" no Salvar; máquina nova continua nova)
  function salvarEdicaoMaquina() {
    if (!linhaAlvo || !editandoMaquinaLinha) return
    const alvo = editandoMaquinaLinha
    setMaquinasPorLinha(prev => ({
      ...prev,
      [linhaAlvo]: (prev[linhaAlvo] ?? []).map(m => m.id !== alvo.id ? m : {
        ...m,
        critica: formMaquina.critica,
        velocidadeNominal: Number(formMaquina.velocidadeNominal) || 0,
        sobreVelocidade: Number(formMaquina.sobreVelocidade) || 0,
        medeProducao: formMaquina.medeProducao,
        tempoDeteccaoParadaSegundos: Number(formMaquina.tempoDeteccao) || 60,
      }),
    }))
    setEditandoMaquinaLinha(null)
    setModalAdicionarMaquinaOpen(false)
  }

  async function abrirAdicionarMaquina(linhaId: string) {
    setLinhaAlvo(linhaId)
    setEditandoMaquinaLinha(null)
    setFormMaquina({ maquinaId: '', critica: false, velocidadeNominal: '', sobreVelocidade: '0', medeProducao: true, tempoDeteccao: '60' })
    if (todasMaquinas.length === 0) {
      const maquinas = await configuracaoService.getMaquinas()
      setTodasMaquinas(maquinas.filter(m => m.ativo))
    }
    setModalAdicionarMaquinaOpen(true)
  }

  // Z entre 10 s e 1 h, como o backend exige.
  const zNumero = Number(formMaquina.tempoDeteccao)
  const zValido = Number.isInteger(zNumero) && zNumero >= 10 && zNumero <= 3600

  function adicionarMaquinaLocal() {
    if (!linhaAlvo || !formMaquina.maquinaId) return
    const maquinaInfo = todasMaquinas.find(m => m.id === formMaquina.maquinaId)
    const itensAtuais = maquinasPorLinha[linhaAlvo] ?? []
    const novoItem: MaquinaLinhaStaged = {
      id: tempId(),
      linhaId: linhaAlvo,
      maquinaId: formMaquina.maquinaId,
      maquinaNome: maquinaInfo?.nome ?? '',
      ordem: itensAtuais.length + 1,
      critica: formMaquina.critica,
      velocidadeNominal: Number(formMaquina.velocidadeNominal) || 0,
      sobreVelocidade: Number(formMaquina.sobreVelocidade) || 0,
      medeProducao: formMaquina.medeProducao,
      tempoDeteccaoParadaSegundos: Number(formMaquina.tempoDeteccao) || 60,
      ativo: true,
      isNew: true,
      isDeleted: false,
    }
    setMaquinasPorLinha(prev => ({ ...prev, [linhaAlvo]: [...itensAtuais, novoItem] }))
    setModalAdicionarMaquinaOpen(false)
  }

  function executarRemocaoMaquina(linhaId: string, maquinaLinhaId: string) {
    setMaquinasPorLinha(prev => {
      const item = (prev[linhaId] ?? []).find(m => m.id === maquinaLinhaId)
      if (!item) return prev
      if (item.isNew) {
        return { ...prev, [linhaId]: prev[linhaId].filter(m => m.id !== maquinaLinhaId) }
      }
      return { ...prev, [linhaId]: prev[linhaId].map(m => m.id === maquinaLinhaId ? { ...m, isDeleted: true } : m) }
    })
  }

  // Confirma a ação pendente (remoção de linha ou máquina), qualquer que seja
  function confirmarAcaoPendente() {
    if (!acaoPendente) return
    if (acaoPendente.tipo === 'linha') {
      executarRemocaoLinha(acaoPendente.linha)
    } else {
      executarRemocaoMaquina(acaoPendente.linhaId, acaoPendente.maquinaLinhaId)
    }
    setAcaoPendente(null)
  }

  // Reordena localmente ao soltar o item arrastado — persiste só ao Salvar
  function handleDragEnd(linhaId: string, event: DragEndEvent) {
    const { active, over } = event
    if (!over || active.id === over.id) return

    setMaquinasPorLinha(prev => {
      const itens = prev[linhaId] ?? []
      const oldIndex = itens.findIndex(i => i.id === active.id)
      const newIndex = itens.findIndex(i => i.id === over.id)
      const reordenado = arrayMove(itens, oldIndex, newIndex).map((item, idx) => ({ ...item, ordem: idx + 1 }))
      return { ...prev, [linhaId]: reordenado }
    })
  }

  // Aplica todas as mudanças pendentes no banco, na ordem correta:
  // 1) dados do cliente, 2) linhas (criar/excluir), 3) máquinas de cada linha (criar/editar/excluir/reordenar)
  async function salvarTudo() {
    if (!cliente || salvandoRef.current) return
    salvandoRef.current = true
    setSalvando(true)
    try {
      if (!somenteLinhas) {
        await configuracaoService.editarCliente(cliente.id, { nome: form.nome, estado: form.estado || null, ativo: cliente.ativo })
      }

      // Mapeia IDs temporários de linhas novas para os IDs reais retornados pelo backend
      const mapaIdLinha: Record<string, string> = {}
      for (const linha of linhas) {
        if (linha.isDeleted && !linha.isNew) {
          await configuracaoService.deletarLinha(linha.id)
        } else if (linha.isNew && !linha.isDeleted) {
          const criada = await configuracaoService.criarLinha({ nome: linha.nome, clienteId: cliente.id })
          mapaIdLinha[linha.id] = criada.id
        }
      }

      for (const linha of linhas) {
        if (linha.isDeleted) continue
        const linhaRealId = linha.isNew ? mapaIdLinha[linha.id] : linha.id
        if (!linhaRealId) continue

        const itens = maquinasPorLinha[linha.id] ?? []
        // Mapeia IDs temporários de máquinas novas para os IDs reais retornados pelo backend —
        // necessário para poder incluí-las corretamente na chamada de reordenar logo abaixo.
        const mapaIdMaquinaLinha: Record<string, string> = {}

        for (const item of itens) {
          if (item.isDeleted && !item.isNew) {
            await linhaMaquinaService.remover(linhaRealId, item.id)
          } else if (item.isNew && !item.isDeleted) {
            const criada = await linhaMaquinaService.adicionar(linhaRealId, item.maquinaId, item.critica, item.velocidadeNominal, item.sobreVelocidade, item.medeProducao, item.tempoDeteccaoParadaSegundos)
            mapaIdMaquinaLinha[item.id] = criada.id
          } else if (!item.isNew && !item.isDeleted) {
            await linhaMaquinaService.atualizar(linhaRealId, item.id, item.critica, item.velocidadeNominal, item.sobreVelocidade, item.medeProducao)
          }
        }

        // Persiste a ordem atual (incluindo reordenações feitas por drag and drop) —
        // sem isso, o arrasta-e-solta só muda a ordem visualmente nesta sessão, nunca no banco.
        const itensParaReordenar = itens
          .filter(item => !item.isDeleted)
          .map(item => ({
            maquinaLinhaId: item.isNew ? mapaIdMaquinaLinha[item.id] : item.id,
            ordem: item.ordem,
          }))
          .filter(item => !!item.maquinaLinhaId)

        if (itensParaReordenar.length > 0) {
          await linhaMaquinaService.reordenar(linhaRealId, itensParaReordenar)
        }
      }

      onSalvo()
      fechar()
    } finally {
      salvandoRef.current = false
      setSalvando(false)
    }
  }

  if (!open || !cliente) return null

  const linhasVisiveis = linhas.filter(l => !l.isDeleted)

  return (
    <>
      <div className={modalOverlay}>
        <div className={`${modalPanel} w-[560px] max-h-[90vh]`}>

          <div className={`${modalHeader} flex items-center justify-between`}>
            <p className={modalTitle}>
              {somenteLinhas ? cliente.nome : 'Editar cliente'}
            </p>
            <button onClick={fechar} disabled={salvando} className="text-texto-3 hover:text-texto disabled:opacity-40">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
            </button>
          </div>

          {/* Dados básicos — ocultos no modo Auditor (somenteLinhas) */}
          {!somenteLinhas && (
            <div className="px-5 py-4 border-b border-borda">
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className={label}>Nome</label>
                  <input value={form.nome} onChange={e => setForm(f => ({ ...f, nome: e.target.value }))} className={inputBase} />
                </div>
                <div>
                  <label className={label}>Estado</label>
                  <select value={form.estado} onChange={e => setForm(f => ({ ...f, estado: e.target.value }))} className={inputBase}>
                    <option value="">Selecione</option>
                    {ESTADOS_BR.map(e => <option key={e} value={e}>{e}</option>)}
                  </select>
                </div>
              </div>
            </div>
          )}

          <div className="flex-1 overflow-y-auto px-5 py-4">
            <div className="flex items-center justify-between mb-3">
              <p className="text-xs font-medium text-texto">Linhas de produção</p>
              <button onClick={() => setModalNovaLinhaOpen(true)} className={`${btnPrimaryXs} flex items-center gap-1`}>
                <svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/></svg>
                Nova linha
              </button>
            </div>

            {loadingLinhas ? (
              <Carregando tamanho={16} />
            ) : linhasVisiveis.length === 0 ? (
              <p className="text-xs text-texto-3">Nenhuma linha cadastrada</p>
            ) : (
              <div className="flex flex-col gap-2">
                {linhasVisiveis.map(linha => (
                  <div key={linha.id} className="border border-borda">
                    <div className="flex items-center justify-between px-3 py-2 bg-superficie-2">
                      <button
                        onClick={() => toggleExpandirLinha(linha)}
                        className="flex items-center gap-2 text-xs text-texto font-medium"
                      >
                        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
                          style={{ transform: linhaExpandida === linha.id ? 'rotate(90deg)' : 'none', transition: 'transform 0.15s' }}>
                          <polyline points="9 18 15 12 9 6"/>
                        </svg>
                        {linha.nome}
                        {(() => {
                          const carregadas = maquinasPorLinha[linha.id]
                          const total = carregadas ? carregadas.filter(m => !m.isDeleted).length : (linha.quantidadeMaquinas ?? 0)
                          return <span className="text-[11px] text-texto-3 font-normal">· {total} {total === 1 ? 'máquina' : 'máquinas'}</span>
                        })()}
                        {linha.isNew && <span className={badgeNovo}>(novo)</span>}
                      </button>
                      <div className="flex items-center gap-2">
                        <span className={badgeStatus(linha.ativo)}>
                          {linha.ativo ? 'ativa' : 'inativa'}
                        </span>
                        <button onClick={() => setAcaoPendente({ tipo: 'linha', linha })} className={btnIconDanger}>
                          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6"/><path d="M14 11v6"/></svg>
                        </button>
                      </div>
                    </div>

                    {linhaExpandida === linha.id && (
                      <div>
                        {loadingMaquinas === linha.id ? (
                          <Carregando tamanho={16} className="px-3 py-2" />
                        ) : (
                          <>
                            {(maquinasPorLinha[linha.id] ?? []).filter(m => !m.isDeleted).length === 0 ? (
                              <p className="text-xs text-texto-3 px-3 py-2">Nenhuma máquina nesta linha</p>
                            ) : (
                              <DndContext
                                sensors={sensors}
                                collisionDetection={closestCenter}
                                onDragEnd={(e) => handleDragEnd(linha.id, e)}
                              >
                                <SortableContext
                                  items={(maquinasPorLinha[linha.id] ?? []).filter(m => !m.isDeleted).map(m => m.id)}
                                  strategy={verticalListSortingStrategy}
                                >
                                  {(maquinasPorLinha[linha.id] ?? []).filter(m => !m.isDeleted).map(item => (
                                    <SortableMaquinaItem
                                      key={item.id}
                                      item={item}
                                      onEditar={() => abrirEditarMaquina(linha.id, item)}
                                      onRemover={() => setAcaoPendente({ tipo: 'maquina', linhaId: linha.id, maquinaLinhaId: item.id })}
                                      onConfigurarSemi={item.isNew ? undefined : () => setSemiItem(item)}
                                    />
                                  ))}
                                </SortableContext>
                              </DndContext>
                            )}
                            <button
                              onClick={() => abrirAdicionarMaquina(linha.id)}
                              className="w-full flex items-center justify-center gap-1.5 py-2 text-[10px] text-texto-2 border-t border-dashed border-borda-forte hover:bg-superficie-2"
                            >
                              <svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/></svg>
                              Adicionar máquina
                            </button>
                          </>
                        )}
                      </div>
                    )}
                  </div>
                ))}
              </div>
            )}
          </div>

          <div className={modalFooter}>
            <button onClick={fechar} disabled={salvando} className={btnSecondarySm}>
              Cancelar
            </button>
            <button onClick={salvarTudo} disabled={(!somenteLinhas && !form.nome) || salvando} className={btnPrimary}>
              {salvando ? 'Salvando...' : 'Salvar'}
            </button>
          </div>
        </div>
      </div>

      {/* Modal — nova linha */}
      {modalNovaLinhaOpen && (
        <div className={modalOverlayNested}>
          <div className={modalContainerSm}>
            <p className={`${modalTitle} mb-4`}>Nova linha</p>
            <div className="mb-4">
              <label className={label}>Nome da linha</label>
              <input
                value={novaLinhaNome}
                onChange={e => setNovaLinhaNome(e.target.value)}
                placeholder="Ex: Linha 1, Linha 504..."
                autoFocus
                className={inputBase}
              />
            </div>
            <div className="grid grid-cols-2 gap-2">
              <button onClick={() => { setModalNovaLinhaOpen(false); setNovaLinhaNome('') }} className={btnSecondarySm}>
                Cancelar
              </button>
              <button onClick={adicionarLinhaLocal} disabled={!novaLinhaNome.trim()} className={btnPrimary}>
                Adicionar
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Modal — adicionar máquina a uma linha */}
      {modalAdicionarMaquinaOpen && (
        <div className={modalOverlayNested}>
          <div className={modalContainerSm.replace('w-72', 'w-80')}>
            <p className={`${modalTitle} mb-4`}>{editandoMaquinaLinha ? `Editar ${editandoMaquinaLinha.maquinaNome}` : 'Adicionar máquina'}</p>
            <div className="flex flex-col gap-3 mb-4">
              {/* Editando, a máquina já está no título: o seletor some */}
              {!editandoMaquinaLinha && <div>
                <label className={label}>Máquina</label>
                <select
                  value={formMaquina.maquinaId}
                  onChange={e => setFormMaquina(f => ({ ...f, maquinaId: e.target.value }))}
                  className={inputBase}
                >
                  <option value="">Selecione...</option>
                  {todasMaquinas.map(m => <option key={m.id} value={m.id}>{m.nome}</option>)}
                </select>
              </div>}
              <div>
                <label className={label}>Velocidade nominal (prod/h)</label>
                <input
                  type="number" min="0"
                  value={formMaquina.velocidadeNominal}
                  onChange={e => setFormMaquina(f => ({ ...f, velocidadeNominal: e.target.value }))}
                  placeholder="Ex: 1200"
                  disabled={!formMaquina.medeProducao}
                  className={`${inputBase} ${!formMaquina.medeProducao ? 'opacity-50 cursor-not-allowed' : ''}`}
                />
              </div>
              <div>
                <label className={label}>Sobre velocidade (%)</label>
                <input
                  type="number" min="0" max="100"
                  value={formMaquina.sobreVelocidade}
                  onChange={e => setFormMaquina(f => ({ ...f, sobreVelocidade: e.target.value }))}
                  disabled={!formMaquina.medeProducao}
                  className={`${inputBase} ${!formMaquina.medeProducao ? 'opacity-50 cursor-not-allowed' : ''}`}
                />
              </div>
              {(!editandoMaquinaLinha || editandoMaquinaLinha.isNew) && <div>
                <label className={label}>Parada após (s) — IoT</label>
                <input
                  type="number" min="10" max="3600"
                  value={formMaquina.tempoDeteccao}
                  onChange={e => setFormMaquina(f => ({ ...f, tempoDeteccao: e.target.value }))}
                  className={inputBase}
                />
                <p className="text-[10px] text-texto-3 mt-1">Segundos sem contar produção para considerar a máquina parada.</p>
              </div>}
              <div className="flex items-center gap-2">
                <Switch checked={formMaquina.critica} onChange={v => setFormMaquina(f => ({ ...f, critica: v }))} />
                <span onClick={() => setFormMaquina(f => ({ ...f, critica: !f.critica }))} className="text-xs text-texto cursor-pointer">Máquina crítica</span>
              </div>
              <div className="flex items-center gap-2">
                <Switch checked={formMaquina.medeProducao} onChange={v => setFormMaquina(f => ({ ...f, medeProducao: v }))} />
                <span onClick={() => setFormMaquina(f => ({ ...f, medeProducao: !f.medeProducao }))} className="text-xs text-texto cursor-pointer">Mede produção</span>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-2">
              <button onClick={() => { setModalAdicionarMaquinaOpen(false); setEditandoMaquinaLinha(null) }} className={btnSecondarySm}>
                Cancelar
              </button>
              <button
                onClick={editandoMaquinaLinha ? salvarEdicaoMaquina : adicionarMaquinaLocal}
                disabled={!formMaquina.maquinaId || (formMaquina.medeProducao && !formMaquina.velocidadeNominal) || !zValido}
                className={btnPrimary}
              >
                {editandoMaquinaLinha ? 'Aplicar' : 'Adicionar'}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Modal de confirmação — remover linha ou remover máquina */}
      {semiItem && (
        <MaquinaLinhaSemiModal
          item={semiItem}
          onFechar={() => setSemiItem(null)}
          onSalvo={mudanca => {
            setMaquinasPorLinha(prev => ({
              ...prev,
              [semiItem.linhaId]: (prev[semiItem.linhaId] ?? []).map(m => m.id === semiItem.id ? { ...m, ...mudanca } : m),
            }))
            setSemiItem(null)
          }}
        />
      )}

      <ConfirmModal
        open={acaoPendente !== null}
        titulo={acaoPendente?.tipo === 'linha' ? 'Remover linha' : 'Remover máquina'}
        mensagem={
          acaoPendente?.tipo === 'linha'
            ? 'Tem certeza que deseja remover esta linha?'
            : 'Tem certeza que deseja remover esta máquina da linha?'
        }
        onConfirmar={confirmarAcaoPendente}
        onCancelar={() => setAcaoPendente(null)}
      />
    </>
  )
}