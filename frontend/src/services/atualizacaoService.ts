// Saiu versão nova? O backend consulta a última release do repositório público de
// atualizações (ver AtualizacaoController); quem baixa e troca os arquivos é o aplicativo do
// computador em que a pessoa está, pela ponte do WebView2.
import { api } from './api'

export interface AtualizacaoDto {
  /** Versão do servidor que respondeu (numa estação, a dela vem da ponte do aplicativo) */
  versaoInstalada: string
  /** Última publicada; nula quando não deu para consultar (sem internet, por exemplo) */
  versaoDisponivel: string | null
  temAtualizacao: boolean
  notas: string | null
  /** Endereço do .zip da release */
  url: string | null
  tamanhoBytes: number | null
  publicadaEm: string | null
  /** Por que não deu para consultar — para a tela dizer algo honesto em vez de "sem atualização" */
  motivo: string | null
  consultadoEm: string | null
  /** Máquinas medindo agora: atualizar o servidor interrompe a coleta delas por alguns segundos */
  maquinasMedindo: number
}

export const atualizacaoService = {
  verificar: (forcar = false) => api.get<AtualizacaoDto>(`/atualizacao${forcar ? '?forcar=true' : ''}`),
  /** Versão do servidor (para quem está no navegador; no aplicativo a versão vem da ponte) */
  versaoDoServidor: () => api.get<{ versao: string }>('/versao'),
}

/** "1.2.3" → [1, 2, 3]; o que não for número vira 0. */
function partes(versao: string): number[] {
  return versao.replace(/^v/i, '').split('.').map(p => Number(p) || 0)
}

/** a é mais nova que b? Compara 1.2.3 parte a parte. */
export function versaoMaisNova(a: string | null, b: string | null): boolean {
  if (!a || !b) return false
  const [x, y] = [partes(a), partes(b)]
  for (let i = 0; i < Math.max(x.length, y.length); i++) {
    const diferenca = (x[i] ?? 0) - (y[i] ?? 0)
    if (diferenca !== 0) return diferenca > 0
  }
  return false
}
