// Regras que dão o motivo das paradas no Semi Automático (catálogo e personalizadas por máquina da linha).
import { api } from './api'

export type TipoCondicao = 'SensorEmAlarme' | 'SensorForaDeAlarme' | 'TempoParadaMinimo'

export interface CondicaoDto {
  tipo: TipoCondicao
  canal: string | null
  tempoMinimoSegundos: number | null
}

export interface RegraDto {
  id: string
  prioridade: number
  nome: string
  motivoParadaId: string
  motivo: string
  tipo: 'Interna' | 'Externa' | 'Planejada'
  motivoAtivo: boolean
  ativa: boolean
  condicoes: CondicaoDto[]
  // De qual WISE da máquina a regra é (1 com um WISE só); ela só lê os sensores dele
  numeroWise: number
}

export interface ConjuntoRegrasDto {
  conjuntoId: string | null
  maquinaId: string
  maquina: string
  maquinaLinhaId: string | null
  personalizado: boolean
  regras: RegraDto[]
  // Quantidade de WISE dedicados para a máquina (uma aba de regras por WISE)
  quantidadeWise: number
}

// Uma regra na lista enviada ao salvar (a ordem da lista é a prioridade, WISE 1 antes do 2).
export interface SalvarRegraRequest {
  id: string | null
  nome: string | null
  motivoParadaId: string
  ativa: boolean
  condicoes: CondicaoDto[]
  numeroWise: number
}

export const regrasClassificacaoService = {
  doCatalogo: (maquinaId: string) =>
    api.get<ConjuntoRegrasDto>(`/regras-classificacao/catalogo/${maquinaId}`),
  salvarDoCatalogo: (maquinaId: string, regras: SalvarRegraRequest[]) =>
    api.put<ConjuntoRegrasDto>(`/regras-classificacao/catalogo/${maquinaId}`, { regras }),
  restaurarPadraoDoCatalogo: (maquinaId: string) =>
    api.post<ConjuntoRegrasDto>(`/regras-classificacao/catalogo/${maquinaId}/restaurar-padrao`, {}),

  salvarDaMaquinaLinha: (maquinaLinhaId: string, regras: SalvarRegraRequest[]) =>
    api.put<ConjuntoRegrasDto>(`/regras-classificacao/maquina-linha/${maquinaLinhaId}`, { regras }),
  removerPersonalizacao: (maquinaLinhaId: string) =>
    api.delete<ConjuntoRegrasDto>(`/regras-classificacao/maquina-linha/${maquinaLinhaId}`),

  // Regras que valem para a máquina da linha (personalizadas ou, se não houver, as do catálogo).
  daMaquinaLinha: (maquinaLinhaId: string) =>
    api.get<ConjuntoRegrasDto>(`/regras-classificacao/maquina-linha/${maquinaLinhaId}`),
}
