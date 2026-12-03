// Configuração da medição Automática (PLC), dentro do modal "Configurar medição".
// Escolhe-se a tabela de PLC (Configurações → Tabelas de PLC) e informa-se o IP do PLC — que
// é de cada medição, não da tabela — e o DB, que vem da tabela e pode ser trocado.
// Só dá para iniciar depois de um "Testar leitura" que deu certo com o que está na tela: é a
// prova de que o sistema está enxergando o PLC. Mudar tabela, IP, DB ou a conexão pede novo teste.
// Abre com a configuração da última medição automática desta máquina.
// O Desenvolvedor pode ligar "Usar o simulador de PLC": no lugar do IP, escolhe um dos PLCs
// simulados (Desenvolvedor → Simulador de PLC) e a medição lê o DB montado nele.
import { useEffect, useState, type ReactNode } from 'react'
import type { MaquinaLinha } from '../../types'
import { useAuth } from '../../contexts/AuthContext'
import { tabelasPlcService, type TabelaPlcDto } from '../../services/tabelasPlcService'
import {
  coletaPlcService, CPUS_PLC, Z_PADRAO_PLC, Z_MAXIMO_PLC, type TesteLeituraPlcDto,
} from '../../services/coletaPlcService'
import { simuladorPlcService } from '../../services/simuladorPlcService'
import { mensagemErro } from '../../services/api'
import BalaoAjuda from '../../components/BalaoAjuda'
import Switch from '../../components/Switch'
import Carregando from '../../components/Carregando'
import { btnPrimary, btnSecondarySm } from '../../styles/buttons'
import { inputMdFull, label } from '../../styles/inputs'
import { modalBody, modalFooter } from '../../styles/modals'

interface Props {
  maquina: MaquinaLinha
  // Seletor "Forma de medição" do modal, mostrado no topo
  seletorForma: ReactNode
  onCancelar: () => void
  onIniciada: (mensagem: string, aviso?: string | null) => void
}

const natural = (texto: string) => /^\d+$/.test(texto.trim()) ? Number(texto.trim()) : null
const IP = /^(25[0-5]|2[0-4]\d|1?\d?\d)(\.(25[0-5]|2[0-4]\d|1?\d?\d)){3}$/

const rotuloComAjuda = `${label} flex items-center gap-1.5`

