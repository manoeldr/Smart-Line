// Blocos que o usuário liga/desliga no relatório (valem para todas as máquinas). A escolha
// vale enquanto o programa está aberto (sessionStorage: o F5 mantém; abrir de novo volta com
// tudo marcado — decisão de 28/10) e vai na URL (?blocos=) para o PDF do servidor sair igual.
export type Bloco = 'indicadores' | 'producaoHora' | 'paradasMotivo' | 'producaoAcumulada' | 'paradasHora' | 'linhaTempo'

export const BLOCOS: { id: Bloco; rotulo: string }[] = [
  { id: 'indicadores', rotulo: 'Indicadores' },
  { id: 'producaoHora', rotulo: 'Produção por hora' },
  { id: 'paradasMotivo', rotulo: 'Paradas por motivo' },
  { id: 'producaoAcumulada', rotulo: 'Produção acumulada × esperada' },
  { id: 'paradasHora', rotulo: 'Paradas por hora' },
  { id: 'linhaTempo', rotulo: 'Linha do tempo' },
]

// Padrão: tudo marcado (a linha do tempo pode ocupar várias folhas por máquina; quem não quiser desmarca)
export const BLOCOS_PADRAO: Bloco[] = BLOCOS.map(b => b.id)

const CHAVE = 'smartline.relatorio.blocos'

export function lerBlocos(daUrl: string | null): Bloco[] {
  const ids = new Set(BLOCOS.map(b => b.id))
  const valida = (lista: unknown): Bloco[] | null =>
    Array.isArray(lista) ? lista.filter((b): b is Bloco => typeof b === 'string' && ids.has(b as Bloco)) : null
  if (daUrl !== null) return valida(daUrl.split(',')) ?? []
  try {
    const guardado = sessionStorage.getItem(CHAVE)
    if (guardado) return valida(JSON.parse(guardado)) ?? BLOCOS_PADRAO
  } catch { /* sem armazenamento */ }
  return BLOCOS_PADRAO
}

export function guardarBlocos(blocos: Bloco[]) {
  try { sessionStorage.setItem(CHAVE, JSON.stringify(blocos)) } catch { /* sem armazenamento: só não lembra */ }
}
