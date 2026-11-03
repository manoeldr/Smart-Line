// Configuração da medição IoT (WISE), dentro do modal "Configurar medição".
// A máquina pode ter um ou mais WISE dedicados (Configurações → Máquina → IoT, até 4). Com
// mais de um, o modal mostra uma aba por WISE (WISE 1, WISE 2...) e cada aba tem a sua própria
// escolha de aparelho e de entradas; a produção é a soma dos contadores marcados em todos.
// Em cada aba o usuário escolhe o WISE na lista de cadastrados, com a situação de cada um (só
// em texto: conectado em verde, desconectado em amarelo, em uso em outra medição em vermelho);
// só dá para iniciar com todos conectados e livres. O WISE fica associado à máquina até
// finalizar a medição e depois fica livre para outra. O usuário escolhe o que ler: contadores
// de produção (S2, S5, S6) e refugo (S3), cada um com o seu multiplicador opcional (garrafas
// por ciclo), e os sensores (S1, S4, S7, S8) liga/desliga.
// Abre com a configuração da última medição IoT desta máquina (entradas, multiplicadores e,
// se ainda estiver conectado e livre, o mesmo aparelho); na primeira vez, o padrão: S2 e S3
// sem multiplicador e os quatro sensores ligados, em cada WISE.
// "Produção até então" (como no Manual): a leitura do contador da máquina ao iniciar; a
// produção do WISE soma a partir dela.
import { useEffect, useState, type ReactNode } from 'react'
import type { MaquinaLinha } from '../../types'
import { coletaIotService, type UltimaConfiguracaoIotDto } from '../../services/coletaIotService'
import { dispositivoIotService, type WiseDto } from '../../services/dispositivoIotService'
import { entradasWiseService, type EntradaWiseDto } from '../../services/entradasWiseService'
import BotaoAjudaWise from '../../components/iot/BotaoAjudaWise'
import { mensagemErro } from '../../services/api'
import Switch from '../../components/Switch'
import WiseDaMedicao from '../../components/iot/WiseDaMedicao'
import { situacaoDoIp } from '../../components/iot/situacaoWise'
import { btnPrimary, btnSecondarySm, btnToggle } from '../../styles/buttons'
import { inputBase, inputMdFull, label } from '../../styles/inputs'
import { modalBody, modalFooter } from '../../styles/modals'

const CONTADORES_PRODUCAO = ['S2', 'S5', 'S6']
const CONTADORES_REJEITO = ['S3']
const SENSORES = ['S1', 'S4', 'S7', 'S8']

// Nomes enquanto os textos da máquina não chegam (ou se a consulta falhar).
const NOMES_PADRAO: Record<string, string> = {
  S1: 'Acúmulo mínimo na entrada',
  S2: 'Contador de produção (entrada 1)',
  S3: 'Contador de refugo',
  S4: 'Acúmulo na saída (caixas/pallets)',
  S5: 'Contador de produção (entrada 2)',
  S6: 'Contador de produção (entrada 3)',
  S7: 'Acúmulo na saída de garrafas',
  S8: 'Falta de garrafas na entrada',
}

interface CanalConfig {
  ligado: boolean
  comMultiplicador: boolean
  multiplicador: string
}

function configuracaoPadrao(): Record<string, CanalConfig> {
  const ligados = new Set(['S2', 'S3', ...SENSORES])
  return Object.fromEntries(
    Object.keys(NOMES_PADRAO).map(c => [c, { ligado: ligados.has(c), comMultiplicador: false, multiplicador: '' }])
  )
}

// Escolhas de um dos WISE da medição: o aparelho (IP) e as entradas marcadas nele.
interface WiseConfig {
  ip: string
  canais: Record<string, CanalConfig>
}

function wisesPadrao(quantidade: number): Record<number, WiseConfig> {
  return Object.fromEntries(
    Array.from({ length: quantidade }, (_, i) => [i + 1, { ip: '', canais: configuracaoPadrao() }])
  )
}

// As escolhas da última medição desta máquina viram o estado inicial de cada WISE: as entradas
// que estavam marcadas (com os multiplicadores) e o aparelho usado. WISE que não existia na
// última medição fica no padrão.
function wisesDaUltima(quantidade: number, ultima: UltimaConfiguracaoIotDto): Record<number, WiseConfig> {
  const base = wisesPadrao(quantidade)
  for (const w of ultima.wises) {
    if (!(w.numero in base) || w.canais.length === 0) continue
    const canais = Object.fromEntries(Object.keys(NOMES_PADRAO).map(c => {
      const usado = w.canais.find(x => x.canal === c)
      const comMultiplicador = !!usado && usado.multiplicador > 1
      return [c, { ligado: !!usado, comMultiplicador, multiplicador: comMultiplicador ? String(usado!.multiplicador) : '' }]
    }))
    base[w.numero] = { ip: w.enderecoIp, canais }
  }
  return base
}

