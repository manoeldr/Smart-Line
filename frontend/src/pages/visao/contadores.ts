// Como os tipos de garrafa do sistema de visão aparecem na tela: nome, ordem e cor.
// O sistema de visão pode mandar tipos novos a qualquer momento; os que a tela ainda não
// conhece aparecem com o nome que vieram, arrumado.
import type { ContadoresVisao } from '../../services/visaoService'

const ROTULOS: Record<string, string> = {
  em_pe: 'Em pé',
  tombadas: 'Tombadas',
}

// Em pé no azul da produção e tombadas em vermelho, como no resto do sistema; os outros
// tipos pegam as cores seguintes, sempre na mesma ordem.
const CORES: Record<string, string> = {
  em_pe: '#1961ac',
  tombadas: '#ef4444',
}
const OUTRAS_CORES = ['#f59e0b', '#10b981', '#8b5cf6', '#ec4899', '#0891b2', '#71717a']

const ORDEM = ['em_pe', 'tombadas']

export function rotuloContador(tipo: string): string {
  if (ROTULOS[tipo]) return ROTULOS[tipo]
  const texto = tipo.replace(/_/g, ' ').trim()
  return texto ? texto.charAt(0).toUpperCase() + texto.slice(1) : tipo
}

/** Os tipos na ordem da tela: em pé, tombadas e depois os outros em ordem alfabética. */
export function tiposEmOrdem(...conjuntos: (ContadoresVisao | null | undefined)[]): string[] {
  const tipos = new Set<string>()
  for (const conjunto of conjuntos) {
    if (conjunto) Object.keys(conjunto).forEach(t => tipos.add(t))
  }
  const posicao = (t: string) => (ORDEM.includes(t) ? ORDEM.indexOf(t) : ORDEM.length)
  return [...tipos].sort((a, b) => posicao(a) - posicao(b) || a.localeCompare(b))
}

/** A cor de um tipo; `tipos` é a lista em ordem, para os desconhecidos não trocarem de cor. */
export function corContador(tipo: string, tipos: string[]): string {
  if (CORES[tipo]) return CORES[tipo]
  const outros = tipos.filter(t => !CORES[t])
  return OUTRAS_CORES[Math.max(0, outros.indexOf(tipo)) % OUTRAS_CORES.length]
}

export function numero(valor: number | null | undefined): string {
  return valor === null || valor === undefined ? '—' : valor.toLocaleString('pt-BR')
}

/** "Depois da Enchedora" ou "Início da linha". */
export function posicaoNaLinha(depoisDaMaquina: string | null): string {
  return depoisDaMaquina ? `Depois da ${depoisDaMaquina}` : 'Início da linha'
}
