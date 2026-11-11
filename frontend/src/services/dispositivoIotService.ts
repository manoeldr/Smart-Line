// Cadastro dos WISE e diagnóstico da comunicação: lista, Validar entradas, ping e broker.
// O WISE não é de nenhuma máquina: é escolhido da lista ao iniciar a medição e fica livre ao finalizar.
import { api } from './api'

export type TipoCanal = 'Contador' | 'Estado'

// A coleta em andamento que está usando um WISE.
export interface MedicaoDoWiseDto {
  acompanhamentoId: string
  maquinaLinhaId: string
  maquina: string
  linha: string
  cliente: string
  usuario: string
  iniciadoEmUtc: string
}

// Um WISE: cadastrado, conectado ao broker agora, que publicou desde que o backend subiu, ou em medição.
export interface WiseDto {
  // Cadastro; nulo = não cadastrado (conectou ou publicou, mas não está na lista)
  id: string | null
  cadastrado: boolean
  enderecoIp: string
  nome: string | null
  conectado: boolean
  clientId: string | null
  ultimaMensagemUtc: string | null
  mensagens: number
  // Nulo = livre (nenhuma medição usando)
  medicao: MedicaoDoWiseDto | null
  // Qualidade do sinal Wi‑Fi lida do próprio WISE a cada minuto: 0 (nenhum) a 5 (máximo); nula = ainda não lida ou falhou
  sinalNivel: number | null
  sinalLidoEmUtc: string | null
  sinalErro: string | null
  // Respondeu pela rede na última rodada (HTTP do sinal): ligado, mas talvez ainda sem conectar no broker
  naRede: boolean
}

export interface WiseCadastradoDto {
  id: string
  enderecoIp: string
  nome: string | null
  criadoEm: string
}

export interface SalvarWiseRequest {
  enderecoIp: string
  nome: string | null
}

export interface StatusColetaIotDto {
  brokerHabilitado: boolean
  brokerEmExecucao: boolean
  porta: number
  wiseConectados: number
  mensagensProcessadas: number
  mensagensDescartadas: number
  mensagensPerdidasFilaCheia: number
}

// Uma entrada do WISE agora, já em texto (Validar entradas).
export interface EntradaAoVivoDto {
  canal: string
  entrada: number
  tipo: TipoCanal
  nome: string
  recebida: boolean
  lidoEmUtc: string | null
  valor: number | null
  incremento: number | null
  intervaloSegundos: number | null
  valorBruto: boolean | null
  emAlarme: boolean | null
  texto: string | null
}

export interface EntradasDoWiseDto {
  enderecoIp: string
  conectado: boolean
  ultimaMensagemUtc: string | null
  medicao: MedicaoDoWiseDto | null
  entradas: EntradaAoVivoDto[]
}

export interface RespostaPingDto {
  sequencia: number
  respondeu: boolean
  tempoMs: number | null
  situacao: string
}

export interface ResultadoPingDto {
  enderecoIp: string
  respostas: RespostaPingDto[]
  enviados: number
  recebidos: number
  perdaPercentual: number
  tempoMinimoMs: number | null
  tempoMaximoMs: number | null
  tempoMedioMs: number | null
}

export const dispositivoIotService = {
  // Administrador, Desenvolvedor e Auditor (o Configurar medição usa para a situação do IP)
  listar: () => api.get<WiseDto[]>('/dispositivos-iot'),

  // Só Administrador e Desenvolvedor
  adicionar: (dados: SalvarWiseRequest) => api.post<WiseCadastradoDto>('/dispositivos-iot', dados),
  editar: (id: string, dados: SalvarWiseRequest) => api.put<WiseCadastradoDto>(`/dispositivos-iot/${id}`, dados),
  remover: (id: string) => api.delete<void>(`/dispositivos-iot/${id}`),
  status: () => api.get<StatusColetaIotDto>('/dispositivos-iot/status'),
  entradasDoIp: (ip: string) => api.get<EntradasDoWiseDto>(`/dispositivos-iot/entradas?ip=${encodeURIComponent(ip)}`),
  ping: (enderecoIp: string) => api.post<ResultadoPingDto>('/dispositivos-iot/ping', { enderecoIp }),
}
