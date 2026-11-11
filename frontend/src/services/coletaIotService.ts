// Coleta IoT (WISE): iniciar, finalizar, painel ao vivo da máquina.
import { api } from './api'

// Canal lido na medição. Multiplicador = garrafas por pulso (1 quando não há multiplicador).
export interface CanalMedicaoRequest {
  canal: string
  multiplicador: number
}

// Um dos WISE da medição: a posição na máquina (1..4), o aparelho e as entradas marcadas nele.
export interface WiseMedicaoRequest {
  numero: number
  enderecoIp: string
  canais: CanalMedicaoRequest[]
}

export interface IniciarColetaRequest {
  maquinaLinhaId: string
  // IP do WISE 1 (o único, na máquina com um WISE só): fica associado a ela até finalizar a medição
  enderecoIpWise: string
  velocidadeNominal: number | null
  sobreVelocidade: number | null
  // Entradas do WISE 1 (ignoradas quando `wises` vem preenchido)
  canais: CanalMedicaoRequest[]
  // Leitura do contador da máquina ao iniciar ("produção até então"); nula = 0
  producaoInicial?: number | null
  // Todos os WISE da medição (máquina com mais de um WISE); ausente = só o WISE 1 acima
  wises?: WiseMedicaoRequest[]
}

// Um WISE de uma coleta em andamento.
export interface WiseDaColetaDto {
  numero: number
  enderecoIp: string
  ultimaMensagemEm: string | null
}

export interface ColetaIniciadaDto {
  acompanhamentoId: string
  maquinaLinhaId: string
  sessaoId: string
  // Preenchido quando o SmartLine não conseguiu zerar os contadores do WISE ao iniciar
  avisoContadores?: string | null
}

export type SituacaoColeta = 'Rodando' | 'Parada' | 'SemComunicacao' | 'AguardandoPrimeiraAmostra'

export interface ParadaAbertaDto {
  paradaId: string
  inicio: string
  motivoId: string | null
  motivo: string | null
  tipo: 'Interna' | 'Externa' | 'Planejada'
}

export interface ColetaIotResumoDto {
  acompanhamentoId: string
  maquinaLinhaId: string
  maquina: string
  linhaId: string
  linha: string
  cliente: string
  usuarioId: string
  usuario: string
  iniciadoEm: string
  tempoDeteccaoParadaSegundos: number
  // Entradas de todos os WISE (cada uma diz de qual WISE é)
  canais: (CanalMedicaoRequest & { wise: number })[]
  // IP do WISE 1 (compatibilidade); a lista completa está em `wises`
  enderecoIp: string | null
  wises: WiseDaColetaDto[]
  sessaoId: string | null
  sessaoInicio: string | null
  velocidadeNominal: number
  producaoConsolidada: number
  refugoConsolidado: number
  ultimaConsolidacao: string | null
  paradaAberta: ParadaAbertaDto | null
  semComunicacaoDesde: string | null
  paradasNaoClassificadas: number
  maquinaId: string
}

export interface SensorAoVivoDto {
  canal: string
  nome: string
  valorBruto: boolean
  emAlarme: boolean
  texto: string
  // De qual WISE da medição (1 com um WISE só)
  wise: number
}

// Valor atual de um contador, por WISE.
export interface ContadorAoVivoDto {
  wise: number
  canal: string
  valor: number
}

// Cada WISE da coleta: conectado agora e se está calado para o motor (sem amostra há tempo demais).
export interface WiseDoPainelDto {
  numero: number
  enderecoIp: string
  conectado: boolean
  calado: boolean
  // Qualidade do sinal Wi‑Fi (0 a 5), lida do aparelho a cada minuto; nula = ainda não lida
  sinalNivel: number | null
  // Respondeu pela rede na última rodada: ligado, mas talvez ainda conectando no broker
  naRede: boolean
}

// Coleta ligada numa máquina, com o que vem do banco e o estado ao vivo do motor.
export interface ColetaIotPainelDto {
  coleta: ColetaIotResumoDto
  situacao: SituacaoColeta | null
  ultimaMensagem: string | null
  producaoSessao: number
  refugoSessao: number
  sensores: SensorAoVivoDto[]
  contadores: ContadorAoVivoDto[]
  // Todos os WISE da coleta conectados
  wiseConectado: boolean
  wises: WiseDoPainelDto[]
}

// Como foi a última medição IoT de uma máquina (WISE, entradas e multiplicadores).
export interface UltimaConfiguracaoIotDto {
  iniciadoEm: string
  wises: WiseMedicaoRequest[]
}

export const coletaIotService = {
  // Última configuração usada na máquina; indefinida se ela nunca mediu por IoT (204).
  ultimaConfiguracao: (maquinaLinhaId: string) =>
    api.get<UltimaConfiguracaoIotDto | undefined>(`/coleta-iot/maquina/${maquinaLinhaId}/ultima-configuracao`),

  // Todas as coletas ligadas (Área do Desenvolvedor)
  painel: () => api.get<ColetaIotPainelDto[]>('/coleta-iot'),

  // Coleta ligada na máquina; a API responde 404 quando a máquina não está em coleta.
  painelDaMaquina: (maquinaLinhaId: string) => api.get<ColetaIotPainelDto>(`/coleta-iot/maquina/${maquinaLinhaId}`),

  iniciar: (dados: IniciarColetaRequest) => api.post<ColetaIniciadaDto>('/coleta-iot/iniciar', dados),
  finalizar: (acompanhamentoId: string) => api.post<void>(`/coleta-iot/${acompanhamentoId}/finalizar`, {}),
}
