// Fila de gravações da medição que não chegaram ao servidor (estação sem rede, servidor
// reiniciando). Cada gravação tenta ir direto; se falhar POR REDE, entra aqui, a tela segue
// como se tivesse gravado, e o reenvio acontece quando o servidor volta (ver conexaoServidor).
//
// O que NÃO entra: recusa de verdade do servidor (400, 403 de outro computador, 404…) — essa
// volta como erro para a tela, como sempre. Nem a foto da parada (arquivo grande demais para
// o localStorage): sem servidor, a tela pede para tirar de novo quando a conexão voltar.
//
// Toda gravação já carrega o próprio horário no corpo, então chegar mais tarde não muda a
// medição. A ordem de envio é a de origem, e para na primeira falha. Parada aberta sem
// servidor ganha um id local ("local-…"); quando o reenvio cria a parada de verdade, os
// itens seguintes que a citam (fechar) são reescritos com o id do servidor.
import { useSyncExternalStore } from 'react'
import { api, ehFalhaDeRede } from './api'
import { marcarSemConexao, quandoReconectar } from './conexaoServidor'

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
  /** Id local que esta gravação cria (parada aberta sem servidor) */
  criaIdLocal?: string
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

export function idLocal(): string {
  return `local-${crypto.randomUUID()}`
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
    return await (item.metodo === 'post' ? api.post<T>(caminho, item.corpo) : api.patch<T>(caminho, item.corpo))
  } catch (e) {
    if (!ehFalhaDeRede(e)) throw e
    marcarSemConexao()
    enfileirar(item)
    return otimista()
  }
}

function enfileirar(item: Omit<ItemFila, 'id' | 'criadoEm'>) {
  gravar([...memoria, { ...item, id: crypto.randomUUID(), criadoEm: new Date().toISOString() }])
}

/** Troca ids locais já reenviados pelos do servidor, em qualquer lugar do caminho. */
function substituirIds(caminho: string): string {
  const ids = lerIds()
  return caminho.replace(/local-[0-9a-f-]+/g, achado => ids[achado] ?? achado)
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
      if (/local-/.test(caminho)) {
        // Cita uma parada que ainda não existe no servidor e cujo pedido de criação não está
        // na frente: não tem como enviar. Fica marcado para alguém olhar.
        marcarErro(item, 'Depende de uma parada que não chegou ao servidor.')
        return
      }
      try {
        const resposta = await (item.metodo === 'post'
          ? api.post<{ id?: string }>(caminho, item.corpo)
          : api.patch<{ id?: string }>(caminho, item.corpo))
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
  gravar(memoria.filter(i => i.id !== id))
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
