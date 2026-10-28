import { computadorLocal } from '../utils/desktop'
import { estadoConexao, marcarSemConexao } from './conexaoServidor'

const BASE_URL = '/api'

// Uma chamada não espera mais que isso: numa estação com o servidor fora do alcance, o fetch
// podia ficar meio minuto pendurado e a tela parecia travada.
const TEMPO_LIMITE_MS = 15_000

// Leituras que a medição Manual precisa para começar e apontar sem servidor: a última resposta
// boa fica guardada neste computador e é devolvida quando a chamada falha por rede. Só estas —
// o resto (Overview, Dashboard…) é "agora" e não pode vir velho sem avisar.
const LEITURAS_GUARDADAS = [
  /^\/clientes$/,
  /^\/clientes\/[^/?]+$/,
  /^\/clientes\/[^/?]+\/linhas$/,
  /^\/maquinas\/[^/?]+\/motivos-parada$/,
  /^\/configuracao\/maquinas\/[^/?]+\/campos$/,
]
const CHAVE_GUARDADA = 'smartline.leitura.'

function guardaLeitura(path: string, options?: RequestInit): boolean {
  return (!options?.method || options.method === 'GET') && LEITURAS_GUARDADAS.some(r => r.test(path))
}

function leituraGuardada<T>(path: string): T | undefined {
  try {
    const guardado = localStorage.getItem(CHAVE_GUARDADA + path)
    return guardado ? JSON.parse(guardado) as T : undefined
  } catch { return undefined }
}

// Toda chamada diz de qual computador saiu (só o aplicativo instalado sabe). O servidor usa
// isso para deixar a medição ser apontada apenas no computador em que foi iniciada.
const CABECALHO_COMPUTADOR = 'X-SmartLine-Computador'

function cabecalhoComputador(): Record<string, string> {
  const computador = computadorLocal()
  return computador ? { [CABECALHO_COMPUTADOR]: computador } : {}
}

async function request<T>(path: string, options?: RequestInit): Promise<T> {
  const token = localStorage.getItem('token')
  const guardar = guardaLeitura(path, options)

  // Já se sabe que o servidor caiu (pulso): falha na hora em vez de esperar o tempo limite em
  // cada chamada. O pulso continua tentando a cada 10 s e é ele que destrava.
  if (estadoConexao().conectado === false) {
    const guardado = guardar ? leituraGuardada<T>(path) : undefined
    if (guardado !== undefined) return guardado
    throw new TypeError('Sem conexão com o servidor')
  }

  const controle = new AbortController()
  const limite = setTimeout(() => controle.abort(), TEMPO_LIMITE_MS)
  let res: Response
  try {
    // no-store: os dados mudam a cada gravação e o navegador não pode reaproveitar uma resposta
    // antiga (ex.: a página HTML que o backend devolvia antes de um endereço novo existir).
    res = await fetch(`${BASE_URL}${path}`, {
      cache: 'no-store',
      signal: controle.signal,
      ...options,
      headers: {
        'Content-Type': 'application/json',
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
        ...cabecalhoComputador(),
        ...options?.headers,
      },
    })
  } catch (e) {
    if (ehFalhaDeRede(e)) {
      marcarSemConexao()
      const guardado = guardar ? leituraGuardada<T>(path) : undefined
      if (guardado !== undefined) return guardado
    }
    throw e
  } finally {
    clearTimeout(limite)
  }

  // Login expirado (o token vale 8 h) ou inválido: volta para o login, guardando onde estava
  // para retornar depois de entrar. O próprio login responde 401 com senha errada: esse segue.
  if (res.status === 401 && path !== '/auth/login') {
    sairPorSessaoExpirada()
    // Nunca resolve: a página vai ser trocada; assim nenhuma tela mostra erro no meio do caminho.
    return new Promise<T>(() => {})
  }

  if (!res.ok) {
    const erro = await res.text()
    throw new Error(erro || `Erro ${res.status}`)
  }

  if (res.status === 204) return undefined as T
  const dados = await res.json() as T
  if (guardar) {
    try { localStorage.setItem(CHAVE_GUARDADA + path, JSON.stringify(dados)) } catch { /* sem espaço: só não guarda */ }
  }
  return dados
}

// Chave com o endereço a voltar depois do login (usada pela tela de login).
export const CHAVE_VOLTAR_APOS_LOGIN = 'smartline.voltarAposLogin'

let saindo = false
function sairPorSessaoExpirada() {
  if (saindo || window.location.pathname === '/login') return
  saindo = true
  try {
    sessionStorage.setItem(CHAVE_VOLTAR_APOS_LOGIN, window.location.pathname + window.location.search)
  } catch { /* sem armazenamento: volta para o Overview */ }
  localStorage.removeItem('token')
  try { sessionStorage.removeItem('clienteId') } catch { /* sem armazenamento */ }
  window.location.replace('/login?expirou=1')
}

/// Para as chamadas que mandam ou recebem arquivos (foto, exportar, importar): o mesmo
/// cabeçalho de login e o mesmo tratamento de login vencido do request acima.
export async function fetchAutenticado(url: string, options?: RequestInit): Promise<Response> {
  const token = localStorage.getItem('token')
  const res = await fetch(url, {
    cache: 'no-store',
    ...options,
    headers: {
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...cabecalhoComputador(),
      ...options?.headers,
    },
  })
  if (res.status === 401) {
    sairPorSessaoExpirada()
    return new Promise<Response>(() => {})
  }
  return res
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body: unknown) => request<T>(path, { method: 'POST', body: JSON.stringify(body) }),
  put: <T>(path: string, body: unknown) => request<T>(path, { method: 'PUT', body: JSON.stringify(body) }),
  delete: <T>(path: string) => request<T>(path, { method: 'DELETE' }),
  patch: <T>(path: string, body?: unknown) => request<T>(path, { method: 'PATCH', body: body ? JSON.stringify(body) : undefined }),
}

// A chamada falhou por REDE (servidor fora, cabo solto, proxy caído), e não por recusa do
// servidor? O fetch rejeita com TypeError quando nem chega lá; 502/503/504 são o caminho fora
// do ar; AbortError é o tempo limite. É isso que a fila de gravações guarda para depois.
export function ehFalhaDeRede(e: unknown): boolean {
  if (e instanceof TypeError) return true
  if (e instanceof DOMException && e.name === 'AbortError') return true
  if (e instanceof Error && /^Erro 50[234]$/.test(e.message)) return true
  return false
}

// Texto para mostrar ao usuário a partir de um erro da API. O backend devolve
// recusas como { "mensagem": "..." }; o request acima joga esse corpo cru no Error.
export function mensagemErro(e: unknown, padrao: string): string {
  if (!(e instanceof Error) || !e.message) return padrao
  if (e.message === 'Erro 403') return 'Seu usuário não tem permissão para esta ação.'
  try {
    const corpo = JSON.parse(e.message)
    if (typeof corpo?.mensagem === 'string') return corpo.mensagem
  } catch {
    // não era JSON: segue com a mensagem como veio
  }
  return e.message.startsWith('<') || e.message.startsWith('{') ? padrao : e.message
}
