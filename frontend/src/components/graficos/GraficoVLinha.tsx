// V-Graph da linha: a velocidade nominal de cada máquina na ordem da linha. Numa linha bem
// dimensionada o desenho é um "V": a máquina crítica no fundo (a mais lenta, que dita o ritmo)
// e as outras cada vez mais rápidas para os lados, para acumular antes e escoar depois. Por
// cima, o ritmo real das máquinas que mediram (a velocidade agora na medição ao vivo; a média
// da medição no relatório) e, sobre cada barra, um traço pontilhado vermelho no pico de produção
// (a maior velocidade momentânea da medição).
// Azul claro nas máquinas, o azul da produção na crítica e na linha do ritmo real.
// Usado no Overview e no Resumo geral do relatório — por isso mora aqui.
import { ComposedChart, Bar, Cell, Line, XAxis, YAxis, CartesianGrid, Tooltip, Legend, ResponsiveContainer } from 'recharts'
import { COR_PRODUCAO } from './GraficoProducaoLinha'
import { COR_NOMINAL, COR_PICO, type PontoVGraph } from '../../utils/vgraph'

function formatar(n: number) {
  return n.toLocaleString('pt-BR')
}

const NOMES: Record<string, string> = { nominal: 'Nominal', atual: 'Ritmo real', pico: 'Pico de produção' }

// Traço pontilhado na altura do pico, da largura da barra da máquina (o "ponto" de uma Line sem
// traço — um Scatter não serve num eixo de categorias: lê o nome da máquina como número).
function TracoPico(props: { cx?: number | null; cy?: number | null }) {
  const { cx, cy } = props
  if (cx == null || cy == null || Number.isNaN(cx) || Number.isNaN(cy)) return null
  return <line x1={cx - 26} x2={cx + 26} y1={cy} y2={cy} stroke={COR_PICO} strokeWidth={2} strokeDasharray="4 3" />
}

interface Props {
  pontos: PontoVGraph[]
  // Tamanho das fontes: 10 na tela, 9 no relatório
  fonte?: number
}

export default function GraficoVLinha({ pontos, fonte = 10 }: Props) {
  const temAtual = pontos.some(p => p.atual !== null)
  const temPico = pontos.some(p => p.pico !== null)
  return (
    <ResponsiveContainer width="100%" height="100%">
      <ComposedChart data={pontos} accessibilityLayer={false} margin={{ top: 8, right: 12, left: 0, bottom: 0 }}>
        <CartesianGrid strokeDasharray="3 3" stroke="#e4e4e7" vertical={false} />
        {/* Rótulo curto (a descrição/abreviação da máquina), na horizontal: a tela do Overview não pode rolar */}
        <XAxis dataKey="maquina" tick={{ fontSize: fonte }} interval={0} />
        <YAxis tick={{ fontSize: fonte }} width={56} tickFormatter={v => formatar(Number(v))} />
        <Tooltip
          cursor={{ fill: 'rgba(161, 161, 170, 0.12)' }}
          formatter={(valor, nome) => [`${formatar(Number(valor))} garrafas/h`, NOMES[String(nome)] ?? String(nome)]}
          labelFormatter={(rotulo, itens) => {
            const p = itens?.[0]?.payload as PontoVGraph | undefined
            const nome = p?.nome ?? String(rotulo)
            return p?.critica ? `${nome} (crítica)` : nome
          }}
        />
        {(temAtual || temPico) && <Legend wrapperStyle={{ fontSize: fonte }} formatter={v => NOMES[String(v)] ?? String(v)} />}
        <Bar dataKey="nominal" name="nominal" fill={COR_NOMINAL} maxBarSize={56} isAnimationActive={false}>
          {pontos.map((p, i) => <Cell key={i} fill={p.critica ? COR_PRODUCAO : COR_NOMINAL} />)}
        </Bar>
        {temPico && (
          <Line dataKey="pico" name="pico" stroke={COR_PICO} strokeWidth={0} strokeDasharray="4 3" dot={<TracoPico />} activeDot={false} isAnimationActive={false} legendType="plainline" />
        )}
        {temAtual && (
          <Line dataKey="atual" name="atual" type="monotone" stroke={COR_PRODUCAO} strokeWidth={2} dot={{ r: 3, fill: '#ffffff', strokeWidth: 2 }} connectNulls isAnimationActive={false} />
        )}
      </ComposedChart>
    </ResponsiveContainer>
  )
}
