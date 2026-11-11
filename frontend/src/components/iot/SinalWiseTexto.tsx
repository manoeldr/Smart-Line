// Qualidade do sinal Wi‑Fi de um WISE, lida do próprio aparelho (o nível de barrinhas da página
// dele, 0 a 5). Mostra o símbolo de barras de sinal (como no celular): quatro barras crescentes,
// as acesas na cor da qualidade e as outras apagadas — 4 verdes (nível 4 e 5), 3 verdes (nível 3),
// 2 laranja (nível 2), 1 vermelha (nível 0 e 1). A palavra, o nível e a hora ficam no hover.
// Sem leitura ainda, "—"; com a última leitura falhando, "sem leitura" e o motivo no hover.
import { tempoDesde } from '../../utils/tempo'

function qualidadeDoSinal(nivel: number): { texto: string; barras: 1 | 2 | 3 | 4; cor: string } {
  if (nivel >= 4) return { texto: 'Excelente', barras: 4, cor: 'text-emerald-600 dark:text-emerald-400' }
  if (nivel === 3) return { texto: 'Bom', barras: 3, cor: 'text-emerald-600 dark:text-emerald-400' }
  if (nivel === 2) return { texto: 'Fraco', barras: 2, cor: 'text-amber-500 dark:text-amber-400' }
  return { texto: 'Ruim', barras: 1, cor: 'text-red-600 dark:text-red-400' }
}

// Quatro barras de alturas crescentes, alinhadas embaixo; largura e altura do desenho iguais.
function BarrasDeSinal({ barras, cor }: { barras: 1 | 2 | 3 | 4; cor: string }) {
  const alturas = [7, 11, 15, 19]
  return (
    <svg width="20" height="20" viewBox="0 0 24 24" aria-hidden className="flex-shrink-0">
      {alturas.map((h, i) => (
        <rect
          key={i}
          x={2 + i * 5.5} y={22 - h} width="3.5" height={h} rx="1"
          className={i < barras ? cor : 'text-borda-forte'}
          fill="currentColor"
        />
      ))}
    </svg>
  )
}

interface Props {
  nivel: number | null | undefined
  lidoEmUtc: string | null | undefined
  erro: string | null | undefined
  agora: Date
}

export default function SinalWiseTexto({ nivel, lidoEmUtc, erro, agora }: Props) {
  if (nivel === null || nivel === undefined) {
    return (
      <span className="text-texto-3" title={erro ?? 'O sinal é lido do aparelho a cada minuto.'}>
        {erro ? 'sem leitura' : '—'}
      </span>
    )
  }
  const q = qualidadeDoSinal(nivel)
  return (
    <span className="inline-flex items-center" title={`${q.texto} · nível ${nivel} de 5${lidoEmUtc ? ` · lido ${tempoDesde(lidoEmUtc, agora)}` : ''}`}>
      <BarrasDeSinal barras={q.barras} cor={q.cor} />
    </span>
  )
}
