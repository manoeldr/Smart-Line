// Tabelas de PLC (Configurações → Tabelas de PLC): o DB e a lista dos dados que o Modo
// Automático lê de um tipo de máquina. Uma lista só: cada linha é um dado, com o texto que o
// usuário deu, onde ele está no DB e o que o sistema faz com ele ("usar como").
// Valem para o sistema inteiro; a medição em andamento guarda a própria cópia, então editar
// ou excluir uma tabela nunca mexe numa coleta que já começou. Rotas: api/configuracao/tabelas-plc.
import { api } from './api'

export type TipoDadoPlc = 'Bool' | 'Int' | 'DInt' | 'Word' | 'UDInt' | 'Real'

export type UsoPlc =
  | 'Rodando' | 'ParadaInterna' | 'ParadaExterna' | 'ParadaProgramada'
  | 'Producao' | 'Refugo' | 'VelocidadeAtual' | 'VelocidadeNominal' | 'CodigoFalha' | 'SoMostrar'

export interface LinhaTabelaPlc {
  texto: string
  // Só tem efeito nos campos extras ("Só mostrar"): desmarcado = escolhe-se ao iniciar a medição
  obrigatorio: boolean
  tipo: TipoDadoPlc
  // Byte dentro do DB
  endereco: number
  // Só para Bool: de 0 a 7
  bit: number | null
  // Nulo = ainda não definido; enquanto houver alguma assim, a tabela não inicia medição
  uso: UsoPlc | null
  // Só para sinal de situação lido de um número: o valor que o dado tem nessa situação
  valor: number | null
}

export interface TabelaPlcDto {
  id: string
  nome: string
  // Ao iniciar a medição vem preenchido com este número, ajustável
  numeroDb: number
  // Na ordem da tabela; entre os sinais de situação, a ordem é a prioridade
  linhas: LinhaTabelaPlc[]
  prontaParaMedir: boolean
}

export type SalvarTabelaPlc = Omit<TabelaPlcDto, 'id' | 'prontaParaMedir'>

export const TIPOS_DADO_PLC: TipoDadoPlc[] = ['Bool', 'Int', 'DInt', 'Word', 'UDInt', 'Real']

// As opções de "usar como", na ordem da tela, em dois grupos
export const USOS_PLC: { grupo: string; opcoes: { valor: UsoPlc; rotulo: string }[] }[] = [
  {
    grupo: 'Situação da máquina',
    opcoes: [
      { valor: 'Rodando', rotulo: 'Rodando' },
      { valor: 'ParadaInterna', rotulo: 'Parada interna' },
      { valor: 'ParadaExterna', rotulo: 'Parada externa' },
      { valor: 'ParadaProgramada', rotulo: 'Parada programada' },
    ],
  },
  {
    grupo: 'Dados',
    opcoes: [
      { valor: 'Producao', rotulo: 'Produção' },
      { valor: 'Refugo', rotulo: 'Refugo' },
      { valor: 'VelocidadeAtual', rotulo: 'Velocidade atual' },
      { valor: 'VelocidadeNominal', rotulo: 'Velocidade nominal' },
      { valor: 'CodigoFalha', rotulo: 'Código de falha' },
      { valor: 'SoMostrar', rotulo: 'Só mostrar' },
    ],
  },
]

const SITUACAO: (UsoPlc | null)[] = ['Rodando', 'ParadaInterna', 'ParadaExterna', 'ParadaProgramada']

/** Rodando ou algum tipo de parada. */
export const ehSituacao = (uso: UsoPlc | null) => SITUACAO.includes(uso)

// O mesmo limite do motivo de parada: o texto da linha de parada vira o motivo
export const TAMANHO_MAXIMO_TEXTO_LINHA = 28
export const TAMANHO_MAXIMO_NOME_TABELA = 100

export const tabelasPlcService = {
  listar: () => api.get<TabelaPlcDto[]>('/configuracao/tabelas-plc'),
  criar: (tabela: SalvarTabelaPlc) => api.post<TabelaPlcDto>('/configuracao/tabelas-plc', tabela),
  editar: (id: string, tabela: SalvarTabelaPlc) => api.put<TabelaPlcDto>(`/configuracao/tabelas-plc/${id}`, tabela),
  copiar: (id: string) => api.post<TabelaPlcDto>(`/configuracao/tabelas-plc/${id}/copiar`, {}),
  excluir: (id: string) => api.delete<void>(`/configuracao/tabelas-plc/${id}`),
}
