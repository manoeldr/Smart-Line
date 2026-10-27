import { api } from './api'
import { gravarOuGuardar, idLocal } from './fila'

export interface SessaoDto {
  id: string
  maquinaLinhaId: string
  usuarioId: string
  inicio: string
  fim: string | null
  previsaoTermino: string | null
  status: string
  tipoColeta: string
  velocidadeNominal: number
  sobreVelocidade: number
  camposSelecionados: string[]
  // Quem iniciou (nome), para a tabela de medições em andamento
  usuarioNome?: string | null
  // Em que computador a medição foi iniciada: é lá (ou no servidor) que ela pode ser apontada
  iniciadaNoComputador?: string | null
}

export interface AbrirSessaoParams {
  maquinaLinhaId: string
  velocidadeNominal: number
  sobreVelocidade: number
  previsaoTermino: string | null
  tipoColeta: string
  campoMaquinaIds: string[]
}

export interface FinalizarExtra {
  campoMaquinaId: string
  valor: number
}

// Uma linha de leitura já registrada no banco — usada pra reconstruir a tela de Medição
// inteiramente a partir do servidor (não do localStorage), ao retomar uma sessão ativa.
export interface LeituraReconstruidaDto {
  hora: string
  inicial: boolean
  producao: number | null
  extras: Record<string, number>
}

export interface SessaoAtivaDto {
  sessaoId: string
  maquinaLinhaId: string
  maquinaId: string
  maquinaNome: string
  critica: boolean
  medeProducao: boolean
  velocidadeNominal: number
  sobreVelocidade: number
  linhaId: string
  linhaNome: string
  inicio: string
  previsaoTermino: string | null
  camposSelecionados: string[]
  status: 'Rodando' | 'Parada' | 'Pausada'
  leituras: LeituraReconstruidaDto[]
  paradaAtivaId: string | null
  paradaAtivaInicio: string | null
  segundosTotalParadoMs: number
}

export const sessaoService = {
  // Sem servidor, a medição nasce com um id local e a hora de agora, e entra na fila; tudo que
  // vier depois cita esse id, e o reenvio troca pelo id de verdade (ver fila.ts).
  abrir: (params: AbrirSessaoParams) => {
    const local = idLocal()
    const inicio = new Date()
    return gravarOuGuardar<SessaoDto>(
      {
        descricao: `medição iniciada ${inicio.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}`,
        metodo: 'post', caminho: '/sessoes', corpo: { ...params, inicio: inicio.toISOString() }, criaIdLocal: local,
      },
      () => ({
        id: local,
        maquinaLinhaId: params.maquinaLinhaId,
        usuarioId: '',
        inicio: inicio.toISOString(),
        fim: null,
        previsaoTermino: params.previsaoTermino,
        status: 'EmAndamento',
        tipoColeta: params.tipoColeta,
        velocidadeNominal: params.velocidadeNominal,
        sobreVelocidade: params.sobreVelocidade,
        camposSelecionados: params.campoMaquinaIds,
      }))
  },

  fechar: (sessaoId: string) =>
    gravarOuGuardar<void>({ descricao: 'medição encerrada', metodo: 'patch', caminho: `/sessoes/${sessaoId}/fechar` }, () => undefined),

  getById: (sessaoId: string) =>
    api.get<SessaoDto>(`/sessoes/${sessaoId}`),

  // Sem servidor, entram na fila (ver fila.ts): o estender devolve a sessão "como se" estendida.
  estender: (sessaoId: string, previsaoTermino: string) =>
    gravarOuGuardar<SessaoDto>(
      { descricao: 'previsão de término estendida', metodo: 'patch', caminho: `/sessoes/${sessaoId}/estender`, corpo: { previsaoTermino } },
      () => ({ id: sessaoId, previsaoTermino } as SessaoDto)),

  // Leva a hora de agora: se for pela fila, o fim da medição é o de verdade, não o do reenvio.
  finalizar: (sessaoId: string, producaoFinal: number, refugoFinal: number, extras: FinalizarExtra[]) =>
    gravarOuGuardar<void>(
      { descricao: 'medição finalizada', metodo: 'patch', caminho: `/sessoes/${sessaoId}/finalizar`, corpo: { producaoFinal, refugoFinal, extras, fim: new Date().toISOString() } },
      () => undefined),

  // Retorna null (não erro) se o usuário não tiver sessão ativa — trata o 404 como resultado normal
  getSessaoAtivaDoUsuario: async (): Promise<SessaoAtivaDto | null> => {
    try {
      return await api.get<SessaoAtivaDto>('/sessoes/ativa-do-usuario')
    } catch (e: unknown) {
      const mensagem = e instanceof Error ? e.message : ''
      if (mensagem.includes('404')) return null
      throw e
    }
  },
}