const INTERVALO_WISE_MS = 5000

interface Props {
  maquina: MaquinaLinha
  // Seletor "Forma de medição" do modal, mostrado no topo
  seletorForma: ReactNode
  onCancelar: () => void
  onIniciada: (mensagem: string, aviso?: string | null) => void
}

export default function ConfigurarSemiAuto({ maquina, seletorForma, onCancelar, onIniciada }: Props) {
  const [velocidadeNominal, setVelocidadeNominal] = useState(String(maquina.velocidadeNominal ?? ''))
  const [sobreVelocidade, setSobreVelocidade] = useState(String(maquina.sobreVelocidade ?? 0))
  const [producaoInicial, setProducaoInicial] = useState('')
  // Quantos WISE a máquina tem (1 a 4) e as escolhas de cada um; a aba aberta é o "WISE atual".
  const quantidadeWise = Math.min(4, Math.max(1, maquina.quantidadeWise ?? 1))
  const numeros = Array.from({ length: quantidadeWise }, (_, i) => i + 1)
  const [porWise, setPorWise] = useState<Record<number, WiseConfig>>(() => wisesPadrao(quantidadeWise))
  const [wiseAtual, setWiseAtual] = useState(1)
  // Enquanto a última configuração da máquina não chega, as entradas ficam escondidas (evita
  // mostrar o padrão e trocar na cara da pessoa)
  const [ultimaCarregada, setUltimaCarregada] = useState(false)
  const [veioDaUltima, setVeioDaUltima] = useState<string | null>(null)
  const atual = porWise[wiseAtual]
  const canais = atual.canais
  const ipWise = atual.ip

  const [wises, setWises] = useState<WiseDto[] | null>(null)
  const [erroWises, setErroWises] = useState<string | null>(null)
  const [agora, setAgora] = useState(new Date())
  const [textos, setTextos] = useState<EntradaWiseDto[]>([])

  const [iniciando, setIniciando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  // WISE cadastrados e a situação de cada um (conectado, livre, em medição), atualizados
  // enquanto o modal está aberto.
  useEffect(() => {
    let ativo = true
    async function atualizar() {
      try {
        const lista = await dispositivoIotService.listar()
        if (!ativo) return
        setWises(lista)
        setErroWises(null)
      } catch (e) {
        if (ativo) setErroWises(mensagemErro(e, 'Não foi possível consultar os WISE.'))
      } finally {
        if (ativo) setAgora(new Date())
      }
    }
    atualizar()
    const id = setInterval(atualizar, INTERVALO_WISE_MS)
    return () => { ativo = false; clearInterval(id) }
  }, [])

  // Última medição IoT desta máquina: o modal abre do jeito que ela foi configurada.
  useEffect(() => {
    let ativo = true
    coletaIotService.ultimaConfiguracao(maquina.id)
      .then(ultima => {
        if (!ativo) return
        if (ultima && ultima.wises.length > 0) {
          setPorWise(wisesDaUltima(quantidadeWise, ultima))
          setVeioDaUltima(ultima.iniciadoEm)
        }
      })
      .catch(() => { /* sem ela, fica o padrão */ })
      .finally(() => { if (ativo) setUltimaCarregada(true) })
    return () => { ativo = false }
  }, [maquina.id, quantidadeWise])

  // Textos das entradas da máquina (catálogo): nomes dos canais.
  useEffect(() => {
    let ativo = true
    entradasWiseService.obter(maquina.maquinaId)
      .then(t => { if (ativo) setTextos(t) })
      .catch(() => { /* sem eles, ficam os nomes padrão */ })
    return () => { ativo = false }
  }, [maquina.maquinaId])

  function nome(canal: string) {
    return textos.find(e => e.canal === canal)?.nome ?? NOMES_PADRAO[canal]
  }

  function alterar(canal: string, mudanca: Partial<CanalConfig>) {
    setPorWise(p => ({
      ...p,
      [wiseAtual]: { ...p[wiseAtual], canais: { ...p[wiseAtual].canais, [canal]: { ...p[wiseAtual].canais[canal], ...mudanca } } },
    }))
  }

  function setIpWise(ip: string) {
    setPorWise(p => ({ ...p, [wiseAtual]: { ...p[wiseAtual], ip } }))
  }

  function multiplicadorValido(c: CanalConfig) {
    if (!c.ligado || !c.comMultiplicador) return true
    const n = Number(c.multiplicador)
    return Number.isInteger(n) && n >= 1
  }

  // Produção: ao menos um contador em qualquer WISE. Multiplicadores: válidos em todos.
  const semProducao = !numeros.some(n => CONTADORES_PRODUCAO.some(c => porWise[n].canais[c].ligado))
  const multiplicadorInvalido = numeros.some(n =>
    [...CONTADORES_PRODUCAO, ...CONTADORES_REJEITO].some(c => !multiplicadorValido(porWise[n].canais[c])))
  const velocidadeInvalida = !(Number(velocidadeNominal) > 0)
  // Vazio = 0; senão um número inteiro, sem negativo.
  const producaoInicialInvalida = producaoInicial !== ''
    && !(Number.isInteger(Number(producaoInicial)) && Number(producaoInicial) >= 0)

  // Cada WISE precisa de um aparelho cadastrado, conectado e livre; dois WISE não podem ser o mesmo aparelho.
  function wiseEscolhidoOk(n: number) {
    const ip = porWise[n].ip
    return wises !== null && wises.some(w => w.enderecoIp === ip && w.cadastrado)
      && situacaoDoIp(ip, wises).situacao === 'Conectado'
  }
  const wisesOk = numeros.every(wiseEscolhidoOk)
    && new Set(numeros.map(n => porWise[n].ip)).size === numeros.length
  // Nos outros WISE, o aparelho já escolhido aqui aparece como ocupado
  const ipsEscolhidosEmOutros = Object.fromEntries(
    numeros.filter(n => n !== wiseAtual && porWise[n].ip).map(n => [porWise[n].ip, n]))
  const podeIniciar = ultimaCarregada && wisesOk && !semProducao && !multiplicadorInvalido && !velocidadeInvalida && !producaoInicialInvalida && !iniciando

  // Para marcar a aba: WISE sem aparelho escolhido, ou com algo inválido nele.
  function abaIncompleta(n: number) {
    const c = porWise[n].canais
    return !wiseEscolhidoOk(n)
      || [...CONTADORES_PRODUCAO, ...CONTADORES_REJEITO].some(k => !multiplicadorValido(c[k]))
  }

  function canaisDoPedido(c: Record<string, CanalConfig>) {
    return Object.entries(c)
      .filter(([, x]) => x.ligado)
      .map(([canal, x]) => ({ canal, multiplicador: x.comMultiplicador ? Number(x.multiplicador) : 1 }))
  }

  async function iniciar() {
    setIniciando(true)
    setErro(null)
    try {
      const lista = numeros.map(n => ({ numero: n, enderecoIp: porWise[n].ip.trim(), canais: canaisDoPedido(porWise[n].canais) }))
      const iniciada = await coletaIotService.iniciar({
        maquinaLinhaId: maquina.id,
        enderecoIpWise: lista[0].enderecoIp,
        velocidadeNominal: Number(velocidadeNominal),
        sobreVelocidade: Number(sobreVelocidade) || 0,
        producaoInicial: maquina.medeProducao ? Number(producaoInicial) || 0 : null,
        canais: lista[0].canais,
        wises: lista,
      })
      const quais = quantidadeWise === 1
        ? `o WISE ${lista[0].enderecoIp}`
        : `os WISE ${lista.map(w => w.enderecoIp).join(', ')}`
      onIniciada(`Coleta IoT iniciada na ${maquina.maquinaNome} com ${quais}.`, iniciada.avisoContadores)
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível iniciar a coleta.'))
    } finally {
      setIniciando(false)
    }
  }

  function linhaContador(canal: string) {
    const c = canais[canal]
    return (
      <div key={canal} className="grid grid-cols-[1fr_auto_5.5rem] items-center gap-3 py-1.5">
        <div className="flex items-center gap-2 min-w-0 text-xs text-texto">
          <Switch checked={c.ligado} onChange={v => alterar(canal, { ligado: v })} />
          <span onClick={() => alterar(canal, { ligado: !c.ligado })} className="truncate cursor-pointer">{canal} - {nome(canal)}</span>
        </div>
        <div className="flex items-center gap-2">
          <span className="text-[10px] text-texto-3">Multiplicador</span>
          <Switch
            checked={c.comMultiplicador}
            disabled={!c.ligado}
            onChange={v => alterar(canal, { comMultiplicador: v, multiplicador: v ? c.multiplicador : '' })}
          />
        </div>
        {c.ligado && c.comMultiplicador ? (
          <input
            type="number" min="1" step="1"
            value={c.multiplicador}
            onChange={e => alterar(canal, { multiplicador: e.target.value })}
            placeholder="garrafas"
            title="Garrafas por ciclo (por pulso do contador)"
            className={`${inputBase} ${!multiplicadorValido(c) && c.multiplicador !== '' ? 'ring-1 ring-red-500' : ''}`}
          />
        ) : (
          <span />
        )}
      </div>
    )
  }

  return (
    <>
      <div className={modalBody}>
        {seletorForma}

        {erro && (
          <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">
            {erro}
          </div>
        )}

        {/* Velocidade */}
        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className={label}>Velocidade nominal (garrafas/h)</label>
            <input type="number" min="0" value={velocidadeNominal} onChange={e => setVelocidadeNominal(e.target.value)} className={inputMdFull} />
          </div>
          <div>
            <label className={label}>Sobre velocidade (%)</label>
            <input type="number" min="0" max="100" value={sobreVelocidade} onChange={e => setSobreVelocidade(e.target.value)} className={inputMdFull} />
          </div>
        </div>

        {/* Produção até então — só faz sentido se a máquina mede produção */}
        {maquina.medeProducao && (
          <div>
            <label className={label}>Produção até então</label>
            <input
              type="number" min="0" step="1"
              value={producaoInicial}
              onChange={e => setProducaoInicial(e.target.value)}
              placeholder="Leitura atual do contador"
              className={`${inputMdFull} ${producaoInicialInvalida ? 'ring-1 ring-red-500' : ''}`}
            />
          </div>
        )}

        {/* Com mais de um WISE, uma aba por aparelho: cada uma com o seu WISE e as suas entradas */}
        {quantidadeWise > 1 && (
          <div>
            <label className="text-xs text-texto-2 mb-2 block">WISE da máquina</label>
            <div className="grid gap-2" style={{ gridTemplateColumns: `repeat(${quantidadeWise}, minmax(0, 1fr))` }}>
              {numeros.map(n => (
                <button key={n} type="button" onClick={() => setWiseAtual(n)} className={btnToggle(wiseAtual === n)}>
                  WISE {n}
                  {wiseAtual !== n && abaIncompleta(n) && (
                    <span className="ml-1 text-amber-600 dark:text-amber-400" title="Falta escolher o aparelho ou há algo a corrigir">•</span>
                  )}
                </button>
              ))}
            </div>
            <p className="text-[10px] text-texto-3 mt-1">
              A produção soma os contadores marcados em todos os WISE. As regras de parada de cada WISE olham só os sensores dele.
            </p>
          </div>
        )}

        {/* WISE desta medição (da aba atual): escolhido da lista de cadastrados */}
        <WiseDaMedicao
          ip={ipWise}
          onChangeIp={setIpWise}
          wises={wises}
          erroLista={erroWises}
          agora={agora}
          titulo={quantidadeWise > 1 ? `Aparelho do WISE ${wiseAtual}` : undefined}
          escolhidosEmOutros={ipsEscolhidosEmOutros}
        />

        {!ultimaCarregada ? (
          <p className="text-xs text-texto-3">Carregando a configuração da última medição...</p>
        ) : (
        <>
        {veioDaUltima && (
          <p className="text-[10px] text-texto-3">
            Entradas{quantidadeWise > 1 ? ', aparelhos' : ' e aparelho'} como na última medição desta máquina ({new Date(veioDaUltima).toLocaleDateString('pt-BR')}). Mude o que for diferente desta vez.
          </p>
        )}

        {/* Contadores */}
        <div>
          <div className="flex items-center justify-between mb-1">
            <label className="text-xs text-texto-2 block">Produção{quantidadeWise > 1 ? ` · WISE ${wiseAtual}` : ''}</label>
            <BotaoAjudaWise entradas={textos.map(t => ({ canal: t.canal, nome: t.nome }))} />
          </div>
          {CONTADORES_PRODUCAO.map(linhaContador)}
          {semProducao && <p className="text-[10px] text-red-600 dark:text-red-400 mt-1">Marque ao menos um contador de produção{quantidadeWise > 1 ? ' em algum dos WISE' : ''}.</p>}
        </div>
        <div>
          <label className="text-xs text-texto-2 mb-1 block">Refugo{quantidadeWise > 1 ? ` · WISE ${wiseAtual}` : ''}</label>
          {CONTADORES_REJEITO.map(linhaContador)}
        </div>

        {/* Sensores */}
        <div>
          <label className="text-xs text-texto-2 mb-1 block">Sensores{quantidadeWise > 1 ? ` · WISE ${wiseAtual}` : ''}</label>
          {SENSORES.map(canal => (
            <div key={canal} className="flex items-center justify-between gap-2 py-1.5">
              <span className="text-xs text-texto truncate">{canal} - {nome(canal)}</span>
              <Switch checked={canais[canal].ligado} onChange={v => alterar(canal, { ligado: v })} />
            </div>
          ))}
        </div>
        </>
        )}
      </div>

      <div className={modalFooter}>
        <button onClick={onCancelar} disabled={iniciando} className={btnSecondarySm}>Cancelar</button>
        <button onClick={iniciar} disabled={!podeIniciar} className={btnPrimary}>
          {iniciando ? 'Iniciando...' : 'Iniciar coleta'}
        </button>
      </div>

    </>
  )
}
