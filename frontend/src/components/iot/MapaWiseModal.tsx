// Ajuda: em qual borne do WISE-4051 vai cada sensor. Desenho esquemático do aparelho (a régua
// de bornes na mesma ordem do aparelho real), com uma linha de cada entrada DI até o nome que
// a máquina dá àquela entrada. Abre pelo "?" no Configurar medição (IoT) e na aba Semi
// Automático da máquina.
import { modalOverlayNested, modalPanel, modalHeader, modalTitle, modalSubtitle, modalBody, modalFooter } from '../../styles/modals'
import { btnSecondary } from '../../styles/buttons'
import { TEXTOS_PADRAO_WISE } from '../../utils/entradasWise'

export interface EntradaDoMapa {
  canal: string
  nome: string
}

interface Props {
  open: boolean
  onFechar: () => void
  /** Nomes das entradas desta máquina (S1..S8); o que faltar sai do padrão */
  entradas: EntradaDoMapa[]
}

// Régua de bornes do WISE-4051, da esquerda para a direita, como no aparelho.
const BORNES = ['DI0', 'DI1', 'DI2', 'DI3', 'DCOM0', 'DI4', 'DI5', 'DI6', 'DI7', 'DCOM1', 'N/C', 'DATA+', 'DATA-', '+Vs', '-Vs']
const CONTADORES = new Set(['S2', 'S3', 'S5', 'S6'])

// Geometria do desenho
const X0 = 365          // borda esquerda do corpo (o aparelho fica no centro; os nomes, dos lados)
const PASSO = 34        // distância entre bornes
const Y_REGUA = 300     // topo da régua
const ALTURA_REGUA = 50

function centroDoBorne(indice: number) {
  return X0 + PASSO / 2 + PASSO * indice
}

