// Visão → Estatísticas: o que uma câmera contou no dia, a partir das leituras recebidas do
// sistema de visão. O dia é o do filtro de data do topo (sem filtro = hoje, atualizando a
// cada 30 s) e a câmera é escolhida entre as da linha do topo. Os totais em cima; embaixo,
// um gráfico por hora para cada tipo de garrafa (cada um na sua escala, porque as tombadas
// são poucas perto das em pé) e o percentual de tombadas por hora.
import { useEffect, useState } from 'react'
import { useOutletContext } from 'react-router-dom'
import { Bar, BarChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { visaoService, type EstatisticasVisaoDto } from '../../services/visaoService'
import { mensagemErro } from '../../services/api'
import { useParametroUrl } from '../../hooks/useParametroUrl'
import { useCamerasDaLinha } from './useCamerasDaLinha'
import { corContador, numero, posicaoNaLinha, rotuloContador, tiposEmOrdem } from './contadores'
import SemCameras from './SemCameras'
import Carregando from '../../components/Carregando'
import { cardPadded, metricaBox, metricaLabel } from '../../styles/cards'
import { inputMd, labelSm } from '../../styles/inputs'
import { areaGrafico } from '../../styles/graficos'
import { hora as horaTexto } from '../../utils/tempo'

const INTERVALO_MS = 30000
const COR_EIXO = '#71717a'
const COR_PERCENTUAL = '#ef4444'

// Hoje no fuso local (o mesmo critério do filtro do topo).
function hojeTexto() {
  const d = new Date()
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}

// O dia inteiro ("yyyy-mm-dd") no fuso deste computador.
function limitesDoDia(dia: string): { inicio: Date; fim: Date } {
  const [ano, mes, d] = dia.split('-').map(Number)
  const inicio = new Date(ano, mes - 1, d)
  const fim = new Date(ano, mes - 1, d + 1)
  fim.setMilliseconds(-1)
  return { inicio, fim }
}

function percentual(parte: number, total: number): number | null {
  return total > 0 ? (parte / total) * 100 : null
}

type PontoHora = { hora: string; pctTombadas: number | null } & Record<string, number | string | null>

// Uma linha por hora do dia (até a hora de agora, se o dia é hoje), com zero onde não houve leitura.
function porHoraDoDia(dados: EstatisticasVisaoDto, tipos: string[], dia: string): PontoHora[] {
  const ultimaHora = dia === hojeTexto() ? new Date().getHours() : 23
  const contado = new Map(dados.porHora.map(h => [new Date(h.hora).getHours(), h.contadores]))
  const pontos: PontoHora[] = []
  for (let h = 0; h <= ultimaHora; h++) {
    const daHora = contado.get(h) ?? {}
    const ponto: PontoHora = { hora: `${String(h).padStart(2, '0')}h`, pctTombadas: null }
    let total = 0
    for (const tipo of tipos) {
      ponto[tipo] = daHora[tipo] ?? 0
      total += daHora[tipo] ?? 0
    }
    ponto.pctTombadas = percentual(daHora.tombadas ?? 0, total)
    pontos.push(ponto)
  }
  return pontos
}

function Dica({ active, payload, label, sufixo = '' }: {
  active?: boolean
  payload?: { name?: string; value?: number | string | null; color?: string }[]
  label?: string | number
  sufixo?: string
}) {
  if (!active || !payload?.length) return null
  return (
    <div className="bg-superficie border border-borda px-3 py-2 text-xs shadow-md">
      <p className="text-texto-2 mb-1">{label}</p>
      {payload.map(p => (
        <p key={p.name} style={{ color: p.color }}>
          {p.name}: {typeof p.value === 'number' ? p.value.toLocaleString('pt-BR', { maximumFractionDigits: 2 }) : '—'}{sufixo}
        </p>
      ))}
    </div>
  )
}

function Total({ rotulo, valor, cor }: { rotulo: string; valor: string; cor?: string }) {
  return (
    <div className={`${metricaBox} !p-3`}>
      <p className="text-xl font-medium text-texto tabular-nums">{valor}</p>
      <p className={`${metricaLabel} !text-[10px] flex items-center justify-center gap-1.5`}>
        {cor && <span className="w-2 h-2 flex-shrink-0" style={{ background: cor }} />}
        {rotulo}
      </p>
    </div>
  )
}

export default function Estatisticas() {
  // Filtro de data do topo: nulo = hoje (ao vivo)
  const { dataFiltro } = useOutletContext<{ dataFiltro: string | null }>()
  const dia = dataFiltro ?? hojeTexto()
  const aoVivo = dataFiltro === null

  const { linhaId, cameras, carregando: carregandoCameras, erro: erroCameras } = useCamerasDaLinha(INTERVALO_MS)
  // A câmera escolhida fica na URL (?camera=) para o F5 voltar nela; sem escolha, a primeira da linha
  const [cameraUrl, setCameraUrl] = useParametroUrl('camera')
  const camera = cameras.find(c => c.id === cameraUrl) ?? cameras[0] ?? null
  const cameraId = camera?.id ?? null

  const [dados, setDados] = useState<EstatisticasVisaoDto | null>(null)
  // Câmera e dia cujos dados estão na tela: "Carregando" só enquanto não forem os escolhidos
  const [carregado, setCarregado] = useState<string | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const pedido = cameraId ? `${cameraId}|${dia}` : null

  useEffect(() => {
    if (!cameraId) return
    let ativo = true
    const chave = `${cameraId}|${dia}`
    async function carregar() {
      try {
        const { inicio, fim } = limitesDoDia(dia)
        const resposta = await visaoService.estatisticas(cameraId!, inicio, fim)
        if (!ativo) return
        setDados(resposta)
        setCarregado(chave)
        setErro(null)
      } catch (e) {
        if (ativo) setErro(mensagemErro(e, 'Não foi possível carregar as estatísticas.'))
      }
    }
    carregar()
    // Dia passado não muda mais: só o de hoje se atualiza sozinho
    const id = aoVivo ? setInterval(carregar, INTERVALO_MS) : undefined
    return () => {
      ativo = false
      if (id) clearInterval(id)
    }
  }, [cameraId, dia, aoVivo])

  if (!linhaId) return <div className="p-4"><SemCameras temLinha={false} /></div>
  if (carregandoCameras) return <div className="p-10 flex justify-center"><Carregando tamanho={28} /></div>
  if (cameras.length === 0) {
    return (
      <div className="p-4 flex flex-col gap-3">
        {erroCameras && <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">{erroCameras}</div>}
        {!erroCameras && <SemCameras temLinha />}
      </div>
    )
  }

  const naTela = carregado === pedido ? dados : null
  const tipos = naTela ? tiposEmOrdem(naTela.totais, { em_pe: 0, tombadas: 0 }) : []
  const total = naTela ? Object.values(naTela.totais).reduce((soma, v) => soma + v, 0) : 0
  const pctTombadas = naTela ? percentual(naTela.totais.tombadas ?? 0, total) : null
  const pontos = naTela ? porHoraDoDia(naTela, tipos, dia) : []
  const diaTexto = dia.split('-').reverse().join('/')

  return (
    <div className="p-4 flex flex-col gap-3">
      {/* Câmera e período */}
      <div className={`${cardPadded} flex flex-wrap items-end gap-x-6 gap-y-3`}>
        <div>
          <label className={`${labelSm} block mb-1`} htmlFor="camera-estatisticas">Câmera</label>
          <select id="camera-estatisticas" value={cameraId ?? ''} onChange={e => setCameraUrl(e.target.value)} className={`${inputMd} min-w-64`}>
            {cameras.map(c => (
              <option key={c.id} value={c.id}>{c.nome ?? c.codigo} — {posicaoNaLinha(c.depoisDaMaquina)}</option>
            ))}
          </select>
        </div>
        <div className="text-xs text-texto-2">
          <p className="text-texto font-medium">{aoVivo ? `Hoje, ${diaTexto}` : diaTexto}</p>
          <p className="text-texto-3">
            {aoVivo ? 'Atualiza a cada 30 s. Para ver outro dia, use o filtro de data no topo.' : 'Dia escolhido no filtro de data do topo.'}
          </p>
        </div>
        {naTela && naTela.leituras > 0 && (
          <div className="text-xs text-texto-3 ml-auto text-right">
            <p>{numero(naTela.leituras)} leituras recebidas</p>
            <p>Última às {horaTexto(naTela.ultimaLeituraEm)}</p>
          </div>
        )}
      </div>

      {erro && (
        <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">{erro}</div>
      )}

      {!naTela && !erro && <div className="p-10 flex justify-center"><Carregando tamanho={28} /></div>}

      {naTela && naTela.leituras === 0 && (
        <div className={`${cardPadded} text-xs text-texto-2`}>
          <p className="text-sm font-medium text-texto mb-1">Nenhuma leitura neste dia</p>
          <p>O sistema de visão não enviou leituras desta câmera em {diaTexto}.</p>
        </div>
      )}

      {naTela && naTela.leituras > 0 && (
        <>
          {/* Totais do dia */}
          <div className="grid gap-px bg-borda border border-borda" style={{ gridTemplateColumns: `repeat(${tipos.length + 2}, minmax(0, 1fr))` }}>
            <Total rotulo="Total contado" valor={numero(total)} />
            {tipos.map(tipo => (
              <Total key={tipo} rotulo={rotuloContador(tipo)} valor={numero(naTela.totais[tipo] ?? 0)} cor={corContador(tipo, tipos)} />
            ))}
            <Total
              rotulo="% de tombadas"
              valor={pctTombadas === null ? '—' : `${pctTombadas.toLocaleString('pt-BR', { maximumFractionDigits: 2 })}%`}
            />
          </div>

          {/* Um gráfico por tipo de garrafa, cada um na sua escala */}
          <div className="grid grid-cols-1 xl:grid-cols-2 gap-3">
            {tipos.map(tipo => (
              <div key={tipo} className={cardPadded}>
                <p className="text-xs font-medium text-texto mb-3">{rotuloContador(tipo)} por hora</p>
                <div className={`h-56 ${areaGrafico}`}>
                  <ResponsiveContainer width="100%" height="100%">
                    <BarChart data={pontos} accessibilityLayer={false} margin={{ top: 4, right: 8, left: 0, bottom: 0 }}>
                      <CartesianGrid strokeDasharray="3 3" stroke="#e4e4e7" vertical={false} />
                      <XAxis dataKey="hora" tick={{ fontSize: 10, fill: COR_EIXO }} />
                      <YAxis
                        allowDecimals={false}
                        width={52}
                        tick={{ fontSize: 10, fill: COR_EIXO }}
                        tickFormatter={v => Number(v).toLocaleString('pt-BR')}
                      />
                      <Tooltip content={<Dica />} cursor={{ fill: 'color-mix(in srgb, #71717a 12%, transparent)' }} />
                      <Bar dataKey={tipo} name={rotuloContador(tipo)} fill={corContador(tipo, tipos)} isAnimationActive={false} />
                    </BarChart>
                  </ResponsiveContainer>
                </div>
              </div>
            ))}

            <div className={cardPadded}>
              <p className="text-xs font-medium text-texto mb-3">% de tombadas por hora</p>
              <div className={`h-56 ${areaGrafico}`}>
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={pontos} accessibilityLayer={false} margin={{ top: 4, right: 8, left: 0, bottom: 0 }}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#e4e4e7" vertical={false} />
                    <XAxis dataKey="hora" tick={{ fontSize: 10, fill: COR_EIXO }} />
                    <YAxis
                      width={52}
                      tick={{ fontSize: 10, fill: COR_EIXO }}
                      tickFormatter={v => `${Number(v).toLocaleString('pt-BR', { maximumFractionDigits: 1 })}%`}
                    />
                    <Tooltip content={<Dica sufixo="%" />} />
                    {/* Hora sem garrafas não tem percentual: a linha é interrompida ali */}
                    <Line
                      dataKey="pctTombadas"
                      name="% de tombadas"
                      stroke={COR_PERCENTUAL}
                      strokeWidth={2}
                      dot={{ r: 2.5 }}
                      connectNulls={false}
                      isAnimationActive={false}
                    />
                  </LineChart>
                </ResponsiveContainer>
              </div>
            </div>
          </div>
        </>
      )}
    </div>
  )
}
