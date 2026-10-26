// Painel de fábrica: as linhas em medição deste servidor, sem login. Endpoint único, só leitura
// e sem parâmetros (ver PainelController no backend). Devolve o mesmo que os blocos do Overview
// consomem, para a tela pública reaproveitar os componentes em vez de ter desenho próprio.
// Com nada em andamento, a lista de clientes volta vazia.
import { api } from './api'
import type { LinhaDashboardDto } from './dashboardService'
import type { SessaoDetalheDto } from './sessaoDetalheService'
import type { Linha } from '../types'

export interface PainelLinha {
  /** O mesmo que o Overview recebe em GET clientes/{id}/linhas */
  linha: Linha
  /** O mesmo da visão Linha do Dashboard */
  geral: LinhaDashboardDto
  /** Detalhe da sessão de cada máquina medindo, na ordem da linha (linha do tempo) */
  sessoes: SessaoDetalheDto[]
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
