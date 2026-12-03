export type NivelUsuario = 'Administrador' | 'Auditor' | 'Cliente' | 'Desenvolvedor'
export type TipoColeta = 'Manual' | 'SemiAutomatico' | 'Automatico'
export type TipoParada = 'Interna' | 'Externa' | 'Planejada'
export type StatusSessao = 'EmAndamento' | 'Finalizada'
export type StatusMaquina = 'Rodando' | 'ParadaInterna' | 'ParadaExterna' | 'ParadaPlanejada' | 'SemSessao'

export interface Cliente {
  id: string
  nome: string
  estado: string | null
  ativo: boolean
}

export interface Usuario {
  id: string
  clienteId: string | null
  nome: string
  login: string
  nivel: NivelUsuario
  ativo: boolean
}

export interface Maquina {
  id: string
  nome: string
  fabricante: string | null
  descricao: string | null
  ativo: boolean
}

export interface MaquinaLinha {
  id: string
  linhaId: string
  maquinaId: string
  maquinaNome: string
  // Descrição da máquina do catálogo (a abreviação): rótulo curto no V-Graph
  maquinaDescricao?: string | null
  tipoColeta: TipoColeta
  velocidadeNominal: number
  sobreVelocidade: number
  critica: boolean
  medeProducao: boolean
  ordem: number
  ativo: boolean
  status: StatusMaquina
  oee: number | null
  sessaoAtiva: boolean
  sessaoAtivaId: string | null
  ultimaSessaoFim: string | null
  // Coleta automática (Semi Automático): preenchidos pela API do Overview quando se aplica
  acompanhamentoId?: string | null
  // Forma da sessão em andamento; com acompanhamentoId, diz se a coleta é do WISE ou do PLC
  tipoColetaSessao?: TipoColeta | null
  motivoParadaAtual?: string | null
  paradasSemMotivo?: number
  // IP do WISE 1 da coleta IoT em andamento (nulo sem coleta); todos os WISE em `enderecosIpWise`
  enderecoIpWise?: string | null
  enderecosIpWise?: string[] | null
  // Quantidade de WISE dedicados para a máquina (cadastro da máquina, 1 a 4)
  quantidadeWise?: number
  situacaoColeta?: 'Rodando' | 'Parada' | 'SemComunicacao' | 'AguardandoPrimeiraAmostra' | null
  // Coleta automática sem comunicação: há quantos minutos (a API calcula a cada atualização)
  semComunicacaoMinutos?: number | null
  wiseConectado?: boolean | null
  // Só com o filtro por data do Overview: a sessão daquele dia (nula se não houve)
  sessaoDia?: SessaoDoDia | null
  // Números da mesma sessão do OEE (em andamento, senão a última), zero quando nunca mediu
  producao: number
  refugo: number
  tempoRodandoMs: number
  tempoParadoMs: number
}

export interface SessaoDoDia {
  sessaoId: string
  inicio: string
  fim: string | null
  emAndamento: boolean
  producao: number
  refugo: number
  tempoRodandoMs: number
  tempoParadoMs: number
}

export interface Linha {
  id: string
  clienteId: string
  nome: string
  ativo: boolean
  maquinas: MaquinaLinha[]
}

export interface Sessao {
  id: string
  maquinaLinhaId: string
  usuarioId: string
  inicio: string
  fim: string | null
  status: StatusSessao
}

export interface OeeResultado {
  tempoTotalMs: number
  tempoPlanejadoMs: number
  tempoDisponivelMs: number
  tempoInternoMs: number
  tempoExternoMs: number
  tempoRodandoMs: number
  disponibilidade: number
  performance: number | null
  qualidade: number
  oee: number | null
  producao: number
  refugo: number
  numParadas: number
  numParadasInternas: number
  numParadasExternas: number
  numParadasPlanejadas: number
}