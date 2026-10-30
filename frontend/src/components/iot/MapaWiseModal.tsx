// Ajuda: em qual borne do WISE-4051 vai cada sensor. A foto do aparelho com uma linha de cada
// entrada DI (na régua de bornes, embaixo) até o nome que a máquina dá àquela entrada. Abre
// pelo "?" no Configurar medição (IoT) e na aba Semi Automático da máquina.
import { modalOverlayNested, modalPanel, modalHeader, modalTitle, modalSubtitle, modalBody, modalFooter } from '../../styles/modals'
import { btnSecondary } from '../../styles/buttons'
import { TEXTOS_PADRAO_WISE } from '../../utils/entradasWise'
import fotoWise from '../../assets/wise-4051.png'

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

// A foto tem 464 × 859 px. Centro de cada parafuso da régua, em px da foto (medido na imagem),
// na ordem do aparelho: DI0 DI1 DI2 DI3 DCOM0 DI4 DI5 DI6 DI7 DCOM1 N/C DATA+ DATA- +Vs -Vs.
const FOTO_LARGURA = 464
const FOTO_ALTURA = 859
const Y_PARAFUSO = 836
const X_PARAFUSO: Record<string, number> = {
  DI0: 88, DI1: 108, DI2: 129, DI3: 149, DCOM0: 170, DI4: 190, DI5: 210, DI6: 230, DI7: 251,
  DCOM1: 271, 'N/C': 291, 'DATA+': 312, 'DATA-': 332, '+Vs': 352, '-Vs': 372,
}

// Onde a foto fica no desenho (escala 0,8: a régua fica legível e os nomes cabem dos lados)
const ESCALA = 0.8
const FOTO_X = 620 - (FOTO_LARGURA * ESCALA) / 2
const FOTO_Y = 8
const LARGURA = 1240
const ALTURA = 880   // até a segunda linha do último nome (a legenda dos outros bornes fica fora do desenho)

const CONTADORES = new Set(['S2', 'S3', 'S5', 'S6'])

function pontoDoBorne(borne: string) {
  return { x: FOTO_X + X_PARAFUSO[borne] * ESCALA, y: FOTO_Y + Y_PARAFUSO * ESCALA }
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
  const yFimFoto = FOTO_Y + FOTO_ALTURA * ESCALA
  const ligacoes = [1, 2, 3, 4, 5, 6, 7, 8].map(n => {
    const canal = `S${n}`
    const di = n - 1
    const esquerda = di <= 3
    const ordem = esquerda ? di : 7 - di
    const y = yFimFoto + 40 + ordem * 40
    const borne = pontoDoBorne(`DI${di}`)
    const xTexto = esquerda ? FOTO_X - 24 : FOTO_X + FOTO_LARGURA * ESCALA + 24
    return { canal, di, esquerda, y, borne, xTexto, nome: nomeDe(canal), contador: CONTADORES.has(canal) }
  })

  return (
    <div className={modalOverlayNested} onClick={onFechar}>
      <div className={`${modalPanel} w-[960px] max-w-[95vw] max-h-[92vh]`} onClick={e => e.stopPropagation()}>
        <div className={modalHeader}>
          <p className={modalTitle}>Ligações do WISE-4051</p>
          <p className={modalSubtitle}>Em qual borne vai cada sensor desta máquina. Os nomes são os da aba Semi Automático da máquina.</p>
        </div>

        <div className={`${modalBody} bg-white`}>
          <svg viewBox={`0 0 ${LARGURA} ${ALTURA}`} className="w-full h-auto select-none" role="img" aria-label="Foto do WISE-4051 com os sensores de cada entrada">
            <image href={fotoWise} x={FOTO_X} y={FOTO_Y} width={FOTO_LARGURA * ESCALA} height={FOTO_ALTURA * ESCALA} />

            {/* Linhas de cada entrada até o sensor */}
            {ligacoes.map(l => {
              const xFim = l.esquerda ? l.xTexto + 8 : l.xTexto - 8
              const cor = l.contador ? '#1961ac' : '#f59e0b'
              return (
                <g key={l.canal}>
                  <circle cx={l.borne.x} cy={l.borne.y} r={6} fill="none" stroke={cor} strokeWidth={2.5} />
                  <polyline
                    points={`${l.borne.x},${l.borne.y + 6} ${l.borne.x},${l.y} ${xFim},${l.y}`}
                    fill="none"
                    stroke={cor}
                    strokeWidth={2}
                  />
                  <text x={l.xTexto} y={l.y - 4} textAnchor={l.esquerda ? 'end' : 'start'} fill="#18181b" fontSize={14} fontWeight={600}>
                    {l.nome}
                  </text>
                  <text x={l.xTexto} y={l.y + 13} textAnchor={l.esquerda ? 'end' : 'start'} fill="#71717a" fontSize={11}>
                    {l.canal} · borne DI{l.di} · {l.contador ? 'contador (pulsos)' : 'sensor (ativo / normal)'}
                  </text>
                </g>
              )
            })}
          </svg>

          <div className="flex flex-col gap-1 text-[11px] text-[#71717a]">
            <div className="flex items-center gap-5">
              <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-[#1961ac] inline-block" /> contador: a máquina conta pulsos</span>
              <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-amber-500 inline-block" /> sensor: presença (ativo / normal)</span>
              <span className="ml-auto">O negativo de cada sensor vai no DCOM; o sinal, no DI da entrada.</span>
            </div>
            <p>DCOM0 e DCOM1: comum (negativo) dos sensores · +Vs / −Vs: alimentação 10 a 30 Vcc · DATA+ / DATA−: RS-485 (não usado) · N/C: sem ligação</p>
          </div>
        </div>

        <div className={modalFooter}>
          <button onClick={onFechar} className={btnSecondary}>Fechar</button>
        </div>
      </div>
    </div>
  )
}
