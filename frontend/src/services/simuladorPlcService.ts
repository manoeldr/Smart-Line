// Simulador de PLC (Área do Desenvolvedor): PLCs de mentira no backend, com DBs em memória,
// para validar o Modo Automático sem máquina. Rotas: api/dev/simulador-plc (só Desenvolvedor).
import { api } from './api'
import type { TipoDadoPlc, UsoPlc } from './tabelasPlcService'

export interface LinhaSimuladaDto {
  texto: string
  // O offset byte.bit
  endereco: string
  tipo: TipoDadoPlc
  uso: UsoPlc | null
  // Para sinal lido de um número: o valor que o liga
  valorDoSinal: number | null
  // Liga e desliga pela situação escolhida; as outras linhas têm o valor digitado
  sinal: boolean
  // O que está no endereço agora
  valorAtual: number
}

// Modo automático de um DB: a máquina alterna sozinha entre rodando e parada (tempos em minutos)
export interface AutomaticoSimulado {
  // Cada período rodando dura de metade a uma vez e meia este tempo
  rodandoMedioMin: number
  paradaMinimaMin: number
  paradaMaximaMin: number
}

export interface DbSimuladoDto {
  numeroDb: number
  nomeTabela: string
  // Texto do sinal ligado; nulo = nenhum
  situacao: string | null
  // Unidades do PLC por hora enquanto rodando
  ritmoPorHora: number
  linhas: LinhaSimuladaDto[]
  // Nulo = modo automático desligado
  automatico: AutomaticoSimulado | null
  // No automático: quando a situação muda sozinha de novo
  proximaTrocaUtc: string | null
}

// Um PLC simulado. O nome faz as vezes do IP: é por ele que a medição simulada escolhe o PLC.
export interface ClpSimuladoDto {
  nome: string
  // Desligado, toda leitura deste PLC falha
  ligado: boolean
  dbs: DbSimuladoDto[]
}

export interface SimuladorPlcDto {
  plcs: ClpSimuladoDto[]
}

const BASE = '/dev/simulador-plc'
const doPlc = (plc: string) => `${BASE}/plcs/${encodeURIComponent(plc)}`
const doDb = (plc: string, numeroDb: number) => `${doPlc(plc)}/dbs/${numeroDb}`

// Toda alteração devolve o estado novo
export const simuladorPlcService = {
  estado: () => api.get<SimuladorPlcDto>(BASE),
  ligar: (plc: string, ligado: boolean) => api.post<SimuladorPlcDto>(`${doPlc(plc)}/ligado`, { ligado }),
  // Monta (ou refaz, zerado) o DB da tabela no PLC; o PLC passa a existir com o primeiro DB
  montar: (plc: string, tabelaPlcId: string, numeroDb: number | null) =>
    api.post<SimuladorPlcDto>(`${doPlc(plc)}/dbs`, { tabelaPlcId, numeroDb }),
  remover: (plc: string, numeroDb: number) => api.delete<SimuladorPlcDto>(doDb(plc, numeroDb)),
  situacao: (plc: string, numeroDb: number, texto: string | null) =>
    api.post<SimuladorPlcDto>(`${doDb(plc, numeroDb)}/situacao`, { texto }),
  ritmo: (plc: string, numeroDb: number, unidadesPorHora: number) =>
    api.post<SimuladorPlcDto>(`${doDb(plc, numeroDb)}/ritmo`, { unidadesPorHora }),
  // Sem opções = desliga o modo automático
  automatico: (plc: string, numeroDb: number, opcoes: AutomaticoSimulado | null) =>
    api.post<SimuladorPlcDto>(`${doDb(plc, numeroDb)}/automatico`, opcoes ? { ligado: true, ...opcoes } : { ligado: false }),
  valor: (plc: string, numeroDb: number, texto: string, valor: number) =>
    api.post<SimuladorPlcDto>(`${doDb(plc, numeroDb)}/valor`, { texto, valor }),
}
