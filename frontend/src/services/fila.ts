// Fila de gravações da medição que não chegaram ao servidor (estação sem rede, servidor
// reiniciando). Cada gravação tenta ir direto; se falhar POR REDE, entra aqui, a tela segue
// como se tivesse gravado, e o reenvio acontece quando o servidor volta (ver conexaoServidor).
//
// O que NÃO entra: recusa de verdade do servidor (400, 403 de outro computador, 404…) — essa
// volta como erro para a tela, como sempre.
//
// Toda gravação já carrega o próprio horário no corpo, então chegar mais tarde não muda a
// medição. A ordem de envio é a de origem, e para na primeira falha. Medição iniciada e parada
// aberta sem servidor ganham um id local ("local-…"); quando o reenvio as cria de verdade, os
// itens seguintes que as citam (no caminho ou no corpo) são reescritos com o id do servidor.
// A foto da parada vai como item próprio: o arquivo fica no IndexedDB (fotosLocais.ts) e a
// fila guarda só a chave.
import { useSyncExternalStore } from 'react'
import { api, ehFalhaDeRede, fetchAutenticado } from './api'
import { marcarSemConexao, quandoReconectar } from './conexaoServidor'
import { fotosLocais } from './fotosLocais'

const CHAVE = 'smartline.fila'
const CHAVE_IDS = 'smartline.fila.ids'

export interface ItemFila {
  id: string
  criadoEm: string
  /** Descrição curta para a tela ("leitura 14:00", "parada aberta") */
  descricao: string
  metodo: 'post' | 'patch'
  caminho: string
  corpo?: unknown
  /** Id local que esta gravação cria (medição iniciada ou parada aberta sem servidor) */
  criaIdLocal?: string
  /** Foto de parada: o arquivo está no IndexedDB sob esta chave, e vai como multipart */
  fotoChave?: string
  /** Última recusa do servidor, quando houve (fica na fila até alguém resolver) */
  erro?: string
}

function ler(): ItemFila[] {
  try { return JSON.parse(localStorage.getItem(CHAVE) ?? '[]') as ItemFila[] } catch { return [] }
}

function gravar(itens: ItemFila[]) {
  try { localStorage.setItem(CHAVE, JSON.stringify(itens)) } catch { /* sem armazenamento: a fila vive só na memória */ }
  memoria = itens
  ouvintes.forEach(o => o())
}

function lerIds(): Record<string, string> {
  try { return JSON.parse(localStorage.getItem(CHAVE_IDS) ?? '{}') as Record<string, string> } catch { return {} }
}

function gravarIds(ids: Record<string, string>) {
  try { localStorage.setItem(CHAVE_IDS, JSON.stringify(ids)) } catch { /* idem */ }
}

let memoria: ItemFila[] = ler()
const ouvintes = new Set<() => void>()

/**
 * Id novo. crypto.randomUUID só existe em página segura (https ou localhost): numa estação a
 * tela vem de http://<ip do servidor>, e ali ele não está lá — daí o getRandomValues, que existe
 * em qualquer página.
 */
export function novoId(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID()
  const bytes = crypto.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6] & 0x0f) | 0x40
  bytes[8] = (bytes[8] & 0x3f) | 0x80
  const hex = Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}

export function idLocal(): string {
  return `local-${novoId()}`
}

export function ehIdLocal(id: string): boolean {
  return id.startsWith('local-')
}

/** Id do servidor para um id local já reenviado; o próprio id quando não há tradução. */
export function traduzirId(id: string): string {
  return ehIdLocal(id) ? (lerIds()[id] ?? id) : id
}

/**
 * Tenta gravar no servidor; se falhar por rede, guarda na fila e devolve `otimista()` para a
 * tela seguir. Qualquer outra falha vai para quem chamou.
 */
export async function gravarOuGuardar<T>(item: Omit<ItemFila, 'id' | 'criadoEm'>, otimista: () => T): Promise<T> {
  // Uma gravação que cita um id local só pode ir depois da que o cria: se há algo na fila,
  // entra atrás, sem tentar passar na frente.
  if (memoria.length > 0) {
    enfileirar(item)
    return otimista()
  }
  try {
    const caminho = substituirIds(item.caminho)
    const corpo = substituirIdsNoCorpo(item.corpo)
    return await (item.metodo === 'post' ? api.post<T>(caminho, corpo) : api.patch<T>(caminho, corpo))
  } catch (e) {
    if (!ehFalhaDeRede(e)) throw e
    marcarSemConexao()
    enfileirar(item)
    return otimista()
  }
}

function enfileirar(item: Omit<ItemFila, 'id' | 'criadoEm'>) {
  gravar([...memoria, { ...item, id: novoId(), criadoEm: new Date().toISOString() }])
}