export default function MapaWiseModal({ open, onFechar, entradas }: Props) {
  if (!open) return null

  function nomeDe(canal: string) {
    const nome = entradas.find(e => e.canal === canal)?.nome?.trim() || TEXTOS_PADRAO_WISE[canal]?.nome || ''
    return nome.length > 44 ? `${nome.slice(0, 43)}…` : nome
  }

  // Sn = entrada DI(n-1). As quatro da esquerda (DI0..DI3) descem e saem para a esquerda; as
  // quatro da direita (DI4..DI7), para a direita. A mais próxima da borda desce menos: as
  // linhas nunca se cruzam.
  const ligacoes = [1, 2, 3, 4, 5, 6, 7, 8].map(n => {
    const canal = `S${n}`
    const di = n - 1
    const indice = BORNES.indexOf(`DI${di}`)
    const esquerda = di <= 3
    const ordem = esquerda ? di : 7 - di            // 0 = mais perto da borda
    const y = 400 + ordem * 40
    const xBorne = centroDoBorne(indice)
    const xTexto = esquerda ? X0 - 20 : X0 + PASSO * BORNES.length + 20
    return { canal, di, esquerda, y, xBorne, xTexto, nome: nomeDe(canal), contador: CONTADORES.has(canal) }
  })

  return (
    <div className={modalOverlayNested} onClick={onFechar}>
      <div className={`${modalPanel} w-[960px] max-w-[95vw] max-h-[92vh]`} onClick={e => e.stopPropagation()}>
        <div className={modalHeader}>
          <p className={modalTitle}>Ligações do WISE-4051</p>
          <p className={modalSubtitle}>Em qual borne vai cada sensor desta máquina. Os nomes são os da aba Semi Automático da máquina.</p>
        </div>

        <div className={modalBody}>
          <svg viewBox="0 0 1240 600" className="w-full h-auto select-none" role="img" aria-label="Bornes do WISE-4051 e os sensores de cada entrada">
            {/* Antena */}
            <rect x={X0 + 24} y={6} width={18} height={60} rx={6} className="fill-superficie-3 stroke-borda-forte" strokeWidth={1.5} />

            {/* Corpo do aparelho */}
            <rect x={X0} y={40} width={PASSO * BORNES.length} height={Y_REGUA - 40} rx={22} className="fill-superficie-2 stroke-borda-forte" strokeWidth={1.5} />
            <rect x={X0 + 30} y={70} width={PASSO * BORNES.length - 60} height={150} rx={14} className="fill-superficie stroke-borda" strokeWidth={1} />
            <text x={X0 + PASSO * BORNES.length / 2} y={112} textAnchor="middle" className="fill-texto" fontSize={22} fontWeight={600}>WISE-4051</text>
            <text x={X0 + PASSO * BORNES.length / 2} y={134} textAnchor="middle" className="fill-texto-3" fontSize={11}>8 entradas digitais · vista esquemática</text>
            {/* LEDs */}
            {['Status/Com', 'Tx', 'Rx'].map((rotulo, i) => (
              <g key={rotulo}>
                <rect x={X0 + 50} y={160 + i * 18} width={12} height={9} rx={2} className={i === 0 ? 'fill-green-500' : 'fill-superficie-3'} />
                <text x={X0 + 68} y={168 + i * 18} className="fill-texto-3" fontSize={10}>{rotulo}</text>
              </g>
            ))}

            {/* Nomes dos bornes, na vertical, logo acima da régua */}
            {BORNES.map((borne, i) => (
              <text
                key={borne}
                transform={`translate(${centroDoBorne(i) + 4}, ${Y_REGUA - 8}) rotate(-90)`}
                className={borne.startsWith('DI') ? 'fill-texto' : 'fill-texto-3'}
                fontSize={11}
                fontWeight={borne.startsWith('DI') ? 600 : 400}
              >
                {borne}
              </text>
            ))}

            {/* Régua de bornes */}
            <rect x={X0} y={Y_REGUA} width={PASSO * BORNES.length} height={ALTURA_REGUA} className="fill-green-700 stroke-green-900" strokeWidth={1} />
            {BORNES.map((borne, i) => (
              <g key={borne}>
                <line x1={X0 + PASSO * i} y1={Y_REGUA} x2={X0 + PASSO * i} y2={Y_REGUA + ALTURA_REGUA} className="stroke-green-900" strokeWidth={1} />
                <circle cx={centroDoBorne(i)} cy={Y_REGUA + ALTURA_REGUA / 2} r={9} className="fill-superficie-3 stroke-green-950" strokeWidth={1.5} />
                <line x1={centroDoBorne(i) - 5} y1={Y_REGUA + ALTURA_REGUA / 2} x2={centroDoBorne(i) + 5} y2={Y_REGUA + ALTURA_REGUA / 2} className="stroke-green-950" strokeWidth={1.5} />
              </g>
            ))}

            {/* Linhas de cada entrada até o sensor */}
            {ligacoes.map(l => {
              const xFim = l.esquerda ? l.xTexto + 8 : l.xTexto - 8
              const cor = l.contador ? 'stroke-accent-600' : 'stroke-amber-500'
              return (
                <g key={l.canal}>
                  <polyline
                    points={`${l.xBorne},${Y_REGUA + ALTURA_REGUA} ${l.xBorne},${l.y} ${xFim},${l.y}`}
                    fill="none"
                    className={cor}
                    strokeWidth={2}
                  />
                  <circle cx={l.xBorne} cy={Y_REGUA + ALTURA_REGUA} r={3.5} className={l.contador ? 'fill-accent-600' : 'fill-amber-500'} />
                  <text x={l.xTexto} y={l.y - 4} textAnchor={l.esquerda ? 'end' : 'start'} className="fill-texto" fontSize={13} fontWeight={600}>
                    {l.nome}
                  </text>
                  <text x={l.xTexto} y={l.y + 12} textAnchor={l.esquerda ? 'end' : 'start'} className="fill-texto-3" fontSize={11}>
                    {l.canal} · borne DI{l.di} · {l.contador ? 'contador (pulsos)' : 'sensor (ativo / normal)'}
                  </text>
                </g>
              )
            })}

            {/* Legenda dos demais bornes */}
            <g className="fill-texto-3" fontSize={11}>
              <text x={620} y={575} textAnchor="middle">
                DCOM0 e DCOM1: comum (negativo) dos sensores · +Vs / −Vs: alimentação 10 a 30 Vcc · DATA+ / DATA−: RS-485 (não usado) · N/C: sem ligação
              </text>
            </g>
          </svg>

          <div className="flex items-center gap-5 text-[11px] text-texto-3">
            <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-accent-600 inline-block" /> contador: a máquina conta pulsos</span>
            <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-amber-500 inline-block" /> sensor: presença (ativo / normal)</span>
            <span className="ml-auto">O negativo de cada sensor vai no DCOM; o sinal, no DI da entrada.</span>
          </div>
        </div>

        <div className={modalFooter}>
          <button onClick={onFechar} className={btnSecondary}>Fechar</button>
        </div>
      </div>
    </div>
  )
}
