// Ajuda: em qual borne do WISE-4051 vai cada sensor. A foto do aparelho com uma linha de cada
// entrada DI (na régua de bornes, embaixo) até o nome que a máquina dá àquela entrada. Abre
// pelo "?" no Configurar medição (IoT) e na aba Semi Automático da máquina.
import { useState } from 'react'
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

// Onde a foto fica no desenho (escala 0,72: a régua fica legível e os nomes cabem dos lados)
const ESCALA = 0.72
const FOTO_X = 620 - (FOTO_LARGURA * ESCALA) / 2
const FOTO_Y = 8
const LARGURA = 1240
const ALTURA = 1060  // até a segunda linha do último rótulo da direita (8 linhas)
const PASSO_LINHAS = 48

const CONTADORES = new Set(['S2', 'S3', 'S5', 'S6'])
const COR = { contador: '#1961ac', sensor: '#f59e0b', outro: '#dc2626' }

interface Ligacao {
  chave: string
  /** Bornes de onde a linha sai (dois quando o rótulo vale para um par, como +Vs / −Vs) */
  bornes: string[]
  esquerda: boolean
  /** 0 = o mais perto da borda (desce menos); as linhas nunca se cruzam */
  ordem: number
  titulo: string
  detalhe: string
  cor: string
}

function pontoDoBorne(borne: string) {
  return { x: FOTO_X + X_PARAFUSO[borne] * ESCALA, y: FOTO_Y + Y_PARAFUSO * ESCALA }
}

