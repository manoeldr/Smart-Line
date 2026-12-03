// Coleta Automática (PLC): testar a leitura, iniciar e finalizar. Rotas: api/coleta-plc.
import { api } from './api'
import type { TipoDadoPlc, UsoPlc } from './tabelasPlcService'

// Onde está o PLC. O IP é de cada medição (muda de máquina para máquina); o DB vem da tabela, ajustável.
export interface ConexaoPlc {
  ip: string
  numeroDb: number
  rack: number
  slot: number
  cpu: string
  porta: number
  simulado: boolean
}

export interface TestarLeituraPlcRequest {
  tabelaPlcId: string
  ip: string
  numeroDb: number
  rack: number
  slot: number
  cpu: string
  porta: number
  // Lê o simulador de PLC (Desenvolvedor) em vez de um PLC na rede; o IP é ignorado
  simulado: boolean
}

// O que veio do PLC para uma linha da tabela
export interface LinhaLidaPlcDto {
  texto: string
  // O offset byte.bit, como na tabela
  endereco: string
  tipo: TipoDadoPlc
  uso: UsoPlc | null
  valor: number
  // Só nos sinais de situação: se está ligado nesta leitura
  ligado: boolean | null
}

export interface TesteLeituraPlcDto {
  // Falso = o PLC não respondeu; o motivo vem em "erro"
  sucesso: boolean
  erro: string | null
  textoSituacao: string | null
  usoSituacao: UsoPlc | null
  semSinalDeSituacao: boolean
  linhas: LinhaLidaPlcDto[]
}

export interface IniciarColetaPlcRequest extends TestarLeituraPlcRequest {
  maquinaLinhaId: string
  // Garrafas por unidade contada no PLC
  multiplicador: number
  // Z: segundos fora de "rodando" para virar parada (0 registra toda parada)
  tempoDeteccaoParadaSegundos: number
  velocidadeNominal: number | null
  sobreVelocidade: number
  // "Produção até então"; nula = 0
  producaoInicial: number | null
  // Textos dos campos extras não obrigatórios que esta medição coleta
  camposOpcionais: string[]
}

export interface ColetaPlcIniciadaDto {
  acompanhamentoId: string
  maquinaLinhaId: string
  sessaoId: string
}

export interface UltimaConfiguracaoPlcDto {
  iniciadoEm: string
  nomeTabela: string
  // Nulo se a tabela daquela medição não existe mais no cadastro
  tabelaPlcId: string | null
  conexao: ConexaoPlc
  multiplicador: number
  tempoDeteccaoParadaSegundos: number
  camposOpcionais: string[]
}

// Retrato ao vivo de uma medição automática (o que o coletor tem em memória)
export interface SituacaoColetaPlcDto {
  acompanhamentoId: string
  maquinaLinhaId: string
  situacao: 'Rodando' | 'Parada' | 'SemComunicacao' | 'AguardandoPrimeiraAmostra'
  // Texto do último sinal de situação visto ligado (ex.: "Falta de produto")
  textoStatus: string | null
  // Na última leitura nenhum sinal de situação estava ligado
  semSinalDeSituacao: boolean
  inicioParadaUtc: string | null
  ultimaLeituraUtc: string | null
  // Valores brutos do PLC (antes do multiplicador)
  contadorProducao: number | null
  contadorRefugo: number | null
  codigoFalha: number | null
  velocidadeAtual: number | null
  velocidadeNominal: number | null
  // Leituras seguidas sem resposta; 0 quando a última deu certo
  falhasSeguidas: number
  ultimoErro: string | null
}

export const CPUS_PLC: { valor: string; rotulo: string }[] = [
  { valor: 'S71500', rotulo: 'S7-1500' },
  { valor: 'S71200', rotulo: 'S7-1200' },
  { valor: 'S7300', rotulo: 'S7-300' },
  { valor: 'S7400', rotulo: 'S7-400' },
]

export const Z_PADRAO_PLC = 10
export const Z_MAXIMO_PLC = 3600

export const coletaPlcService = {
  // Última configuração usada na máquina; indefinida se ela nunca mediu pelo PLC (204).
  ultimaConfiguracao: (maquinaLinhaId: string) =>
    api.get<UltimaConfiguracaoPlcDto | undefined>(`/coleta-plc/maquina/${maquinaLinhaId}/ultima-configuracao`),

  // Lê o PLC uma vez, sem gravar nada. PLC que não responde volta com sucesso = false.
  testarLeitura: (dados: TestarLeituraPlcRequest) => api.post<TesteLeituraPlcDto>('/coleta-plc/testar-leitura', dados),

  // Retrato ao vivo da máquina; indefinido se ela não está em medição automática (204).
  situacaoDaMaquina: (maquinaLinhaId: string) =>
    api.get<SituacaoColetaPlcDto | undefined>(`/coleta-plc/maquina/${maquinaLinhaId}`),

  iniciar: (dados: IniciarColetaPlcRequest) => api.post<ColetaPlcIniciadaDto>('/coleta-plc/iniciar', dados),
  finalizar: (acompanhamentoId: string) => api.post<void>(`/coleta-plc/${acompanhamentoId}/finalizar`, {}),
}
