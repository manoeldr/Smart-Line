// Sistema de visão (câmeras nos trechos de transporte da linha): o que as telas da seção
// Visão mostram (api/visao), o cadastro das câmeras e das chaves de API (api/integracoes) e
// o simulador da Área do Desenvolvedor (api/dev/simulador-visao).
import { api, fetchAutenticado } from './api'

// Tipo de garrafa → quantidade. As chaves vêm do sistema de visão ("em_pe", "tombadas" e
// as que ele criar depois).
export type ContadoresVisao = Record<string, number>

// Como está uma câmera agora.
export interface SituacaoCameraDto {
  id: string
  codigo: string
  nome: string | null
  linhaId: string | null
  // A câmera fica no transporte que sai desta máquina; nulo = início da linha
  depoisDaMaquinaLinhaId: string | null
  depoisDaMaquina: string | null
  // Acumulados da leitura mais recente; nulo = nunca enviou
  contadores: ContadoresVisao | null
  ultimaLeituraEm: string | null
  recebidaEm: string | null
  semComunicacao: boolean
  // Tem o endereço do sistema de visão: dá para ver a imagem e zerar
  temCamera: boolean
  zeradoEm: string | null
  zeradoPor: string | null
}

export interface HoraVisaoDto {
  // Início da hora cheia (UTC)
  hora: string
  contadores: ContadoresVisao
}

// Quanto a câmera contou num período (já descontados os acumulados e os zeramentos).
export interface EstatisticasVisaoDto {
  totais: ContadoresVisao
  // Só as horas que tiveram leitura
  porHora: HoraVisaoDto[]
  primeiraLeituraEm: string | null
  ultimaLeituraEm: string | null
  leituras: number
}

// Cadastro (Configurações → Integrações)
export interface EquipamentoVisaoDto {
  id: string
  codigo: string
  nome: string | null
  linhaId: string | null
  linha: string | null
  cliente: string | null
  depoisDaMaquinaLinhaId: string | null
  depoisDaMaquina: string | null
  enderecoSistema: string | null
  // A chave em si nunca volta da API
  temChaveSistema: boolean
  criadoEm: string
  ultimaLeituraEm: string | null
}

export interface SalvarEquipamentoVisaoRequest {
  codigo: string
  nome: string | null
  linhaId: string | null
  depoisDaMaquinaLinhaId: string | null
  enderecoSistema: string | null
  // Na edição: nulo = fica a que está; vazio = remove
  chaveSistema: string | null
}

export interface ChaveApiDto {
  id: string
  nome: string
  // Últimos caracteres, para reconhecer a chave
  final: string
  criadaEm: string
  revogadaEm: string | null
  ultimoUsoEm: string | null
}

// Só na resposta de quem gerou: o texto da chave não aparece de novo.
export interface ChaveApiGeradaDto {
  id: string
  nome: string
  final: string
  criadaEm: string
  chave: string
}

// Simulador (Área do Desenvolvedor)
export interface OpcoesSimuladorVisaoDto {
  cameras: number
  intervaloSegundos: number
  garrafasPorMinuto: number
  tombadasPercentual: number
}

export interface CameraSimuladaDto {
  codigo: string
  emPe: number
  tombadas: number
}

export interface SimuladorVisaoDto {
  ligado: boolean
  ligadoEm: string | null
  opcoes: OpcoesSimuladorVisaoDto | null
  cameras: CameraSimuladaDto[]
}

export const visaoService = {
  // Câmeras de uma linha, na ordem em que estão nela; sem linha, todas as do servidor
  situacao: (linhaId?: string | null) =>
    api.get<SituacaoCameraDto[]>(`/visao/equipamentos${linhaId ? `?linhaId=${linhaId}` : ''}`),

  estatisticas: (id: string, inicio: Date, fim: Date) =>
    api.get<EstatisticasVisaoDto>(
      `/visao/equipamentos/${id}/estatisticas?inicio=${encodeURIComponent(inicio.toISOString())}&fim=${encodeURIComponent(fim.toISOString())}`),

  zerar: (id: string) => api.post<{ zeradoEm: string }>(`/visao/equipamentos/${id}/zerar`, {}),

  // A foto do momento. Vem como arquivo porque precisa do login no cabeçalho (um <img> não manda).
  foto: async (id: string, sinal?: AbortSignal): Promise<Blob> => {
    const res = await fetchAutenticado(`/api/visao/equipamentos/${id}/camera?modo=imagem`, { signal: sinal })
    if (!res.ok) throw new Error((await res.text()) || `Erro ${res.status}`)
    return res.blob()
  },
}

export const integracoesService = {
  equipamentos: () => api.get<EquipamentoVisaoDto[]>('/integracoes/visao/equipamentos'),
  adicionarEquipamento: (dados: SalvarEquipamentoVisaoRequest) =>
    api.post<EquipamentoVisaoDto>('/integracoes/visao/equipamentos', dados),
  editarEquipamento: (id: string, dados: SalvarEquipamentoVisaoRequest) =>
    api.put<EquipamentoVisaoDto>(`/integracoes/visao/equipamentos/${id}`, dados),
  removerEquipamento: (id: string) => api.delete<void>(`/integracoes/visao/equipamentos/${id}`),

  chaves: () => api.get<ChaveApiDto[]>('/integracoes/chaves'),
  gerarChave: (nome: string) => api.post<ChaveApiGeradaDto>('/integracoes/chaves', { nome }),
  revogarChave: (id: string) => api.delete<void>(`/integracoes/chaves/${id}`),
}

export const simuladorVisaoService = {
  situacao: () => api.get<SimuladorVisaoDto>('/dev/simulador-visao'),
  ligar: (opcoes: OpcoesSimuladorVisaoDto) => api.post<SimuladorVisaoDto>('/dev/simulador-visao/ligar', opcoes),
  desligar: () => api.post<SimuladorVisaoDto>('/dev/simulador-visao/desligar', {}),
}
