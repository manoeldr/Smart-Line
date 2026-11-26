// Área do Desenvolvedor: log do backend e simulador de WISE (api/dev, só nível Desenvolvedor).
import { api } from './api'

export type NivelLog = 'Information' | 'Warning' | 'Error' | 'Critical'

export interface LinhaLogDto {
  sequencia: number
  instante: string
  nivel: NivelLog
  categoria: string
  mensagem: string
  excecao: string | null
}

export interface LogsDto {
  ultimaSequencia: number
  capacidade: number
  linhas: LinhaLogDto[]
}

// O que o Desenvolvedor escolhe ao ligar o simulador (tempos em minutos).
export interface OpcoesSimuladorDto {
  maquinas: number
  intervaloSegundos: number
  garrafasPorMinuto: number[] | null
  garrafasPorPulso: number[] | null
  rejeitoPercentual: number
  primeiroIp: number
  automatico: boolean
  rodandoMedioMin: number
  paradaMinimaMin: number
  paradaMaximaMin: number
  quedas: boolean
  quedaMediaMin: number
  quedaMinimaMin: number
  quedaMaximaMin: number
  portaHttp: number
  // Depois de uma falta na entrada, quanto o contador ainda anda (e demora a voltar); 0 = imediato
  esvaziamentoSegundos: number
}

export type CenarioSimulado =
  | 'Rodando' | 'FaltaGarrafas' | 'AbaixoAcumuloMinimo' | 'SaidaGarrafasBloqueada'
  | 'SaidaCaixasBloqueada' | 'ParadaSemCausa' | 'Desligado'

export interface MaquinaSimuladaDto {
  numero: number
  enderecoIp: string
  cenario: CenarioSimulado
  falha: 'SemRede' | 'SemEnergia' | null
  contadorProducao: number
  contadorRejeito: number
  conectada: boolean
  automatico: boolean
  proximaMudanca: string | null
  proximaMudancaComunicacao: string | null
  garrafasPorMinuto: number
  garrafasPorPulso: number
  interfaceHttp: boolean
  // O contador anda agora? "esvaziando", "enchendo" ou "parada pela máquina (outro WISE)"
  contando: boolean
  contagem: string | null
  // Outros WISE simulados que estão na mesma medição (máquina)
  mesmaMaquina: number[] | null
  // Ritmo agora (pulsos/min) e, em medição, o teto (nominal × sobrevelocidade da medição); teto nulo fora de medição
  pulsosPorMinutoAgora: number | null
  pulsosPorMinutoLimite: number | null
}

export interface SimuladorDto {
  ligado: boolean
  ligadoEm: string | null
  portaBroker: number
  opcoes: OpcoesSimuladorDto | null
  maquinas: MaquinaSimuladaDto[]
  // Ao desligar: WISE simulados que continuaram cadastrados por estarem em medição
  aviso?: string | null
}

// As mesmas ações do console do simulador.
export type AcaoSimulada =
  | 'rodando' | 'falta' | 'minimo' | 'saida' | 'caixas' | 'parada'
  | 'desligar' | 'semrede' | 'reiniciar' | 'auto' | 'manual'

// Licença (só com o backend em desenvolvimento; fora dele a API responde 404)
export interface SituacaoLicencaDevDto {
  licencaAtiva: boolean
  macPreferido: string
  macsFisicos: string[]
  // Senha do perfil Desenvolvedor neste computador (derivada do segredo e do MAC; não fica no banco)
  senhaDesenvolvedor: string
}

export interface ChaveGeradaDto {
  macAddress: string
  chave: string
  senhaDesenvolvedor: string
}

// Código de recuperação de senha de um usuário num computador, para o dia de hoje
export interface CodigoRecuperacaoDto {
  macAddress: string
  login: string
  codigo: string
  // "yyyy-mm-dd" do dia para o qual vale (a instalação aceita hoje e ontem)
  validoEm: string
}

// Uma instalação no caderninho do suporte (Desenvolvedor → Licença). Só identificação e MAC
// ficam guardados: chave e senha vêm derivadas do MAC a cada listagem.
export interface InstalacaoRegistradaDto {
  id: string
  identificacao: string
  macAddress: string
  observacoes: string | null
  chave: string
  senhaDesenvolvedor: string
  criadoEm: string
}

export interface SalvarInstalacaoRequest {
  id?: string
  identificacao: string
  macAddress: string
  observacoes?: string | null
}

// Um IP que publicou no broker desde que o backend subiu (Desenvolvedor → Coleta)
export interface WiseVistoDto {
  enderecoIp: string
  clientId: string
  topico: string
  ultimaMensagemUtc: string
  mensagens: number
  conectadoAgora: boolean
  cadastrado: boolean
  nome: string | null
}

export const desenvolvedorService = {
  wisesVistos: () => api.get<WiseVistoDto[]>('/dev/wises'),
  logs: (depoisDe = 0, nivel?: NivelLog | '', texto?: string, maximo = 500) => {
    const p = new URLSearchParams({ depoisDe: String(depoisDe), maximo: String(maximo) })
    if (nivel) p.set('nivel', nivel)
    if (texto?.trim()) p.set('texto', texto.trim())
    return api.get<LogsDto>(`/dev/logs?${p}`)
  },

  simulador: () => api.get<SimuladorDto>('/dev/simulador'),
  ligarSimulador: (opcoes: OpcoesSimuladorDto) => api.post<SimuladorDto>('/dev/simulador/ligar', opcoes),
  desligarSimulador: () => api.post<SimuladorDto>('/dev/simulador/desligar', {}),
  /** numero 0 = todas as máquinas. */
  comando: (numero: number, acao: AcaoSimulada) =>
    api.post<SimuladorDto>(`/dev/simulador/maquinas/${numero}/comando`, { acao }),

  licenca: () => api.get<SituacaoLicencaDevDto>('/dev/licenca'),
  gerarChave: (macAddress: string) => api.post<ChaveGeradaDto>('/dev/licenca/gerar', { macAddress }),
  gerarCodigoRecuperacao: (macAddress: string, login: string) =>
    api.post<CodigoRecuperacaoDto>('/dev/licenca/codigo-recuperacao', { macAddress, login }),
  instalacoes: () => api.get<InstalacaoRegistradaDto[]>('/dev/licenca/instalacoes'),
  salvarInstalacao: (req: SalvarInstalacaoRequest) =>
    api.post<InstalacaoRegistradaDto>('/dev/licenca/instalacoes', req),
  removerInstalacao: (id: string) => api.delete<void>(`/dev/licenca/instalacoes/${id}`),
}
