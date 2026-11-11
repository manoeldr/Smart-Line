// Linha do tempo das máquinas da linha, uma barra por máquina na escala de horas — verde onde
// produziu, por cima as paradas (interna, falta de produto na entrada, saída acumulada, outras
// externas, programada) e os trechos sem comunicação (ver utils/timelineParadas).
//
// Só desenha: o detalhe da sessão de cada máquina vem de fora — no Overview pelo
// useSessoesDaLinha (que os outros blocos também usam), no painel de fábrica pelo endpoint
// público. Assim os dados são buscados uma vez só por tela.
import { useMemo } from 'react'
import type { SessaoDetalheDto } from '../../services/sessaoDetalheService'
import { cardPadded } from '../../styles/cards'
import { COR_TIMELINE as COR, montarTimeline, escalaHoras, horaCurta } from '../../utils/timelineParadas'
import Carregando from '../../components/Carregando'

interface Props {
  /** Uma por máquina com sessão, na ordem da linha. Nulo = ainda carregando. */
  sessoes: SessaoDetalheDto[] | null
  /** Instante a que os dados se referem (a parada em curso conta até aqui). */
  agoraMs: number
  titulo?: string
  /** Texto quando não há nada para desenhar. */
  vazio?: string
}

export default function TimelineMaquinas({
  sessoes,
  agoraMs,
  titulo = 'Linha do tempo das máquinas',
  vazio = 'Nenhuma máquina em medição',
}: Props) {
  const maquinas = useMemo(
    () => sessoes?.map(d => ({ nome: d.maquinaNome, ...montarTimeline(d, agoraMs) })) ?? null,
    [sessoes, agoraMs])

  const { inicioEscala, fimEscala, horas } = escalaHoras(maquinas ?? [])
  const largura = Math.max(1, fimEscala - inicioEscala)
  const x = (t: number) => ((Math.min(Math.max(t, inicioEscala), fimEscala) - inicioEscala) / largura) * 100
  // Com muitas horas, mostra uma marca sim, outra não, para não amontoar
  const passoMarca = horas.length > 14 ? 2 : 1

  return (
    <div className={cardPadded}>
      <div className="flex items-baseline justify-between mb-2">
        <p className="text-sm font-medium text-texto">{titulo}</p>
        <p className="text-[10px] text-texto-3">
          <span style={{ color: COR.rodando }}>■</span> produzindo{' '}
          <span style={{ color: COR.interna }}>■</span> interna{' '}
          <span style={{ color: COR.entrada }}>■</span> falta de produto na entrada{' '}
          <span style={{ color: COR.saida }}>■</span> saída acumulada{' '}
          <span style={{ color: COR.semComunicacao }}>■</span> sem comunicação
        </p>
      </div>
      {maquinas === null ? (
        <Carregando tamanho={28} className="h-56 flex items-center justify-center" />
      ) : maquinas.length === 0 ? (
        <div className="h-56 flex items-center justify-center text-xs text-texto-3">{vazio}</div>
      ) : (
        <div className="flex flex-col gap-1.5">
          {maquinas.map(m => (
            <div key={m.nome} className="flex items-center gap-2">
              <span className="w-24 flex-shrink-0 text-[11px] text-texto truncate" title={m.nome}>{m.nome}</span>
              <div className="relative flex-1 h-5 bg-superficie-2">
                <div
                  className="absolute top-0 h-full"
                  style={{ left: `${x(m.inicio)}%`, width: `${x(m.fim) - x(m.inicio)}%`, backgroundColor: COR.rodando }}
                  title={`${m.nome} · ${horaCurta(m.inicio)}–${m.emAndamento ? 'em andamento' : horaCurta(m.fim)}`}
                />
                {m.trechos.map((t, i) => (
                  <div
                    key={i}
                    className="absolute top-0 h-full"
                    style={{ left: `${x(t.inicio)}%`, width: `${Math.max(0.15, x(t.fim) - x(t.inicio))}%`, backgroundColor: COR[t.tipo] }}
                    title={t.texto}
                  />
                ))}
              </div>
            </div>
          ))}
          <div className="flex items-center gap-2">
            <span className="w-24 flex-shrink-0" />
            <div className="relative flex-1 h-4">
              {horas.map((t, i) => (
                i % passoMarca === 0 && (
                  <span key={t} className="absolute -translate-x-1/2 text-[10px] text-texto-3" style={{ left: `${x(t)}%` }}>
                    {horaCurta(t)}
                  </span>
                )
              ))}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
