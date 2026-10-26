// Produção por hora da máquina de referência da linha (a crítica), como no detalhe dela: cada
// barra no início da hora; a hora em andamento tracejada, mais clara e com o horário em
// destaque; em cinza, por cima, a produção feita sem comunicação (fora do OEE).
//
// Mesmo gráfico na visão Linha do Dashboard, no Overview e no painel de fábrica — por isso mora
// aqui, e não dentro de uma das telas.
import { BarChart, Bar, Cell, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer } from 'recharts'
import type { LinhaDashboardDto } from '../../services/dashboardService'

// Produção em azul (o mesmo do relatório e do detalhe da máquina), em qualquer tema
export const COR_PRODUCAO = '#1961ac'

function formatarHora(dataIso: string) {
  return new Date(dataIso).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

export default function GraficoProducaoLinha({ dados }: { dados: LinhaDashboardDto }) {
  if (dados.producaoPorHora.length === 0) {
    return <p className="text-xs text-texto-3 text-center pt-24">Nenhuma produção registrada ainda</p>
  }

  const pontos = dados.producaoPorHora.map(p => ({
    hora: formatarHora(p.hora),
    fimDaHora: formatarHora(new Date(new Date(p.hora).getTime() + 3600000).toISOString()),
    parcial: p.parcial === true,
    producao: p.quantidade,
    // Sem valor (não 0) nas horas sem produção sem comunicação: a dica não mostra "Sem comunicação: 0".
    semComunicacao: p.semComunicacao ? p.semComunicacao : undefined,
  }))
  const temSemComunicacao = pontos.some(p => (p.semComunicacao ?? 0) > 0)

  return (
    <ResponsiveContainer width="100%" height="100%">
      <BarChart data={pontos} accessibilityLayer={false}>
        <CartesianGrid strokeDasharray="3 3" stroke="#e4e4e7" />
        <XAxis
          dataKey="hora"
          interval={0}
          tick={({ x, y, payload, index }) => {
            const atual = pontos[index]?.parcial === true
            return (
              <text
                x={x} y={Number(y) + 12} textAnchor="middle" fontSize={10}
                fill={atual ? 'var(--color-accent-600)' : '#71717a'}
                fontWeight={atual ? 700 : 400}
              >
                {payload.value}
              </text>
            )
          }}
        />
        <YAxis tick={{ fontSize: 10 }} width={50} />
        <Tooltip
          formatter={(valor, nome) => [Number(valor).toLocaleString('pt-BR'), nome]}
          labelFormatter={(rotulo, itens) => {
            const ponto = itens?.[0]?.payload as { parcial?: boolean; fimDaHora?: string } | undefined
            return ponto?.parcial
              ? `Em andamento: ${rotulo}–${ponto.fimDaHora} · parcial, atualiza a cada 5 min`
              : rotulo
          }}
        />
        <Bar dataKey="producao" name="Produção" stackId="producao" fill={COR_PRODUCAO}>
          {pontos.map((p, i) => (
            <Cell
              key={i}
              fill={p.parcial ? 'color-mix(in srgb, #1961ac 30%, transparent)' : COR_PRODUCAO}
              stroke={p.parcial ? 'var(--color-accent-600)' : 'none'}
              strokeWidth={p.parcial ? 1.5 : 0}
              strokeDasharray={p.parcial ? '4 3' : undefined}
            />
          ))}
        </Bar>
        {/* Produção feita sem comunicação: em cinza, em cima da normal (fora do OEE) */}
        {temSemComunicacao && <Bar dataKey="semComunicacao" name="Sem comunicação" stackId="producao" fill="#a1a1aa" />}
      </BarChart>
    </ResponsiveContainer>
  )
}