export default function ConfigurarAutomatico({ maquina, seletorForma, onCancelar, onIniciada }: Props) {
  const { usuario } = useAuth()
  const podeSimular = usuario?.nivel === 'Desenvolvedor'
  const [simulado, setSimulado] = useState(false)
  // Com o simulador: o nome do PLC simulado (faz as vezes do IP) e os que existem agora
  const [plcSimulado, setPlcSimulado] = useState('')
  const [plcsSimulados, setPlcsSimulados] = useState<string[]>([])
  const [velocidadeNominal, setVelocidadeNominal] = useState(String(maquina.velocidadeNominal ?? ''))
  const [sobreVelocidade, setSobreVelocidade] = useState(String(maquina.sobreVelocidade ?? 0))
  const [producaoInicial, setProducaoInicial] = useState('')

  const [tabelas, setTabelas] = useState<TabelaPlcDto[] | null>(null)
  const [erroCarga, setErroCarga] = useState<string | null>(null)
  const [veioDaUltima, setVeioDaUltima] = useState<string | null>(null)

  const [tabelaId, setTabelaId] = useState('')
  const [ip, setIp] = useState('')
  const [numeroDb, setNumeroDb] = useState('')
  const [multiplicador, setMultiplicador] = useState('1')
  const [z, setZ] = useState(String(Z_PADRAO_PLC))
  // Textos dos campos extras não obrigatórios ligados para esta medição
  const [opcionais, setOpcionais] = useState<string[]>([])

  const [avancado, setAvancado] = useState(false)
  const [rack, setRack] = useState('0')
  const [slot, setSlot] = useState('1')
  const [cpu, setCpu] = useState(CPUS_PLC[0].valor)
  const [porta, setPorta] = useState('102')

  // O último teste e com o quê ele foi feito: só vale enquanto a tela não mudar
  const [teste, setTeste] = useState<{ assinatura: string; resultado: TesteLeituraPlcDto } | null>(null)
  const [testando, setTestando] = useState(false)
  const [iniciando, setIniciando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  // Tabelas cadastradas e a última medição automática desta máquina, de uma vez: a tela só
  // aparece preenchida, sem trocar valores na cara da pessoa.
  useEffect(() => {
    let ativo = true
    async function carregar() {
      try {
        const [lista, ultima] = await Promise.all([
          tabelasPlcService.listar(),
          coletaPlcService.ultimaConfiguracao(maquina.id).catch(() => undefined),
        ])
        if (!ativo) return
        setTabelas(lista)

        const daUltima = ultima?.tabelaPlcId ? lista.find(t => t.id === ultima.tabelaPlcId) : undefined
        if (ultima && daUltima) {
          setTabelaId(daUltima.id)
          setIp(ultima.conexao.simulado ? '' : ultima.conexao.ip)
          if (ultima.conexao.simulado) setPlcSimulado(ultima.conexao.ip)
          setSimulado(ultima.conexao.simulado && podeSimular)
          setNumeroDb(String(ultima.conexao.numeroDb))
          setMultiplicador(String(ultima.multiplicador))
          setZ(String(ultima.tempoDeteccaoParadaSegundos))
          setOpcionais(ultima.camposOpcionais)
          setRack(String(ultima.conexao.rack))
          setSlot(String(ultima.conexao.slot))
          setCpu(ultima.conexao.cpu)
          setPorta(String(ultima.conexao.porta))
          setVeioDaUltima(ultima.iniciadoEm)
        } else if (lista.length === 1) {
          setTabelaId(lista[0].id)
          setNumeroDb(String(lista[0].numeroDb))
        }
      } catch (e) {
        if (ativo) setErroCarga(mensagemErro(e, 'Não foi possível carregar as tabelas de PLC.'))
      }
    }
    carregar()
    return () => { ativo = false }
  }, [maquina.id, podeSimular])

  // PLCs que o simulador tem agora (só o Desenvolvedor consulta); se o escolhido sumiu, fica o primeiro
  useEffect(() => {
    if (!podeSimular || !simulado) return
    let ativo = true
    simuladorPlcService.estado()
      .then(e => {
        if (!ativo) return
        const nomes = e.plcs.map(p => p.nome)
        setPlcsSimulados(nomes)
        setPlcSimulado(atual => nomes.includes(atual) ? atual : nomes[0] ?? '')
      })
      .catch(() => { if (ativo) setPlcsSimulados([]) })
    return () => { ativo = false }
  }, [podeSimular, simulado])

  const tabela = tabelas?.find(t => t.id === tabelaId) ?? null
  const camposOpcionais = tabela?.linhas.filter(l => l.uso === 'SoMostrar' && !l.obrigatorio) ?? []
  const linhasSemUso = tabela?.linhas.filter(l => l.uso === null) ?? []
  const semProducao = !!tabela && maquina.medeProducao && !tabela.linhas.some(l => l.uso === 'Producao')

  function escolherTabela(id: string) {
    setTabelaId(id)
    const escolhida = tabelas?.find(t => t.id === id)
    // O DB e os campos extras são da tabela: trocou a tabela, começam de novo
    setNumeroDb(escolhida ? String(escolhida.numeroDb) : '')
    setOpcionais([])
  }

  function alternarOpcional(texto: string, ligado: boolean) {
    setOpcionais(lista => ligado ? [...lista, texto] : lista.filter(t => t !== texto))
  }

  const ipValido = simulado ? plcSimulado !== '' : IP.test(ip.trim())
  // O que vai no campo de IP do pedido: o IP do PLC ou o nome do PLC simulado
  const endereco = simulado ? plcSimulado : ip.trim()
  const dbValido = (natural(numeroDb) ?? 0) >= 1
  const multiplicadorValido = (natural(multiplicador) ?? 0) >= 1
  const zNumero = natural(z)
  const zValido = zNumero !== null && zNumero <= Z_MAXIMO_PLC
  const conexaoValida = natural(rack) !== null && natural(slot) !== null
    && (natural(porta) ?? 0) >= 1 && (natural(porta) ?? 0) <= 65535
  const velocidadeInvalida = maquina.medeProducao && !(Number(velocidadeNominal) > 0)
  const producaoInicialInvalida = producaoInicial !== ''
    && !(Number.isInteger(Number(producaoInicial)) && Number(producaoInicial) >= 0)

  const podeTestar = !!tabela && ipValido && dbValido && conexaoValida && !testando && !iniciando

  // Tudo o que decide com qual PLC e qual tabela se fala: mudou, o teste anterior não vale mais
  const assinatura = [tabelaId, simulado ? `simulador:${plcSimulado}` : ip.trim(), numeroDb.trim(), rack.trim(), slot.trim(), cpu, porta.trim()].join('|')
  const testeAtual = teste?.assinatura === assinatura ? teste.resultado : null
  const plcVisto = testeAtual?.sucesso === true

  const podeIniciar = plcVisto && linhasSemUso.length === 0 && !semProducao && multiplicadorValido && zValido
    && !velocidadeInvalida && !producaoInicialInvalida && !iniciando && !testando

  function conexao() {
    return {
      tabelaPlcId: tabelaId,
      ip: endereco,
      numeroDb: Number(numeroDb.trim()),
      rack: Number(rack.trim()),
      slot: Number(slot.trim()),
      cpu,
      porta: Number(porta.trim()),
      simulado,
    }
  }

  async function testar() {
    setTestando(true)
    setErro(null)
    try {
      const resultado = await coletaPlcService.testarLeitura(conexao())
      setTeste({ assinatura, resultado })
    } catch (e) {
      setTeste(null)
      setErro(mensagemErro(e, 'Não foi possível testar a leitura.'))
    } finally {
      setTestando(false)
    }
  }

  async function iniciar() {
    setIniciando(true)
    setErro(null)
    try {
      await coletaPlcService.iniciar({
        ...conexao(),
        maquinaLinhaId: maquina.id,
        multiplicador: Number(multiplicador.trim()),
        tempoDeteccaoParadaSegundos: Number(z.trim()),
        velocidadeNominal: maquina.medeProducao ? Number(velocidadeNominal) : null,
        sobreVelocidade: Number(sobreVelocidade) || 0,
        producaoInicial: maquina.medeProducao ? Number(producaoInicial) || 0 : null,
        camposOpcionais: opcionais,
      })
      onIniciada(`Coleta automática iniciada na ${maquina.maquinaNome} com ${simulado ? `o PLC simulado ${plcSimulado}` : `o PLC ${ip.trim()}`}.`)
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível iniciar a coleta.'))
    } finally {
      setIniciando(false)
    }
  }

  const invalido = (ok: boolean, texto: string) => !ok && texto.trim() !== '' ? 'ring-1 ring-red-500' : ''

  return (
    <>
      <div className={modalBody}>
        {seletorForma}

        {erro && (
          <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">
            {erro}
          </div>
        )}

        {erroCarga ? (
          <p className="text-xs text-red-600 dark:text-red-400">{erroCarga}</p>
        ) : tabelas === null ? (
          <Carregando tamanho={16} />
        ) : tabelas.length === 0 ? (
          <p className="text-xs text-amber-700 dark:text-amber-300">
            Nenhuma tabela de PLC cadastrada. Cadastre em Configurações → Tabelas de PLC.
          </p>
        ) : (
        <>
        {/* Velocidade e produção até então — só fazem sentido se a máquina mede produção */}
        {maquina.medeProducao && (
          <>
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
          </>
        )}

        {veioDaUltima && (
          <p className="text-[10px] text-texto-3">
            Como na última medição automática desta máquina ({new Date(veioDaUltima).toLocaleDateString('pt-BR')}). Mude o que for diferente desta vez.
          </p>
        )}

        {/* Tabela */}
        <div>
          <label className={label}>Tabela de PLC</label>
          <select value={tabelaId} onChange={e => escolherTabela(e.target.value)} className={inputMdFull}>
            <option value="">Selecionar tabela</option>
            {tabelas.map(t => <option key={t.id} value={t.id}>{t.nome}</option>)}
          </select>
          {linhasSemUso.length > 0 && (
            <p className="text-[10px] text-amber-700 dark:text-amber-300 mt-1">
              Esta tabela ainda tem {linhasSemUso.length === 1 ? 'uma linha' : `${linhasSemUso.length} linhas`} sem "usar como"
              ({linhasSemUso.map(l => l.texto).join(', ')}). Defina em Configurações → Tabelas de PLC para poder iniciar.
            </p>
          )}
          {semProducao && (
            <p className="text-[10px] text-amber-700 dark:text-amber-300 mt-1">
              Esta máquina mede produção, mas a tabela não tem uma linha usada como Produção.
            </p>
          )}
        </div>

        {/* Só o Desenvolvedor: ler o simulador em vez de um PLC na rede */}
        {podeSimular && (
          <label className="flex items-center gap-2 text-xs text-texto">
            <Switch checked={simulado} onChange={setSimulado} />
            Usar o simulador de PLC
            <span className="text-texto-3">(Desenvolvedor → Simulador de PLC)</span>
          </label>
        )}

        {/* PLC */}
        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className={label}>{simulado ? 'PLC simulado' : 'IP do PLC'}</label>
            {simulado
              ? (
                <select value={plcSimulado} onChange={e => setPlcSimulado(e.target.value)} className={inputMdFull}>
                  {plcsSimulados.length === 0 && <option value="">Nenhum PLC simulado: crie em Desenvolvedor</option>}
                  {plcsSimulados.map(n => <option key={n} value={n}>{n}</option>)}
                </select>
              )
              : <input value={ip} onChange={e => setIp(e.target.value)} placeholder="192.168.0.1" className={`${inputMdFull} ${invalido(ipValido, ip)}`} />}
          </div>
          <div>
            <label className={rotuloComAjuda}>
              Número do DB
              <BalaoAjuda titulo="Número do DB">Vem da tabela. Troque se nesta máquina o DB for outro.</BalaoAjuda>
            </label>
            <input value={numeroDb} onChange={e => setNumeroDb(e.target.value)} inputMode="numeric" className={`${inputMdFull} ${invalido(dbValido, numeroDb)}`} />
          </div>
        </div>

        <div className="grid grid-cols-2 gap-3">
          <div>
            <label className={rotuloComAjuda}>
              Multiplicador
              <BalaoAjuda titulo="Multiplicador">Garrafas por unidade que o PLC conta.</BalaoAjuda>
            </label>
            <input value={multiplicador} onChange={e => setMultiplicador(e.target.value)} inputMode="numeric" className={`${inputMdFull} ${invalido(multiplicadorValido, multiplicador)}`} />
          </div>
          <div>
            <label className={rotuloComAjuda}>
              Detecção de parada (s)
              <BalaoAjuda titulo="Detecção de parada">
                Tempo que a máquina precisa ficar parada para registrar a parada. Com 0, toda parada é registrada.
              </BalaoAjuda>
            </label>
            <input value={z} onChange={e => setZ(e.target.value)} inputMode="numeric" className={`${inputMdFull} ${invalido(zValido, z)}`} />
          </div>
        </div>

        {/* Campos extras que se escolhe coletar */}
        {camposOpcionais.length > 0 && (
          <div>
            <label className="text-xs text-texto-2 mb-1 block">Campos extras a coletar</label>
            {camposOpcionais.map(l => (
              <div key={l.texto} className="flex items-center justify-between gap-2 py-1.5">
                <span className="text-xs text-texto truncate">{l.texto}</span>
                <Switch checked={opcionais.includes(l.texto)} onChange={v => alternarOpcional(l.texto, v)} />
              </div>
            ))}
          </div>
        )}

        {/* Conexão: quase nunca muda */}
        <div>
          <button type="button" onClick={() => setAvancado(a => !a)} className="text-xs text-texto-2 hover:text-texto">
            {avancado ? '▾' : '▸'} Avançado (rack, slot, CPU e porta)
          </button>
          {avancado && (
            <div className="grid grid-cols-4 gap-3 mt-2">
              <div>
                <label className={label}>Rack</label>
                <input value={rack} onChange={e => setRack(e.target.value)} inputMode="numeric" className={inputMdFull} />
              </div>
              <div>
                <label className={label}>Slot</label>
                <input value={slot} onChange={e => setSlot(e.target.value)} inputMode="numeric" className={inputMdFull} />
              </div>
              <div>
                <label className={label}>CPU</label>
                <select value={cpu} onChange={e => setCpu(e.target.value)} className={inputMdFull}>
                  {CPUS_PLC.map(c => <option key={c.valor} value={c.valor}>{c.rotulo}</option>)}
                </select>
              </div>
              <div>
                <label className={label}>Porta</label>
                <input value={porta} onChange={e => setPorta(e.target.value)} inputMode="numeric" className={inputMdFull} />
              </div>
            </div>
          )}
        </div>

        {/* Teste: é o que libera o Iniciar */}
        <div className="border border-borda p-3">
          <div className="flex items-center justify-between gap-3">
            <p className="text-xs text-texto-2">
              {plcVisto
                ? <span className="text-green-700 dark:text-green-400">PLC respondendo.</span>
                : 'Teste a leitura para confirmar que o sistema enxerga o PLC. É preciso para iniciar.'}
            </p>
            <button onClick={testar} disabled={!podeTestar} className={`${btnSecondarySm} flex-shrink-0`}>
              {testando ? 'Testando...' : 'Testar leitura'}
            </button>
          </div>

          {testeAtual && !testeAtual.sucesso && (
            <p className="text-xs text-red-600 dark:text-red-400 mt-2">{testeAtual.erro ?? 'O PLC não respondeu.'}</p>
          )}

          {testeAtual?.sucesso && (
            <div className="mt-2">
              <p className="text-xs text-texto mb-1">
                Situação agora:{' '}
                {testeAtual.textoSituacao
                  ? <span className="font-medium">{testeAtual.textoSituacao}</span>
                  : <span className="text-amber-700 dark:text-amber-300">nenhum sinal de situação ligado — confira a tabela e o DB</span>}
              </p>
              <div className="max-h-40 overflow-y-auto border-t border-borda">
                {/* Os dados (contadores, velocidades, campos extras); os sinais de situação já estão resumidos acima */}
                {testeAtual.linhas.filter(l => l.ligado === null && l.uso !== null).map(l => (
                  <div key={l.texto} className="flex items-center justify-between gap-3 py-1 border-b border-borda text-xs">
                    <span className="text-texto-2 truncate">{l.texto} <span className="text-texto-3">({l.endereco})</span></span>
                    <span className="text-texto tabular-nums">{Number.isInteger(l.valor) ? l.valor : l.valor.toFixed(2)}</span>
                  </div>
                ))}
              </div>
            </div>
          )}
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
