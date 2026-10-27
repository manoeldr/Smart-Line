// Fotos de parada tiradas sem servidor. O localStorage não comporta um arquivo de câmera
// (alguns MB); o IndexedDB sim. A fila (fila.ts) guarda só a chave da foto aqui, e o reenvio
// pega o arquivo de volta. Tudo em try/catch: sem IndexedDB (navegador privado, por exemplo),
// a foto simplesmente não pode esperar o servidor.
const BANCO = 'smartline'
const LOJA = 'fotos'

function abrir(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const pedido = indexedDB.open(BANCO, 1)
    pedido.onupgradeneeded = () => { pedido.result.createObjectStore(LOJA) }
    pedido.onsuccess = () => resolve(pedido.result)
    pedido.onerror = () => reject(pedido.error)
  })
}

function executar<T>(modo: IDBTransactionMode, acao: (loja: IDBObjectStore) => IDBRequest<T>): Promise<T> {
  return abrir().then(banco => new Promise<T>((resolve, reject) => {
    const transacao = banco.transaction(LOJA, modo)
    const pedido = acao(transacao.objectStore(LOJA))
    pedido.onsuccess = () => resolve(pedido.result)
    pedido.onerror = () => reject(pedido.error)
    transacao.oncomplete = () => banco.close()
  }))
}

export const fotosLocais = {
  guardar: (chave: string, arquivo: Blob): Promise<void> =>
    executar('readwrite', loja => loja.put(arquivo, chave)).then(() => undefined),
  pegar: (chave: string): Promise<Blob | undefined> =>
    executar<Blob | undefined>('readonly', loja => loja.get(chave)),
  apagar: (chave: string): Promise<void> =>
    executar('readwrite', loja => loja.delete(chave)).then(() => undefined),
}
