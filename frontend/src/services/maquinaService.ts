import { api } from './api'

export interface MotivoParadaDto {
  id: string
  nome: string
  tipo: string
}

export const maquinaService = {
  getMotivosParada: (maquinaId: string) =>
    api.get<MotivoParadaDto[]>(`/maquinas/${maquinaId}/motivos-parada`),

  criarMotivoParada: (maquinaId: string, nome: string, tipo: string) =>
    api.post<MotivoParadaDto>(`/maquinas/${maquinaId}/motivos-parada`, { nome, tipo }),

  // Planejado vai para a lista da instalação (Configurações → Geral), não para a máquina
  criarMotivoParadaPlanejado: (maquinaId: string, nome: string) =>
    api.post<MotivoParadaDto>(`/maquinas/${maquinaId}/motivos-parada`, { nome, tipo: 'Planejada' }),

  deletarMotivoParada: (motivoId: string) =>
    api.delete<void>(`/maquinas/motivos-parada/${motivoId}`),
}