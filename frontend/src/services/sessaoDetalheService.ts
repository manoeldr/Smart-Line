import { api } from './api'

export interface PontoExtraDto {
  hora: string
  valor: number
}

export interface CampoGraficoDto {
  campoMaquinaId: string
  nome: string
  unidade: string | null
  pontos: PontoExtraDto[]
}

// Tempo parado dentro de uma hora (hora = início da hora), por tipo
export interface ParadaPorHoraDto {
  hora: string
  internaMs: number
  externaMs: number
  planejadaMs: number
}

// Tempo parado e número de paradas de um motivo na sessão (maior primeiro)
export interface ParadaPorMotivoDto {
  motivoId: string | null
  motivo: string
  tipo: 'Interna' | 'Externa' | 'Planejada'
  duracaoMs: number
  quantidade: number
}

export interface PontoProducaoDto {
  hora: string
  quantidade: number
  // Semi Automático: hora ainda em andamento (o valor ainda vai crescer)
  parcial?: boolean
  // Semi Automático: produção feita sem comunicação, dividida pelas horas do período (cinza; fora do OEE)
  semComunicacao?: number
}

export interface EventoTimelineDto {
  // SemComunicacao: WISE fora (fica fora do OEE)
  // Inicio e Fim: começo e término da medição (Fim: motivoNome diz 'ViradaDoDia' ou 'Manual')
  tipo: 'Inicio' | 'Fim' | 'Marcha' | 'Parada' | 'SemComunicacao'
  horario: string
  motivoNome: string | null
  motivoTipo: string | null
  duracaoMs: number | null
  fotoPath: string | null
  // Só nas paradas: para editar o motivo e ver o histórico
  paradaId?: string | null
  motivoId?: string | null
  // Parada ou sem comunicação ainda em curso: duracaoMs é até agora
  emAndamento?: boolean
}

export interface SessaoDetalheDto {
  sessaoId: string
  maquinaNome: string
  inicio: string
  fim: string | null
  status: string
  velocidadeNominal: number
  sobreVelocidade: number
  // Nulos enquanto a sessão não tem a segunda leitura de produção: sem duas leituras não há
  // produção real para comparar com a esperada, e um OEE 0 % mentiria (ver OeeService).
  oee: number | null
  eficiencia: number | null
  disponibilidade: number
  qualidade: number
  tempoRodandoMs: number
  tempoParadoMs: number
  producao: number
  refugo: number
  mttrMs: number | null
  mtbfMs: number | null
  camposExtras: CampoGraficoDto[]
  pontosProducao: PontoProducaoDto[]
  eventos: EventoTimelineDto[]
  // Máquina do catálogo (motivos de parada)
  maquinaId?: string | null
  // No Semi Automático o gráfico de produção vem por hora (cada ponto no início da hora)
  tipoColeta?: 'Manual' | 'SemiAutomatico' | 'Automatico' | null
  // Gráficos de paradas (a parada em curso conta até agora)
  paradasPorHora?: ParadaPorHoraDto[] | null
  paradasPorMotivo?: ParadaPorMotivoDto[] | null
  // Tempo rodando ÷ nº de paradas externas (as externas não entram no MTBF)
  intervaloMedioExternasMs?: number | null
  // Tempos do OEE, as fatias que somam o total: total = fim − início (bruto) = rodando + interno +
  // externo + planejado + sem comunicação; disponível = total − sem comunicação − planejado.
  // Opcionais só porque um backend antigo não os manda (a tela trata como 0).
  tempoTotalMs?: number
  tempoPlanejadoMs?: number
  tempoDisponivelMs?: number
  tempoInternoMs?: number
  tempoExternoMs?: number
  tempoSemComunicacaoMs?: number
  numParadas?: number
  numParadasInternas?: number
  numParadasExternas?: number
  numParadasPlanejadas?: number
  // Pico de produção da sessão em garrafas/h: a maior velocidade momentânea (V-Graph do relatório); nulo sem produção
  picoProducaoHora?: number | null
}

export const sessaoDetalheService = {
  getUltimaSessaoDetalhe: (maquinaLinhaId: string) =>
    api.get<SessaoDetalheDto>(`/maquinas-linha/${maquinaLinhaId}/ultima-sessao-detalhe`),

  // Uma sessão específica (a do dia escolhido no filtro do Overview)
  getSessaoDetalhe: (sessaoId: string) =>
    api.get<SessaoDetalheDto>(`/sessoes/${sessaoId}/detalhe`),
}