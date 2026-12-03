// Aba "Simulador de PLC" da Área do Desenvolvedor: PLCs de mentira dentro do backend, para
// validar o Modo Automático sem máquina. Cada PLC simulado tem um nome, que faz as vezes do IP:
// vários ao mesmo tempo = várias máquinas medindo juntas. Monta-se um DB a partir de uma tabela de PLC e
// controla-se a situação da máquina, o ritmo do contador e os outros valores; a medição
// iniciada com "Usar o simulador de PLC" lê esse DB como leria o PLC de verdade.
// No modo automático a máquina simulada alterna sozinha entre rodando e parada, sorteando a
// causa entre os sinais de parada da tabela (como o simulador de WISE).
// O estado vive em memória no backend: reiniciou, o simulador volta vazio. Atualiza a cada 2 s.
import { useEffect, useState } from 'react'
import { simuladorPlcService, type ClpSimuladoDto, type DbSimuladoDto, type SimuladorPlcDto } from '../../services/simuladorPlcService'
import { tabelasPlcService, type TabelaPlcDto } from '../../services/tabelasPlcService'
import { mensagemErro } from '../../services/api'
import Switch from '../../components/Switch'
import Carregando from '../../components/Carregando'
import { btnPrimarySm, btnSecondarySm, btnDangerSm, btnToggle } from '../../styles/buttons'
import { inputBase, label as labelClass } from '../../styles/inputs'
import { cardPadded } from '../../styles/cards'
import { table, tableHeadRow, tableHeadCell, tableBodyRow, tableBodyCell, tableBodyCellMuted } from '../../styles/tables'

const INTERVALO_MS = 2000

const numero = (texto: string) => {
  const n = Number(texto.trim().replace(',', '.'))
  return texto.trim() === '' || Number.isNaN(n) ? null : n
}

const formatar = (n: number) => Number.isInteger(n) ? n.toLocaleString('pt-BR') : n.toLocaleString('pt-BR', { maximumFractionDigits: 2 })

export default function AbaSimuladorPlc() {
  const [estado, setEstado] = useState<SimuladorPlcDto | null>(null)
  const [tabelas, setTabelas] = useState<TabelaPlcDto[]>([])
  const [erro, setErro] = useState<string | null>(null)

  // Montar um DB: em qual PLC (nome novo cria o PLC), de qual tabela e com que número
  const [nomePlc, setNomePlc] = useState('PLC 1')
  const [tabelaId, setTabelaId] = useState('')
  const [numeroDb, setNumeroDb] = useState('')

  useEffect(() => {
    let ativo = true
    async function atualizar() {
      try {
        const e = await simuladorPlcService.estado()
        if (ativo) setEstado(e)
      } catch (e) {
        if (ativo) setErro(mensagemErro(e, 'Não foi possível consultar o simulador de PLC.'))
      }
    }
    atualizar()
    const id = setInterval(atualizar, INTERVALO_MS)
    return () => { ativo = false; clearInterval(id) }
  }, [])

  useEffect(() => {
    let ativo = true
    tabelasPlcService.listar()
      .then(lista => { if (ativo) setTabelas(lista) })
      .catch(e => { if (ativo) setErro(mensagemErro(e, 'Não foi possível carregar as tabelas de PLC.')) })
    return () => { ativo = false }
  }, [])

  // Toda ação devolve o estado novo: a tela não espera a próxima atualização
  async function executar(acao: () => Promise<SimuladorPlcDto>) {
    setErro(null)
    try {
      setEstado(await acao())
    } catch (e) {
      setErro(mensagemErro(e, 'O simulador recusou a alteração.'))
    }
  }

  function escolherTabela(id: string) {
    setTabelaId(id)
    const t = tabelas.find(x => x.id === id)
    setNumeroDb(t ? String(t.numeroDb) : '')
  }

  if (!estado) {
    return erro
      ? <p className="text-xs text-red-600 dark:text-red-400">{erro}</p>
      : <div className="flex justify-center py-12"><Carregando /></div>
  }

  const dbValido = Number.isInteger(numero(numeroDb)) && (numero(numeroDb) ?? 0) >= 1
  const plcDoNome = estado.plcs.find(p => p.nome.toLowerCase() === nomePlc.trim().toLowerCase())
  const jaExiste = !!plcDoNome?.dbs.some(d => d.numeroDb === numero(numeroDb))

  async function montar() {
    const nome = nomePlc.trim()
    await executar(() => simuladorPlcService.montar(nome, tabelaId, numero(numeroDb)))
    // Já deixa o próximo nome livre: montar várias máquinas é clicar de novo
    if (!plcDoNome) {
      const usados = new Set([...estado!.plcs.map(p => p.nome.toLowerCase()), nome.toLowerCase()])
      let n = 1
      while (usados.has(`plc ${n}`)) n++
      setNomePlc(`PLC ${n}`)
    }
  }

  return (
    <div className="flex flex-col gap-4">
      <div className={cardPadded}>
        <div className="flex items-start justify-between gap-4">
          <div>
            <p className="text-sm font-medium text-texto">Simulador de PLC</p>
            <p className="text-xs text-texto-3 mt-0.5">
              PLCs de mentira, em memória, para testar o Modo Automático sem máquina. Monte um DB num PLC a partir de uma tabela e,
              em Medição → Configurar medição → Automático, ligue "Usar o simulador de PLC" e escolha o PLC.
              Para várias máquinas ao mesmo tempo, crie um PLC para cada. Reiniciar o backend esvazia o simulador.
            </p>
          </div>
        </div>

        {erro && (
          <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400 mt-3">
            {erro}
          </div>
        )}

        <div className="grid grid-cols-[10rem_minmax(0,1fr)_8rem_auto] gap-3 items-end mt-4 max-w-3xl">
          <div>
            <label className={labelClass}>PLC</label>
            <input value={nomePlc} onChange={e => setNomePlc(e.target.value)} maxLength={40} list="plcs-simulados" className={inputBase} />
            <datalist id="plcs-simulados">
              {estado.plcs.map(p => <option key={p.nome} value={p.nome} />)}
            </datalist>
          </div>
          <div>
            <label className={labelClass}>Tabela de PLC</label>
            <select value={tabelaId} onChange={e => escolherTabela(e.target.value)} className={inputBase}>
              <option value="">Selecionar tabela</option>
              {tabelas.map(t => <option key={t.id} value={t.id}>{t.nome}</option>)}
            </select>
          </div>
          <div>
            <label className={labelClass}>Número do DB</label>
            <input value={numeroDb} onChange={e => setNumeroDb(e.target.value)} inputMode="numeric" className={inputBase} />
          </div>
          <button
            onClick={montar}
            disabled={!nomePlc.trim() || !tabelaId || !dbValido}
            className={btnPrimarySm}
          >
            {jaExiste ? 'Montar de novo (zera)' : plcDoNome ? 'Montar DB neste PLC' : 'Criar PLC com este DB'}
          </button>
        </div>
      </div>

      {estado.plcs.length === 0 && (
        <p className="text-xs text-texto-3">Nenhum PLC simulado.</p>
      )}

      {estado.plcs.map(plc => (
        <ClpSimulado key={plc.nome} plc={plc} executar={executar} />
      ))}
    </div>
  )
}

