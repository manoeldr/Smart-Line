// Painel de fábrica: a situação de hoje das linhas em medição neste servidor, sem login.
// Endpoint único, só leitura e sem parâmetros (ver PainelController no backend). Linha sem
// medição em andamento não vem; com nada rodando, a lista de clientes volta vazia.
import { api } from './api'

export type SituacaoPainel =
  | 'Rodando'
  | 'ParadaInterna'
  | 'ParadaExterna'
  | 'ParadaPlanejada'
  | 'SemComunicacao'
  | 'SemSessao'

export interface PainelMaquina {
  id: string
  nome: string
  critica: boolean
  emMedicao: boolean
  situacao: SituacaoPainel
  motivoParada: string | null
  oee: number | null
  producao: number
  refugo: number
  tempoParadoMs: number
  numParadas: number
  semComunicacaoMinutos: number | null
}

export interface PainelLinha {
  id: string
  nome: string
  oee: number | null
  disponibilidade: number
  performance: number | null
  qualidade: number
  producao: number
  refugo: number
  tempoParadoMs: number
  numParadas: number
  maquinaReferencia: string | null
  maquinas: PainelMaquina[]
}

export interface PainelCliente {
  id: string
  nome: string
  linhas: PainelLinha[]
}

export interface Painel {
  atualizadoEm: string
  clientes: PainelCliente[]
}

export const painelService = {
  obter: () => api.get<Painel>('/painel'),
}