/** Troca ids locais já reenviados pelos do servidor, em qualquer lugar do caminho. */
function substituirIds(caminho: string): string {
  const ids = lerIds()
  return caminho.replace(/local-[0-9a-f-]+/g, achado => ids[achado] ?? achado)
}

/** O mesmo no corpo (ex.: sessaoId de uma leitura de medição iniciada sem servidor). */
function substituirIdsNoCorpo(corpo: unknown): unknown {
  if (corpo === undefined || corpo === null) return corpo
  return JSON.parse(substituirIds(JSON.stringify(corpo))) as unknown
}

/**
 * Guarda a foto de uma parada para enviar quando o servidor voltar (ou quando a parada, aberta
 * sem servidor, existir lá). Falha só se não houver onde guardar o arquivo.
 */
export async function guardarFoto(paradaId: string, arquivo: Blob, descricao: string): Promise<void> {
  const chave = novoId()
  await fotosLocais.guardar(chave, arquivo)
  enfileirar({ descricao, metodo: 'post', caminho: `/paradas/${paradaId}/foto`, fotoChave: chave })
}

/** Envia uma foto da fila; devolve false se o servidor recusou (a mensagem vai para a fila). */
async function enviarFoto(item: ItemFila, caminho: string): Promise<boolean> {
  const arquivo = await fotosLocais.pegar(item.fotoChave!)
  if (!arquivo) return true // o arquivo se perdeu (armazenamento limpo): não há o que enviar
  const dados = new FormData()
  dados.append('foto', arquivo, 'foto.jpg')
  const res = await fetchAutenticado(`/api${caminho}`, { method: 'POST', body: dados })
  if ([502, 503, 504].includes(res.status)) throw new TypeError(`Erro ${res.status}`)
  if (!res.ok) { marcarErro(item, `Erro ${res.status} ao enviar a foto`); return false }
  await fotosLocais.apagar(item.fotoChave!).catch(() => { /* fica um arquivo órfão, sem efeito */ })
  return true
}

let reenviando = false

/** Manda o que está na fila, na ordem; para na primeira falha de rede. */
export async function reenviarFila(): Promise<void> {
  if (reenviando) return
  reenviando = true
  try {
    while (memoria.length > 0) {
      const item = memoria[0]
      const caminho = substituirIds(item.caminho)
      const corpo = substituirIdsNoCorpo(item.corpo)
      if (/local-/.test(caminho) || /local-[0-9a-f-]+/.test(JSON.stringify(corpo ?? null))) {
        // Cita uma medição ou parada que ainda não existe no servidor e cujo pedido de criação
        // não está na frente (foi descartado, por exemplo): não tem como enviar.
        marcarErro(item, 'Depende de uma gravação que não chegou ao servidor.')
        return
      }
      try {
        if (item.fotoChave) {
          if (!await enviarFoto(item, caminho)) return
          gravar(memoria.slice(1))
          continue
        }
        const resposta = await (item.metodo === 'post'
          ? api.post<{ id?: string }>(caminho, corpo)
          : api.patch<{ id?: string }>(caminho, corpo))
        if (item.criaIdLocal && resposta?.id) gravarIds({ ...lerIds(), [item.criaIdLocal]: resposta.id })
        gravar(memoria.slice(1))
      } catch (e) {
        if (ehFalhaDeRede(e)) { marcarSemConexao(); return }
        // Recusa de verdade: fica na fila com o motivo, e não trava os seguintes para sempre —
        // mas também não os envia fora de ordem. Quem resolve é uma pessoa (ver a tela).
        marcarErro(item, e instanceof Error ? e.message : 'Recusado pelo servidor')
        return
      }
    }
  } finally {
    reenviando = false
  }
}

function marcarErro(item: ItemFila, erro: string) {
  gravar(memoria.map(i => i.id === item.id ? { ...i, erro } : i))
}

/** Descarta um item recusado (decisão de quem está na tela). */
export function descartarDaFila(id: string) {
  const item = memoria.find(i => i.id === id)
  if (item?.fotoChave) void fotosLocais.apagar(item.fotoChave).catch(() => { /* idem */ })
  gravar(memoria.filter(i => i.id !== id))
}

/** Há algo na fila esperando o servidor? */
export function filaVazia(): boolean {
  return memoria.length === 0
}

/** Tenta de novo um item marcado com erro (limpa a marca e reenvia a fila). */
export function tentarDeNovo() {
  gravar(memoria.map(i => ({ ...i, erro: undefined })))
  void reenviarFila()
}

export function useFila(): ItemFila[] {
  return useSyncExternalStore(
    ouvinte => { ouvintes.add(ouvinte); return () => { ouvintes.delete(ouvinte) } },
    () => memoria,
  )
}

// Quando o servidor volta, a fila vai sozinha.
quandoReconectar(() => { void reenviarFila() })