type Executar = (acao: () => Promise<SimuladorPlcDto>) => Promise<void>

const CHAVE_MINIMIZADOS = 'smartline.dev.simuladorPlc.minimizados'

// Quais PLCs estão minimizados fica guardado neste navegador (a tela se atualiza a cada 2 s e
// não pode reabrir sozinha).
function lerMinimizados(): string[] {
  try {
    const lista = JSON.parse(localStorage.getItem(CHAVE_MINIMIZADOS) ?? '[]')
    return Array.isArray(lista) ? lista.filter(x => typeof x === 'string') : []
  } catch {
    return []
  }
}

function guardarMinimizado(nome: string, minimizado: boolean) {
  try {
    const outros = lerMinimizados().filter(n => n !== nome)
    localStorage.setItem(CHAVE_MINIMIZADOS, JSON.stringify(minimizado ? [...outros, nome] : outros))
  } catch {
    // sem armazenamento: só não lembra na próxima vez
  }
}

/**
 * Um PLC simulado: o liga/desliga dele e os DBs. Minimizado, fica só a faixa do nome, com a
 * situação de cada DB resumida.
 */
function ClpSimulado({ plc, executar }: { plc: ClpSimuladoDto; executar: Executar }) {
  const [minimizado, setMinimizado] = useState(() => lerMinimizados().includes(plc.nome))

  function alternar() {
    setMinimizado(m => {
      guardarMinimizado(plc.nome, !m)
      return !m
    })
  }

  return (
    <div className="border border-borda-forte">
      <div className={`px-4 py-2.5 bg-superficie-2 flex items-center justify-between gap-3 ${minimizado ? '' : 'border-b border-borda'}`}>
        <button
          type="button"
          onClick={alternar}
          aria-expanded={!minimizado}
          title={minimizado ? 'Abrir' : 'Minimizar'}
          className="flex items-center gap-2 text-left min-w-0"
        >
          <svg
            width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"
            className={`flex-shrink-0 text-texto-2 transition-transform ${minimizado ? '' : 'rotate-90'}`}
          >
            <polyline points="9 18 15 12 9 6" />
          </svg>
          <span className="text-sm font-medium text-texto">{plc.nome}</span>
          {minimizado && (
            <span className="text-xs text-texto-3 truncate">
              {plc.dbs.map(db => `DB ${db.numeroDb}: ${db.situacao ?? 'nenhum sinal'}${db.automatico ? ' (automático)' : ''}`).join(' · ')}
            </span>
          )}
        </button>
        <label className="flex items-center gap-2 text-xs text-texto flex-shrink-0">
          <Switch checked={plc.ligado} onChange={v => executar(() => simuladorPlcService.ligar(plc.nome, v))} />
          {plc.ligado ? 'Ligado' : <span className="text-red-600 dark:text-red-400">Desligado: as leituras falham</span>}
        </label>
      </div>
      {!minimizado && (
        <div className="flex flex-col">
          {plc.dbs.map(db => (
            <DbSimulado key={db.numeroDb} plc={plc.nome} db={db} executar={executar} />
          ))}
        </div>
      )}
    </div>
  )
}

