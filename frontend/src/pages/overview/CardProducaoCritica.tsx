// Overview: produção por hora da máquina de referência da linha (a crítica, ou a de pior OEE
// quando a crítica não está medindo). É o mesmo gráfico da visão Linha do Dashboard e do
// detalhe da máquina — aqui ele fica ao lado do principal motivo de parada.
import type { LinhaDashboardDto } from '../../services/dashboardService'
import { cardPadded } from '../../styles/cards'
import { areaGrafico } from '../../styles/graficos'
import GraficoProducaoLinha from '../../components/graficos/GraficoProducaoLinha'
import Carregando from '../../components/Carregando'

export default function CardProducaoCritica({ dados }: { dados: LinhaDashboardDto | null | undefined }) {
  const referencia = dados?.maquinas.find(m => m.referencia)

  return (
    <div className={`${cardPadded} ${areaGrafico} flex flex-col`}>
      <div className="flex items-baseline justify-between mb-2 flex-shrink-0">
        <p className="text-sm font-medium text-texto">
          Produção por hora
          {referencia ? <span className="text-texto-2 font-normal"> · {referencia.nome}</span> : ''}
        </p>
      </div>
      {dados === undefined ? (
        <Carregando tamanho={28} className="flex-1 min-h-56 flex items-center justify-center" />
      ) : !dados || !referencia ? (
        <div className="flex-1 min-h-56 flex items-center justify-center text-xs text-texto-3">Nenhuma máquina em medição</div>
      ) : (
        <div className="flex-1 min-h-56">
          <GraficoProducaoLinha dados={dados} />
        </div>
      )}
    </div>
  )
}
