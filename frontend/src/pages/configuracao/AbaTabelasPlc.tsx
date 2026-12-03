// Configurações → Tabelas de PLC: o cadastro das tabelas que o Modo Automático usa para ler
// um PLC. Quantas forem precisas, criadas do zero ou copiando uma existente (o sistema já vem
// com a da Sanmartin). Excluir é sempre permitido e pede confirmação: a medição em andamento
// guarda a própria cópia. Só Administrador e Desenvolvedor.
import { useEffect, useState } from 'react'
import { tabelasPlcService, ehSituacao, type TabelaPlcDto } from '../../services/tabelasPlcService'
import { mensagemErro } from '../../services/api'
import { useParametroUrl } from '../../hooks/useParametroUrl'
import TabelaPlcModal from '../../modals/TabelaPlcModal'
import ConfirmModal from '../../components/ConfirmModal'
import Carregando from '../../components/Carregando'
import { btnPrimary, btnSecondarySm, btnDangerSm } from '../../styles/buttons'
import { cardPadded } from '../../styles/cards'
import { table, tableHeadRow, tableHeadCell, tableBodyRow, tableBodyCell, tableBodyCellMuted, tableActionsCell } from '../../styles/tables'

// Valor de ?tabela= para o modal de tabela nova (as existentes vão pelo id)
const NOVA = 'nova'

export default function AbaTabelasPlc() {
  const [tabelas, setTabelas] = useState<TabelaPlcDto[]>([])
  const [carregado, setCarregado] = useState(false)
  const [erro, setErro] = useState<string | null>(null)
  const [erroAcao, setErroAcao] = useState<string | null>(null)
  const [recarregar, setRecarregar] = useState(0)

  // O que está aberto fica na URL, para o F5 voltar igual
  const [tabelaUrl, setTabelaUrl] = useParametroUrl('tabela')
  const [excluirId, setExcluirId] = useParametroUrl('excluir')

  useEffect(() => {
    let ativo = true
    async function carregar() {
      try {
        const lista = await tabelasPlcService.listar()
        if (!ativo) return
        setTabelas(lista)
        setErro(null)
        setCarregado(true)
      } catch (e) {
        if (ativo) setErro(mensagemErro(e, 'Não foi possível carregar as tabelas de PLC.'))
      }
    }
    carregar()
    return () => { ativo = false }
  }, [recarregar])

  const emEdicao = tabelas.find(t => t.id === tabelaUrl) ?? null
  const paraExcluir = tabelas.find(t => t.id === excluirId) ?? null

  async function copiar(tabela: TabelaPlcDto) {
    setErroAcao(null)
    try {
      const copia = await tabelasPlcService.copiar(tabela.id)
      setRecarregar(n => n + 1)
      // Já abre a cópia: copiar é o começo de "ajustar a partir desta"
      setTabelaUrl(copia.id)
    } catch (e) {
      setErroAcao(mensagemErro(e, 'Não foi possível copiar a tabela.'))
    }
  }

  async function excluir(tabela: TabelaPlcDto) {
    setExcluirId(null)
    setErroAcao(null)
    try {
      await tabelasPlcService.excluir(tabela.id)
      setRecarregar(n => n + 1)
    } catch (e) {
      setErroAcao(mensagemErro(e, 'Não foi possível excluir a tabela.'))
    }
  }

  if (erro && !carregado) {
    return <div className="text-xs text-red-600 dark:text-red-400">{erro}</div>
  }
  if (!carregado) {
    return <div className="flex justify-center py-12"><Carregando /></div>
  }

  return (
    <div className="flex flex-col gap-4">
      <div className={cardPadded}>
        <div className="flex items-start justify-between gap-4 mb-3">
          <div>
            <p className="text-sm font-medium text-texto">Tabelas de PLC</p>
            <p className="text-xs text-texto-3 mt-0.5">
              O que o Modo Automático lê de cada tipo de máquina: o DB e a lista dos dados (texto, tipo e endereço de cada um).
              Ao iniciar a medição escolhe-se a tabela. Para um PLC diferente, copie uma tabela e ajuste.
            </p>
          </div>
          <button onClick={() => setTabelaUrl(NOVA)} className={`${btnPrimary} flex-shrink-0`}>Nova tabela</button>
        </div>

        {erroAcao && (
          <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400 mb-3">
            {erroAcao}
          </div>
        )}

        {tabelas.length === 0 ? (
          <p className="text-xs text-texto-3 py-2">Nenhuma tabela cadastrada.</p>
        ) : (
          <table className={table}>
            <thead>
              <tr className={tableHeadRow}>
                <th className={tableHeadCell}>Nome</th>
                <th className={tableHeadCell}>DB</th>
                <th className={tableHeadCell}>Linhas</th>
                <th className={tableHeadCell}>Situação</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {tabelas.map(t => {
                const emBranco = t.linhas.filter(l => l.uso === null).length
                const situacoes = t.linhas.filter(l => ehSituacao(l.uso)).length
                const extras = t.linhas.filter(l => l.uso === 'SoMostrar').length
                return (
                  <tr key={t.id} className={tableBodyRow}>
                    <td className={`${tableBodyCell} font-medium`}>{t.nome}</td>
                    <td className={tableBodyCellMuted}>{t.numeroDb}</td>
                    <td className={tableBodyCellMuted}>
                      {t.linhas.length} · {situacoes} de situação{extras > 0 ? ` · ${extras} ${extras === 1 ? 'campo extra' : 'campos extras'}` : ''}
                    </td>
                    <td className={tableBodyCell}>
                      {t.prontaParaMedir
                        ? <span className="text-green-700 dark:text-green-400">Pronta para medir</span>
                        : <span className="text-amber-700 dark:text-amber-300">{emBranco} {emBranco === 1 ? 'linha' : 'linhas'} sem "usar como"</span>}
                    </td>
                    <td className={tableActionsCell}>
                      <button onClick={() => setTabelaUrl(t.id)} className={btnSecondarySm}>Editar</button>
                      <button onClick={() => copiar(t)} className={btnSecondarySm}>Copiar</button>
                      <button onClick={() => setExcluirId(t.id)} className={btnDangerSm}>Excluir</button>
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        )}
      </div>

      {(tabelaUrl === NOVA || emEdicao) && (
        <TabelaPlcModal
          // Trocar de tabela (ex.: abrir a cópia recém-criada) recria o formulário
          key={emEdicao?.id ?? NOVA}
          tabela={emEdicao}
          onFechar={() => setTabelaUrl(null)}
          onSalva={() => {
            setTabelaUrl(null)
            setRecarregar(n => n + 1)
          }}
        />
      )}

      <ConfirmModal
        open={paraExcluir !== null}
        titulo="Excluir tabela de PLC"
        mensagem={paraExcluir
          ? `Excluir a tabela "${paraExcluir.nome}"? As medições em andamento e o histórico não são afetados: cada medição guarda a própria cópia.`
          : ''}
        onConfirmar={() => paraExcluir && excluir(paraExcluir)}
        onCancelar={() => setExcluirId(null)}
      />
    </div>
  )
}