interface DbProps {
  // Nome do PLC a que o DB pertence
  plc: string
  db: DbSimuladoDto
  executar: Executar
}

function DbSimulado({ plc, db, executar }: DbProps) {
  // O que está sendo digitado e ainda não foi aplicado: ritmo e o valor de cada dado (pelo texto da linha)
  const [ritmo, setRitmo] = useState<string | null>(null)
  const [rascunhos, setRascunhos] = useState<Record<string, string>>({})
  // Tempos do modo automático, em minutos (os do DB quando já está ligado)
  const [rodandoMedio, setRodandoMedio] = useState(String(db.automatico?.rodandoMedioMin ?? 10))
  const [paradaMinima, setParadaMinima] = useState(String(db.automatico?.paradaMinimaMin ?? 1))
  const [paradaMaxima, setParadaMaxima] = useState(String(db.automatico?.paradaMaximaMin ?? 5))

  const tempos = { rodandoMedioMin: numero(rodandoMedio), paradaMinimaMin: numero(paradaMinima), paradaMaximaMin: numero(paradaMaxima) }
  const temposValidos = (tempos.rodandoMedioMin ?? 0) > 0 && (tempos.paradaMinimaMin ?? 0) > 0
    && (tempos.paradaMaximaMin ?? 0) >= (tempos.paradaMinimaMin ?? 0)

  function ligarAutomatico(ligado: boolean) {
    if (!ligado) return executar(() => simuladorPlcService.automatico(plc, db.numeroDb, null))
    if (!temposValidos) return
    return executar(() => simuladorPlcService.automatico(plc, db.numeroDb, {
      rodandoMedioMin: tempos.rodandoMedioMin!, paradaMinimaMin: tempos.paradaMinimaMin!, paradaMaximaMin: tempos.paradaMaximaMin!,
    }))
  }

  const sinais = db.linhas.filter(l => l.sinal)
  const dados = db.linhas.filter(l => !l.sinal)
  const temContador = db.linhas.some(l => l.uso === 'Producao')
  const rodando = sinais.find(l => l.texto === db.situacao)?.uso === 'Rodando'

  async function aplicarRitmo() {
    const n = ritmo === null ? null : numero(ritmo)
    if (n === null || n < 0) return
    await executar(() => simuladorPlcService.ritmo(plc, db.numeroDb, n))
    setRitmo(null)
  }

  async function aplicarValor(texto: string) {
    const n = numero(rascunhos[texto] ?? '')
    if (n === null) return
    await executar(() => simuladorPlcService.valor(plc, db.numeroDb, texto, n))
    setRascunhos(r => {
      const resto = { ...r }
      delete resto[texto]
      return resto
    })
  }

  return (
    <div className="p-4 bg-superficie border-b border-borda last:border-b-0">
      <div className="flex items-center justify-between gap-3 mb-3">
        <p className="text-sm font-medium text-texto">
          DB {db.numeroDb} <span className="text-texto-3 font-normal">· {db.nomeTabela}</span>
        </p>
        <button onClick={() => executar(() => simuladorPlcService.remover(plc, db.numeroDb))} className={btnDangerSm}>Remover DB</button>
      </div>

      {/* Situação: um botão por sinal da tabela */}
      <label className={labelClass}>Situação da máquina</label>
      <div className="flex flex-wrap gap-2">
        {sinais.map(l => (
          <button
            key={l.texto}
            onClick={() => executar(() => simuladorPlcService.situacao(plc, db.numeroDb, l.texto))}
            title={l.uso === null ? 'Sinal ainda sem "usar como": a medição não reconhece e mantém a situação anterior' : undefined}
            className={`${btnToggle(db.situacao === l.texto)} !w-auto px-3`}
          >
            {l.texto}{l.uso === null ? ' *' : ''}
          </button>
        ))}
        <button
          onClick={() => executar(() => simuladorPlcService.situacao(plc, db.numeroDb, null))}
          className={`${btnToggle(db.situacao === null)} !w-auto px-3`}
        >
          Nenhum sinal
        </button>
      </div>
      {sinais.some(l => l.uso === null) && (
        <p className="text-[10px] text-texto-3 mt-1">* sinal ainda sem "usar como" na tabela.</p>
      )}

      {/* Automático: a máquina alterna sozinha entre rodando e parada */}
      <div className="flex flex-wrap items-end gap-3 mt-4">
        <label className="flex items-center gap-2 text-xs text-texto h-8">
          <Switch checked={db.automatico !== null} disabled={db.automatico === null && !temposValidos} onChange={ligarAutomatico} />
          Automático
        </label>
        <div className="w-32">
          <label className={labelClass}>Rodando, em média (min)</label>
          <input value={rodandoMedio} onChange={e => setRodandoMedio(e.target.value)} inputMode="decimal" className={inputBase} />
        </div>
        <div className="w-28">
          <label className={labelClass}>Parada mínima (min)</label>
          <input value={paradaMinima} onChange={e => setParadaMinima(e.target.value)} inputMode="decimal" className={inputBase} />
        </div>
        <div className="w-28">
          <label className={labelClass}>Parada máxima (min)</label>
          <input value={paradaMaxima} onChange={e => setParadaMaxima(e.target.value)} inputMode="decimal" className={inputBase} />
        </div>
        {db.automatico !== null && (
          <button onClick={() => ligarAutomatico(true)} disabled={!temposValidos} className={btnSecondarySm}>Aplicar tempos</button>
        )}
        <p className="text-[10px] text-texto-3 pb-2">
          {db.automatico === null
            ? 'Desligado: a situação só muda pelos botões acima.'
            : db.proximaTrocaUtc
              ? `Próxima troca às ${new Date(db.proximaTrocaUtc).toLocaleTimeString('pt-BR')}. As paradas são sorteadas entre os sinais de parada da tabela.`
              : ''}
        </p>
      </div>

      {/* Ritmo do contador */}
      {temContador && (
        <div className="flex items-end gap-2 mt-4">
          <div className="w-40">
            <label className={labelClass}>Ritmo (unidades do PLC/h)</label>
            <input
              value={ritmo ?? String(db.ritmoPorHora)}
              onChange={e => setRitmo(e.target.value)}
              onKeyDown={e => { if (e.key === 'Enter') aplicarRitmo() }}
              inputMode="decimal"
              className={inputBase}
            />
          </div>
          <button onClick={aplicarRitmo} disabled={ritmo === null} className={btnSecondarySm}>Aplicar</button>
          <p className="text-[10px] text-texto-3 pb-2">
            {db.ritmoPorHora <= 0
              ? 'Com ritmo 0 o contador não sobe.'
              : rodando ? 'O contador está subindo.' : 'O contador só sobe com a situação em Rodando.'}
          </p>
        </div>
      )}

      {/* Os outros dados: valor atual e um campo para trocar */}
      {dados.length > 0 && (
        <table className={`${table} mt-4`}>
          <thead>
            <tr className={tableHeadRow}>
              <th className={tableHeadCell}>Dado</th>
              <th className={tableHeadCell}>Endereço</th>
              <th className={tableHeadCell}>Tipo</th>
              <th className={tableHeadCell}>Valor agora</th>
              <th className={tableHeadCell}>Novo valor</th>
            </tr>
          </thead>
          <tbody>
            {dados.map(l => (
              <tr key={l.texto} className={tableBodyRow}>
                <td className={tableBodyCell}>{l.texto}</td>
                <td className={tableBodyCellMuted}>{l.endereco}</td>
                <td className={tableBodyCellMuted}>{l.tipo}</td>
                <td className={`${tableBodyCell} tabular-nums`}>{formatar(l.valorAtual)}</td>
                <td className="py-1 pr-2">
                  <div className="flex items-center gap-2">
                    <input
                      value={rascunhos[l.texto] ?? ''}
                      onChange={e => setRascunhos(r => ({ ...r, [l.texto]: e.target.value }))}
                      onKeyDown={e => { if (e.key === 'Enter') aplicarValor(l.texto) }}
                      inputMode="decimal"
                      className={`${inputBase} !w-32`}
                    />
                    <button onClick={() => aplicarValor(l.texto)} disabled={numero(rascunhos[l.texto] ?? '') === null} className={btnSecondarySm}>
                      Aplicar
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  )
}
