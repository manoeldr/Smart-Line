// Criar ou editar uma tabela de PLC (Configurações → Tabelas de PLC). Nome, número do DB e
// uma lista só: cada linha é um dado do PLC (texto, obrigatório, tipo, endereço, valor e
// "usar como"). A ordem muda arrastando as linhas e é a prioridade quando o PLC liga mais de
// um sinal de situação ao mesmo tempo. O "?" de cada coluna explica o campo ao passar o mouse.
// Nada é gravado antes do Salvar; o que o servidor recusar volta com a mensagem no alto.
import { useState } from 'react'
import {
  DndContext, closestCenter, PointerSensor, useSensor, useSensors, type DragEndEvent,
} from '@dnd-kit/core'
import { SortableContext, verticalListSortingStrategy, useSortable, arrayMove } from '@dnd-kit/sortable'
import { CSS } from '@dnd-kit/utilities'
import {
  tabelasPlcService, TIPOS_DADO_PLC, USOS_PLC, ehSituacao, TAMANHO_MAXIMO_NOME_TABELA, TAMANHO_MAXIMO_TEXTO_LINHA,
  type TabelaPlcDto, type TipoDadoPlc, type UsoPlc, type LinhaTabelaPlc,
} from '../services/tabelasPlcService'
import { mensagemErro } from '../services/api'
import BalaoAjuda from '../components/BalaoAjuda'
import Switch from '../components/Switch'
import { btnPrimary, btnSecondarySm, btnIconDanger } from '../styles/buttons'
import { inputBase, inputMdFull, label } from '../styles/inputs'
import { modalOverlayNested, modalPanel, modalHeader, modalTitle, modalSubtitle, modalBody, modalFooter } from '../styles/modals'

interface Props {
  // Nulo = tabela nova
  tabela: TabelaPlcDto | null
  onFechar: () => void
  onSalva: () => void
}

// Uma linha como está na tela. Endereço e valor ficam como texto enquanto se digita; o
// endereço é o offset como no TIA Portal, byte.bit: "52.0", ou "20.3" num Bool. "chave" só
// identifica a linha na tela (para arrastar).
interface LinhaEdit {
  chave: string
  texto: string
  obrigatorio: boolean
  tipo: TipoDadoPlc
  endereco: string
  valor: string
  uso: UsoPlc | ''
}

// As mesmas colunas no cabeçalho e nas linhas, para ficarem alinhadas
const COLUNAS = 'grid grid-cols-[14px_minmax(0,1fr)_5.5rem_5.5rem_5.5rem_5.5rem_10.5rem_14px] gap-2 items-center'

let proximaChave = 0
const novaChave = () => `l${proximaChave++}`

const linhaEmBranco = (): LinhaEdit =>
  ({ chave: novaChave(), texto: '', obrigatorio: true, tipo: 'Bool', endereco: '', valor: '', uso: '' })

function linhasIniciais(tabela: TabelaPlcDto | null): LinhaEdit[] {
  if (!tabela) return [linhaEmBranco()]
  return tabela.linhas.map(l => ({
    chave: novaChave(),
    texto: l.texto,
    obrigatorio: l.obrigatorio,
    tipo: l.tipo,
    endereco: `${l.endereco}.${l.bit ?? 0}`,
    valor: l.valor != null ? String(l.valor) : '',
    uso: l.uso ?? '',
  }))
}

const natural = (texto: string) => /^\d+$/.test(texto.trim()) ? Number(texto.trim()) : null
const inteiro = (texto: string) => /^-?\d+$/.test(texto.trim()) ? Number(texto.trim()) : null

/**
 * Lê o offset byte.bit: "52.0" → byte 52; "20.3" → byte 20, bit 3. Sem o ".bit" vale bit 0.
 * Só o Bool tem bit diferente de 0: os outros tipos começam sempre no início do byte.
 * Nulo = não dá para entender.
 */