export default function MapaWiseModal({ open, onFechar, entradas }: Props) {
  // Passar o mouse num rótulo (ou numa linha) destaca a ligação e esmaece as outras
  const [destaque, setDestaque] = useState<string | null>(null)
  if (!open) return null

  function nomeDe(canal: string) {
    const nome = entradas.find(e => e.canal === canal)?.nome?.trim() || TEXTOS_PADRAO_WISE[canal]?.nome || ''
    return nome.length > 36 ? `${nome.slice(0, 35)}…` : nome
  }

  // Sn = entrada DI(n-1). Cada borne desce e sai para o lado em que está: DI0..DI3 e DCOM0 para
  // a esquerda; DI4..DI7 e os bornes de alimentação/comunicação para a direita. O mais perto da
  // borda desce menos, então as linhas nunca se cruzam.
  const entrada = (n: number): Ligacao => {
    const canal = `S${n}`
    const di = n - 1
    const contador = CONTADORES.has(canal)
    return {
      chave: canal,
      bornes: [`DI${di}`],
      esquerda: di <= 3,
      // Direita: os quatro bornes de alimentação/comunicação estão mais perto da borda e ficam
      // nas linhas 0..3; os DI vêm depois (4..7)
      ordem: di <= 3 ? di : 4 + (7 - di),
      titulo: nomeDe(canal),
      detalhe: `${canal} · borne DI${di} · ${contador ? 'contador (pulsos)' : 'sensor (ativo / normal)'}`,
      cor: contador ? COR.contador : COR.sensor,
    }
  }
  const ligacoes: Ligacao[] = [
    ...[1, 2, 3, 4, 5, 6, 7, 8].map(entrada),
    { chave: 'DCOM0', bornes: ['DCOM0'], esquerda: true, ordem: 4, titulo: 'Comum dos sensores DI0 a DI3', detalhe: 'DCOM0 · negativo dos sensores', cor: COR.outro },
    { chave: 'Vs', bornes: ['+Vs', '-Vs'], esquerda: false, ordem: 0, titulo: 'Alimentação do WISE', detalhe: '+Vs e −Vs · 10 a 30 Vcc', cor: COR.outro },
    { chave: 'DATA', bornes: ['DATA+', 'DATA-'], esquerda: false, ordem: 1, titulo: 'Comunicação RS-485', detalhe: 'DATA+ e DATA− · não usado', cor: COR.outro },
    { chave: 'N/C', bornes: ['N/C'], esquerda: false, ordem: 2, titulo: 'Sem ligação', detalhe: 'N/C · fica vazio', cor: COR.outro },
    { chave: 'DCOM1', bornes: ['DCOM1'], esquerda: false, ordem: 3, titulo: 'Comum dos sensores DI4 a DI7', detalhe: 'DCOM1 · negativo dos sensores', cor: COR.outro },
  ]
  const yFimFoto = FOTO_Y + FOTO_ALTURA * ESCALA
  const posicao = (l: Ligacao) => ({
    y: yFimFoto + 44 + l.ordem * PASSO_LINHAS,
    xTexto: l.esquerda ? FOTO_X - 24 : FOTO_X + FOTO_LARGURA * ESCALA + 24,
  })

  return (
    <div className={modalOverlayNested} onClick={onFechar}>
      <div className={`${modalPanel} w-[1100px] max-w-[95vw] max-h-[92vh]`} onClick={e => e.stopPropagation()}>
        <div className={modalHeader}>
          <p className={modalTitle}>Ligações do WISE-4051</p>
          <p className={modalSubtitle}>Em qual borne vai cada sensor desta máquina. Os nomes são os da aba Semi Automático da máquina.</p>
        </div>

        <div className={modalBody}>
          <svg viewBox={`0 0 ${LARGURA} ${ALTURA}`} className="w-full h-auto select-none" role="img" aria-label="Foto do WISE-4051 com os sensores de cada entrada">
            <image href={fotoWise} x={FOTO_X} y={FOTO_Y} width={FOTO_LARGURA * ESCALA} height={FOTO_ALTURA * ESCALA} />

            {/* Linhas de cada entrada até o sensor */}
            {ligacoes.map(l => {
              const { y, xTexto } = posicao(l)
              const xFim = l.esquerda ? xTexto + 8 : xTexto - 8
              const pontos = l.bornes.map(pontoDoBorne)
              // Com dois bornes, a horizontal começa no mais afastado do rótulo: os dois descem
              // até ela e seguem juntos até o texto
              const xSaida = l.esquerda ? Math.max(...pontos.map(p => p.x)) : Math.min(...pontos.map(p => p.x))
              const emDestaque = destaque === l.chave
              const esmaecida = destaque !== null && !emDestaque
              const largura = emDestaque ? 4 : 2
              return (
                <g
                  key={l.chave}
                  opacity={esmaecida ? 0.3 : 1}
                  onMouseEnter={() => setDestaque(l.chave)}
                  onMouseLeave={() => setDestaque(null)}
                  style={{ cursor: 'default', transition: 'opacity 120ms' }}
                >
                  {pontos.map(p => (
                    <g key={p.x}>
                      <circle cx={p.x} cy={p.y} r={emDestaque ? 7 : 6} fill={emDestaque ? l.cor : 'none'} fillOpacity={0.25} stroke={l.cor} strokeWidth={emDestaque ? 3 : 2.5} />
                      <line x1={p.x} y1={p.y + 6} x2={p.x} y2={y} stroke={l.cor} strokeWidth={largura} />
                    </g>
                  ))}
                  <line x1={xSaida} y1={y} x2={xFim} y2={y} stroke={l.cor} strokeWidth={largura} />
                  {/* Área invisível atrás do texto, para o mouse pegar o rótulo inteiro */}
                  <rect x={l.esquerda ? xTexto - 330 : xTexto} y={y - 26} width={330} height={52} fill="transparent" />
                  <text x={xTexto} y={y - 5} textAnchor={l.esquerda ? 'end' : 'start'} fill={emDestaque ? l.cor : undefined} className={emDestaque ? undefined : 'fill-texto'} fontSize={19} fontWeight={600}>
                    {l.titulo}
                  </text>
                  <text x={xTexto} y={y + 19} textAnchor={l.esquerda ? 'end' : 'start'} className="fill-texto-2" fontSize={17}>
                    {l.detalhe}
                  </text>
                </g>
              )
            })}
          </svg>

          <div className="flex flex-col gap-1 text-xs text-texto-3">
            <div className="flex items-center gap-5">
              <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-[#1961ac] inline-block" /> contador: a máquina conta pulsos</span>
              <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-amber-500 inline-block" /> sensor: presença (ativo / normal)</span>
              <span className="flex items-center gap-1.5"><span className="w-3 h-0.5 bg-[#dc2626] inline-block" /> alimentação, comum e comunicação</span>
              <span className="ml-auto">O negativo de cada sensor vai no DCOM do seu grupo; o sinal, no DI da entrada.</span>
            </div>
          </div>
        </div>

        <div className={modalFooter}>
          <button onClick={onFechar} className={btnSecondary}>Fechar</button>
        </div>
      </div>
    </div>
  )
}
