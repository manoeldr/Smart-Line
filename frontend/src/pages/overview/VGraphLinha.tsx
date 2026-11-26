// Overview: card do V-Graph da linha (desenho em components/graficos/GraficoVLinha.tsx, o mesmo do
// Resumo geral do relatório). Com o filtro de data, o ritmo real sai da sessão daquele dia.
import type { Linha } from '../../types'
import type { LinhaDashboardDto } from '../../services/dashboardService'
import { cardPadded } from '../../styles/cards'
import { areaGrafico } from '../../styles/graficos'
import GraficoVLinha from '../../components/graficos/GraficoVLinha'
import { pontosVGraph } from '../../utils/vgraph'

// dados: visão Linha do Dashboard (traz o pico de produção e a velocidade agora de cada máquina); undefined = carregando
export default function VGraphLinha({ linha, comData = false, dados }: { linha: Linha | undefined; comData?: boolean; dados?: LinhaDashboardDto | null }) {
  const picos = Object.fromEntries((dados?.maquinas ?? []).map(m => [m.maquinaLinhaId, m.picoProducaoHora ?? null]))
  const ritmosAgora = Object.fromEntries((dados?.maquinas ?? []).map(m => [m.maquinaLinhaId, m.ritmoAgoraHora ?? null]))
  const pontos = linha ? pontosVGraph(linha.maquinas, comData, picos, ritmosAgora) : []

  return (
    <div className={`${cardPadded} ${areaGrafico} flex flex-col`}>
      <div className="flex items-baseline justify-between mb-2 flex-shrink-0">
        <p className="text-sm font-medium text-texto">
          V-Graph da linha
          {linha ? <span className="text-texto-2 font-normal"> · {linha.nome}</span> : ''}
        </p>
        <p className="text-[10px] text-texto-3">garrafas/h</p>
      </div>
      {pontos.length === 0 ? (
        <div className="flex-1 min-h-56 flex items-center justify-center text-xs text-texto-3">Nenhuma máquina na linha</div>
      ) : (
        <div className="flex-1 min-h-56">
          <GraficoVLinha pontos={pontos} />
        </div>
      )}
    </div>
  )
}