function lerEndereco(texto: string, tipo: TipoDadoPlc): { endereco: number; bit: number | null } | null {
  // Vírgula vale como ponto: "52,0" é o mesmo que "52.0"
  const partes = texto.trim().replace(',', '.').split('.')
  if (partes.length > 2) return null
  const byte = natural(partes[0])
  const bit = partes.length === 2 ? natural(partes[1]) : 0
  if (byte === null || bit === null || bit > 7) return null
  if (tipo === 'Bool') return { endereco: byte, bit }
  return bit === 0 ? { endereco: byte, bit: null } : null
}

/**
 * A linha usa o campo Valor? Só o sinal de situação lido de um número inteiro: ele liga
 * quando o dado é igual ao valor. Linha ainda sem "usar como" pode guardar o valor.
 */
const usaValor = (l: LinhaEdit) => l.tipo !== 'Bool' && l.tipo !== 'Real' && (l.uso === '' || ehSituacao(l.uso))

/** "Obrigatório" só se escolhe no campo extra; o resto é sempre coletado. */
const escolheObrigatorio = (l: LinhaEdit) => l.uso === 'SoMostrar' || l.uso === ''

export default function TabelaPlcModal({ tabela, onFechar, onSalva }: Props) {
  const [nome, setNome] = useState(tabela?.nome ?? '')
  const [numeroDb, setNumeroDb] = useState(tabela ? String(tabela.numeroDb) : '')
  const [linhas, setLinhas] = useState(() => linhasIniciais(tabela))
  const [salvando, setSalvando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  const sensors = useSensors(useSensor(PointerSensor, { activationConstraint: { distance: 5 } }))

  function alterar(chave: string, mudanca: Partial<LinhaEdit>) {
    setLinhas(lista => lista.map(l => l.chave === chave ? { ...l, ...mudanca } : l))
  }

  function aoArrastar(evento: DragEndEvent) {
    const { active, over } = evento
    if (!over || active.id === over.id) return
    setLinhas(lista => {
      const de = lista.findIndex(l => l.chave === active.id)
      const para = lista.findIndex(l => l.chave === over.id)
      return de < 0 || para < 0 ? lista : arrayMove(lista, de, para)
    })
  }

  // O que dá para conferir na tela antes de mandar; o resto (repetidos, tipos) o servidor explica.
  function conferir(): string | null {
    if (!nome.trim()) return 'Informe o nome da tabela.'
    const db = natural(numeroDb)
    if (db === null || db < 1) return 'Informe o número do DB (1 ou mais).'
    if (linhas.length === 0) return 'A tabela precisa de pelo menos uma linha.'
    for (const l of linhas) {
      const nomeLinha = l.texto.trim()
      if (!nomeLinha) return 'Há uma linha sem texto.'
      if (lerEndereco(l.endereco, l.tipo) === null) {
        return l.tipo === 'Bool'
          ? `O endereço de "${nomeLinha}" precisa ser o offset byte.bit, como 20.3 (bit de 0 a 7).`
          : `O endereço de "${nomeLinha}" precisa ser o offset byte.bit com bit 0, como 52.0: só o Bool usa os outros bits.`
      }
      if (usaValor(l) && l.valor.trim() !== '' && inteiro(l.valor) === null) return `O valor de "${nomeLinha}" precisa ser um número inteiro.`
      if (usaValor(l) && l.uso !== '' && l.valor.trim() === '') return `Informe o valor de "${nomeLinha}": o número que o dado tem nessa situação.`
    }
    return null
  }

  async function salvar() {
    const problema = conferir()
    if (problema) {
      setErro(problema)
      return
    }

    setSalvando(true)
    setErro(null)
    try {
      const corpo = {
        nome: nome.trim(),
        numeroDb: Number(numeroDb.trim()),
        // A ordem da tela é a ordem gravada
        linhas: linhas.map((l): LinhaTabelaPlc => ({
          texto: l.texto.trim(),
          obrigatorio: escolheObrigatorio(l) ? l.obrigatorio : true,
          tipo: l.tipo,
          ...lerEndereco(l.endereco, l.tipo)!,
          valor: usaValor(l) && l.valor.trim() !== '' ? Number(l.valor.trim()) : null,
          uso: l.uso === '' ? null : l.uso,
        })),
      }
      if (tabela) await tabelasPlcService.editar(tabela.id, corpo)
      else await tabelasPlcService.criar(corpo)
      onSalva()
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível salvar a tabela.'))
    } finally {
      setSalvando(false)
    }
  }

  const semUso = linhas.filter(l => l.uso === '').length

  return (
    <div className={modalOverlayNested}>
      <div className={`${modalPanel} w-[900px] max-w-[96vw] max-h-[92vh]`}>
        <div className={modalHeader}>
          <p className={modalTitle}>{tabela ? 'Editar tabela de PLC' : 'Nova tabela de PLC'}</p>
          <p className={modalSubtitle}>Cada linha é um dado que o PLC informa. Passe o mouse no "?" de cada coluna para ver o que ela é.</p>
        </div>

        <div className={modalBody}>
          {erro && (
            <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">
              {erro}
            </div>
          )}

          <div className="grid grid-cols-[minmax(0,1fr)_10rem] gap-3">
            <div>
              <label className={label}>Nome da tabela</label>
              <input value={nome} onChange={e => setNome(e.target.value)} maxLength={TAMANHO_MAXIMO_NOME_TABELA} placeholder="ex.: Sanmartin – Paletizadora" className={inputMdFull} />
            </div>
            <div>
              <label className={`${label} flex items-center gap-1.5`}>
                Número do DB
                <BalaoAjuda titulo="Número do DB">
                  O DB do PLC onde estão os dados. Pode ser trocado ao iniciar a medição.
                </BalaoAjuda>
              </label>
              <input value={numeroDb} onChange={e => setNumeroDb(e.target.value)} inputMode="numeric" placeholder="ex.: 15000" className={inputMdFull} />
            </div>
          </div>

          <div>
            <div className={`${COLUNAS} px-2 pb-1 text-[10px] text-texto-3 font-medium`}>
              <span />
              <Coluna titulo="Texto">O nome do dado. Nas paradas, vira o motivo da parada.</Coluna>
              <Coluna titulo="Obrigatório">Desligado: você escolhe se coleta ao iniciar a medição. Só para campos extras.</Coluna>
              <Coluna titulo="Tipo de dado">O tipo da variável no PLC.</Coluna>
              <Coluna titulo="Endereço">O offset do bit/byte dentro do DB.</Coluna>
              <Coluna titulo="Valor">O número que a variável tem nessa situação. Não se usa em Bool.</Coluna>
              <Coluna titulo="Usar como">O que o sistema faz com o dado.</Coluna>
              <span />
            </div>

            <DndContext sensors={sensors} collisionDetection={closestCenter} onDragEnd={aoArrastar}>
              <SortableContext items={linhas.map(l => l.chave)} strategy={verticalListSortingStrategy}>
                {linhas.map(l => (
                  <LinhaItem
                    key={l.chave}
                    linha={l}
                    onAlterar={mudanca => alterar(l.chave, mudanca)}
                    onRemover={() => setLinhas(lista => lista.filter(x => x.chave !== l.chave))}
                  />
                ))}
              </SortableContext>
            </DndContext>

            <div className="flex items-center justify-between gap-3 mt-2">
              <button onClick={() => setLinhas(lista => [...lista, linhaEmBranco()])} className={btnSecondarySm}>
                Adicionar linha
              </button>
              {semUso > 0 && (
                <p className="text-[10px] text-amber-700 dark:text-amber-300 text-right">
                  {semUso === 1 ? 'Falta definir o "usar como" de 1 linha' : `Falta definir o "usar como" de ${semUso} linhas`} para a tabela poder iniciar medição.
                </p>
              )}
            </div>

            <p className="text-[10px] text-texto-3 mt-3">
              Arraste as linhas pela alça à esquerda para mudar a ordem. Se o PLC indicar duas situações ao mesmo tempo, vale a que está mais acima.
            </p>
          </div>
        </div>

        <div className={modalFooter}>
          <button onClick={onFechar} disabled={salvando} className={btnSecondarySm}>Cancelar</button>
          <button onClick={salvar} disabled={salvando} className={btnPrimary}>
            {salvando ? 'Salvando...' : 'Salvar'}
          </button>
        </div>
      </div>
    </div>
  )
}

/** Título de coluna com o "?" que explica o campo. */
function Coluna({ titulo, children }: { titulo: string; children: React.ReactNode }) {
  return (
    <span className="flex items-center gap-1.5">
      {titulo}
      <BalaoAjuda titulo={titulo}>{children}</BalaoAjuda>
    </span>
  )
}

interface ItemProps {
  linha: LinhaEdit
  onAlterar: (mudanca: Partial<LinhaEdit>) => void
  onRemover: () => void
}

function LinhaItem({ linha, onAlterar, onRemover }: ItemProps) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({ id: linha.chave })
  const style = { transform: CSS.Transform.toString(transform), transition, opacity: isDragging ? 0.5 : 1 }
  const comValor = usaValor(linha)
  const comObrigatorio = escolheObrigatorio(linha)

  return (
    <div ref={setNodeRef} style={style} className={`${COLUNAS} px-2 py-1 border border-borda bg-superficie mb-1`}>
      <button {...attributes} {...listeners} title="Arraste para mudar a ordem" className="cursor-grab text-texto-3 hover:text-texto-2 touch-none">
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <line x1="8" y1="6" x2="16" y2="6"/><line x1="8" y1="12" x2="16" y2="12"/><line x1="8" y1="18" x2="16" y2="18"/>
        </svg>
      </button>
      <input value={linha.texto} onChange={e => onAlterar({ texto: e.target.value })} maxLength={TAMANHO_MAXIMO_TEXTO_LINHA} placeholder="ex.: Falta de produto" className={inputBase} />
      <span title={comObrigatorio ? undefined : 'Este dado é sempre coletado'}>
        <Switch
          checked={comObrigatorio ? linha.obrigatorio : true}
          disabled={!comObrigatorio}
          onChange={obrigatorio => onAlterar({ obrigatorio })}
        />
      </span>
      <select value={linha.tipo} onChange={e => onAlterar({ tipo: e.target.value as TipoDadoPlc })} className={inputBase}>
        {TIPOS_DADO_PLC.map(t => <option key={t} value={t}>{t}</option>)}
      </select>
      <input
        value={linha.endereco}
        onChange={e => onAlterar({ endereco: e.target.value })}
        // Ao sair do campo, o que foi digitado vira o offset completo: "52" ou "52,0" → "52.0"
        onBlur={() => {
          const lido = lerEndereco(linha.endereco, linha.tipo)
          if (lido) onAlterar({ endereco: `${lido.endereco}.${lido.bit ?? 0}` })
        }}
        placeholder={linha.tipo === 'Bool' ? 'ex.: 20.3' : 'ex.: 52.0'}
        className={inputBase}
      />
      <input
        value={comValor ? linha.valor : ''}
        onChange={e => onAlterar({ valor: e.target.value })}
        disabled={!comValor}
        inputMode="numeric"
        placeholder={comValor ? 'ex.: 128' : '—'}
        title={comValor ? undefined : 'Só para situação (rodando ou parada) lida de um número inteiro'}
        className={`${inputBase} disabled:opacity-50 disabled:cursor-not-allowed`}
      />
      <select
        value={linha.uso}
        onChange={e => onAlterar({ uso: e.target.value as UsoPlc | '' })}
        className={`${inputBase} ${linha.uso === '' ? 'text-amber-700 dark:text-amber-300' : ''}`}
      >
        <option value="">A definir</option>
        {USOS_PLC.map(g => (
          <optgroup key={g.grupo} label={g.grupo}>
            {g.opcoes.map(o => <option key={o.valor} value={o.valor}>{o.rotulo}</option>)}
          </optgroup>
        ))}
      </select>
      <button onClick={onRemover} title="Remover esta linha" className={btnIconDanger}>
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <line x1="6" y1="6" x2="18" y2="18"/><line x1="18" y1="6" x2="6" y2="18"/>
        </svg>
      </button>
    </div>
  )
}
