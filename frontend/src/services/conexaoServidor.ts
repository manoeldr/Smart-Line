// Pulso com o servidor: a cada 10 s pergunta se ele responde (o status da licença, que é
// anônimo e leve). Alimenta o indicador da barra do topo nas estações e, quando a conexão
// volta, avisa quem quiser — é assim que a fila de gravações guardadas é reenviada.
//
// Numa estação a tela inteira vem do servidor, então "sem servidor" não derruba a tela já
// aberta — só as chamadas passam a falhar. É esse intervalo que a fila cobre.
import { useSyncExternalStore } from 'react'

export interface EstadoConexao {
  /** nulo = ainda não perguntou */
  conectado: boolean | null
  /** Desde quando está sem conexão (ms), para dizer "há 2 min" */
  semConexaoDesde: number | null
  ultimaVerificacao: number | null
}

const INTERVALO_MS = 10_000
const TEMPO_LIMITE_MS = 5_000

let estado: EstadoConexao = { conectado: null, semConexaoDesde: null, ultimaVerificacao: null }
const ouvintes = new Set<() => void>()
const aoReconectar = new Set<() => void>()
let temporizador: number | null = null
let verificando = false

function publicar(novo: EstadoConexao) {
  estado = novo
  ouvintes.forEach(o => o())
}

/** Pergunta ao servidor agora. Devolve se respondeu. */
export async function verificarConexao(): Promise<boolean> {
  if (verificando) return estado.conectado ?? false
  verificando = true
  const controle = new AbortController()
  const limite = setTimeout(() => controle.abort(), TEMPO_LIMITE_MS)
  try {
    const resposta = await fetch('/api/licenca/status', { cache: 'no-store', signal: controle.signal })
    // Qualquer resposta HTTP é "o servidor está lá" — inclusive 403 sem licença.
    registrar(resposta.status > 0)
    return true
  } catch {
    registrar(false)
    return false
  } finally {
    clearTimeout(limite)
    verificando = false
  }
}

function registrar(conectado: boolean) {
  const agora = Date.now()
  // "Voltou" inclui a primeira resposta boa depois de abrir a tela: se ficou algo na fila de
  // uma sessão anterior (estação fechada sem servidor), é agora que ele vai.
  const voltou = conectado && estado.conectado !== true
  publicar({
    conectado,
    semConexaoDesde: conectado ? null : (estado.semConexaoDesde ?? agora),
    ultimaVerificacao: agora,
  })
  if (voltou) aoReconectar.forEach(f => f())
}

/** O estado agora, fora de componente (api.ts falha rápido quando já se sabe que o servidor caiu). */
export function estadoConexao(): EstadoConexao {
  return estado
}

/** Marca "sem conexão" na hora, quando uma chamada falhou por rede — sem esperar o próximo pulso. */
export function marcarSemConexao() {
  if (estado.conectado !== false) registrar(false)
}

/** Liga o pulso (uma vez, no Layout). Devolve a função para desligar. */
export function iniciarPulso(): () => void {
  if (temporizador === null) {
    verificarConexao()
    temporizador = window.setInterval(verificarConexao, INTERVALO_MS)
  }
  return () => {
    if (temporizador !== null) { clearInterval(temporizador); temporizador = null }
  }
}

/** Chama f quando a conexão voltar (depois de ter caído). Devolve a função para parar de ouvir. */
export function quandoReconectar(f: () => void): () => void {
  aoReconectar.add(f)
  return () => { aoReconectar.delete(f) }
}

export function useConexaoServidor(): EstadoConexao {
  return useSyncExternalStore(
    ouvinte => { ouvintes.add(ouvinte); return () => { ouvintes.delete(ouvinte) } },
    () => estado,
  )
}
