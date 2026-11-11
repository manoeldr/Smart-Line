// Aba "IoT" do modal da máquina (catálogo): quantidade de WISE dedicados para a máquina,
// textos das entradas do WISE e as regras padrão que dão o motivo das paradas (uma aba de
// regras por WISE quando há mais de um). Segue o "staged changes" do modal: nada vai
// para o banco até o Salvar do modal (que chama a função registrada em salvarRef).
// "Restaurar padrão" é a exceção: pede confirmação e grava na hora.
import { useEffect, useState, type RefObject } from 'react'
import { entradasWiseService, type EntradaWiseDto } from '../../services/entradasWiseService'
import { regrasClassificacaoService, type ConjuntoRegrasDto } from '../../services/regrasClassificacaoService'
import { maquinaService } from '../../services/maquinaService'
import { configuracaoService } from '../../services/configuracaoService'
import { mensagemErro } from '../../services/api'
import RegrasPorWise from '../../components/iot/RegrasPorWise'
import { paraEdicao, paraSalvar, validarRegras, type MotivoOpcao, type RegraEdit } from '../../components/iot/regrasEdicao'
import ConfirmModal from '../../components/ConfirmModal'
import BotaoAjudaWise from '../../components/iot/BotaoAjudaWise'
import { TAMANHO_MAXIMO_TEXTO, TEXTOS_PADRAO_WISE, type TextoEntrada } from '../../utils/entradasWise'
import { btnSecondarySm } from '../../styles/buttons'
import { inputBase, inputMdFull, label } from '../../styles/inputs'
import Carregando from '../../components/Carregando'

const QUANTIDADE_WISE_MAXIMA = 4

interface Props {
  maquinaId: string
  // O modal chama ao Salvar; a aba registra aqui a sua gravação
  salvarRef: RefObject<(() => Promise<void>) | null>
}

type Restaurar = 'entradas' | 'regras' | null

function textosDe(entradas: EntradaWiseDto[]): Record<string, TextoEntrada> {
  return Object.fromEntries(entradas.map(e => [e.canal, { nome: e.nome, ativo: e.textoAtivo, normal: e.textoNormal }]))
}

// Motivos da máquina + os das regras que não vierem na lista (inativos)
function motivosDe(ativos: { id: string; nome: string; tipo: string }[], conjunto: ConjuntoRegrasDto): MotivoOpcao[] {
  const lista: MotivoOpcao[] = ativos.filter(m => m.tipo !== 'Planejada').map(m => ({ ...m, ativo: true }))
  for (const r of conjunto.regras) {
    if (!lista.some(m => m.id === r.motivoParadaId)) {
      lista.push({ id: r.motivoParadaId, nome: r.motivo, tipo: r.tipo, ativo: r.motivoAtivo })
    }
  }
  return lista
}

export default function SemiAutomaticoMaquina({ maquinaId, salvarRef }: Props) {
  const [entradas, setEntradas] = useState<EntradaWiseDto[] | null>(null)
  const [textos, setTextos] = useState<Record<string, TextoEntrada>>({})
  const [regras, setRegras] = useState<RegraEdit[]>([])
  const [motivos, setMotivos] = useState<MotivoOpcao[]>([])
  const [erro, setErro] = useState<string | null>(null)

  // Quantidade de WISE dedicados para a máquina: a do banco e a escolhida (gravada no Salvar)
  const [quantidadeWiseNoBanco, setQuantidadeWiseNoBanco] = useState(1)
  const [quantidadeWise, setQuantidadeWise] = useState(1)

  const [textosAlterados, setTextosAlterados] = useState(false)
  const [regrasAlteradas, setRegrasAlteradas] = useState(false)
  const [restaurar, setRestaurar] = useState<Restaurar>(null)

  useEffect(() => {
    let ativo = true
    Promise.all([
      entradasWiseService.obter(maquinaId),
      regrasClassificacaoService.doCatalogo(maquinaId),
      maquinaService.getMotivosParada(maquinaId),
    ])
      .then(([e, r, m]) => {
        if (!ativo) return
        setEntradas(e)
        setTextos(textosDe(e))
        setRegras(paraEdicao(r.regras))
        setMotivos(motivosDe(m, r))
        setQuantidadeWiseNoBanco(r.quantidadeWise ?? 1)
        setQuantidadeWise(r.quantidadeWise ?? 1)
      })
      .catch(e => { if (ativo) setErro(mensagemErro(e, 'Erro ao carregar a configuração IoT.')) })
    return () => { ativo = false }
  }, [maquinaId])

  // Gravação chamada pelo Salvar do modal. Só manda o que mudou.
  useEffect(() => {
    salvarRef.current = async () => {
      // Ao diminuir a quantidade, as regras dos WISE que deixaram de existir saem junto
      const regrasValidas = regras.filter(r => r.numeroWise <= quantidadeWise)
      const quantidadeAlterada = quantidadeWise !== quantidadeWiseNoBanco
      const salvarRegras = regrasAlteradas || regrasValidas.length !== regras.length
      if (salvarRegras) {
        const problema = validarRegras(regrasValidas, quantidadeWise)
        if (problema) throw new Error(`IoT: ${problema}`)
      }
      if (quantidadeAlterada) {
        await configuracaoService.atualizarQuantidadeWise(maquinaId, quantidadeWise)
        setQuantidadeWiseNoBanco(quantidadeWise)
      }
      if (textosAlterados) {
        const problema = validarTextos(textos)
        if (problema) throw new Error(`IoT: ${problema}`)
        await entradasWiseService.salvar(maquinaId, Object.entries(textos).map(([canal, t]) => ({
          canal, nome: t.nome.trim(), textoAtivo: t.ativo?.trim() ?? null, textoNormal: t.normal?.trim() ?? null,
        })))
      }
      if (salvarRegras) {
        await regrasClassificacaoService.salvarDoCatalogo(maquinaId, paraSalvar(regrasValidas))
      }
    }
    return () => { salvarRef.current = null }
  })

  function alterarTexto(canal: string, mudanca: Partial<TextoEntrada>) {
    setTextos(t => ({ ...t, [canal]: { ...t[canal], ...mudanca } }))
    setTextosAlterados(true)
  }

  function alterarRegras(novas: RegraEdit[]) {
    setRegras(novas)
    setRegrasAlteradas(true)
  }

  async function confirmarRestaurar() {
    const alvo = restaurar
    setRestaurar(null)
    setErro(null)
    try {
      if (alvo === 'entradas') {
        const e = await entradasWiseService.restaurarPadrao(maquinaId)
        setEntradas(e)
        setTextos(textosDe(e))
        setTextosAlterados(false)
      } else if (alvo === 'regras') {
        const r = await regrasClassificacaoService.restaurarPadraoDoCatalogo(maquinaId)
        const m = await maquinaService.getMotivosParada(maquinaId)
        setRegras(paraEdicao(r.regras))
        setMotivos(motivosDe(m, r))
        setRegrasAlteradas(false)
      }
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível restaurar o padrão.'))
    }
  }

  if (erro && !entradas) return <p className="text-xs text-red-600 dark:text-red-400">{erro}</p>
  if (!entradas) return <Carregando tamanho={16} />

  return (
    <div className="flex flex-col gap-6">
      {erro && <p className="text-xs text-red-600 dark:text-red-400">{erro}</p>}

      {/* Quantos WISE a máquina usa: define as abas do Configurar medição e das regras */}
      <div className="max-w-xs">
        <label className={label}>Quantidade de WISE dedicados para a máquina</label>
        <select value={quantidadeWise} onChange={e => setQuantidadeWise(Number(e.target.value))} className={inputMdFull}>
          {Array.from({ length: QUANTIDADE_WISE_MAXIMA }, (_, i) => i + 1).map(n => (
            <option key={n} value={n}>{n}</option>
          ))}
        </select>
        <p className="text-[10px] text-texto-3 mt-1">
          Com mais de um, cada medição IoT pede um aparelho por WISE e a produção soma os contadores de todos.
          {quantidadeWise < quantidadeWiseNoBanco && ' Ao salvar, as regras dos WISE a mais são removidas.'}
        </p>
      </div>

      {/* Entradas do WISE */}
      <div>
        <div className="flex items-center justify-between mb-1">
          <p className="text-xs font-medium text-texto">Entradas do WISE</p>
          <div className="flex items-center gap-2">
            <BotaoAjudaWise entradas={Object.entries(textos).map(([canal, t]) => ({ canal, nome: t.nome }))} />
            <button onClick={() => setRestaurar('entradas')} className={btnSecondarySm}>Restaurar textos padrão</button>
          </div>
        </div>
        <p className="text-[10px] text-texto-3 mb-2">
          Como cada entrada aparece nas regras, no Validar entradas e no detalhe da máquina. Mudar o texto não muda o que é alarme em cada sensor.
        </p>
        <table className="w-full text-xs">
          <thead>
            <tr className="border-b border-borda text-left text-texto-3">
              <th className="py-1.5 pl-2 pr-2 font-medium w-20">Entrada</th>
              <th className="py-1.5 pr-2 font-medium">Nome</th>
              <th className="py-1.5 pr-2 font-medium">Quando ativo</th>
              <th className="py-1.5 font-medium">Quando normal</th>
            </tr>
          </thead>
          <tbody>
            {entradas.map(e => {
              const t = textos[e.canal]
              const sensor = e.tipo === 'Estado'
              return (
                <tr key={e.canal} className="border-b border-borda-suave even:bg-superficie-2">
                  <td className="py-1.5 pl-2 pr-2 text-texto-2 whitespace-nowrap">{e.canal} (DI{e.entrada})</td>
                  <td className="py-1.5 pr-2">
                    <input value={t.nome} maxLength={TAMANHO_MAXIMO_TEXTO} onChange={x => alterarTexto(e.canal, { nome: x.target.value })} className={inputBase} />
                  </td>
                  <td className="py-1.5 pr-2">
                    {sensor
                      ? <input value={t.ativo ?? ''} maxLength={TAMANHO_MAXIMO_TEXTO} onChange={x => alterarTexto(e.canal, { ativo: x.target.value })} className={inputBase} />
                      : <span className="text-[10px] text-texto-3">contador</span>}
                  </td>
                  <td className="py-1.5">
                    {sensor && <input value={t.normal ?? ''} maxLength={TAMANHO_MAXIMO_TEXTO} onChange={x => alterarTexto(e.canal, { normal: x.target.value })} className={inputBase} />}
                  </td>
                </tr>
              )
            })}
          </tbody>
        </table>
      </div>

      {/* Regras */}
      <div>
        <div className="flex items-center justify-between mb-1">
          <p className="text-xs font-medium text-texto">Regras de classificação (padrão desta máquina)</p>
          <button onClick={() => setRestaurar('regras')} className={btnSecondarySm}>Restaurar regras padrão</button>
        </div>
        <p className="text-[10px] text-texto-3 mb-2">
          Quando a máquina para, as regras são testadas de cima para baixo: a primeira com todas as condições verdadeiras dá o motivo.
          Sem nenhuma, a parada fica sem motivo (conta como interna). Vale para as coletas iniciadas depois de salvar; uma máquina da linha pode ter regras próprias.
        </p>
        <RegrasPorWise regras={regras} onChange={alterarRegras} motivos={motivos} textos={textos} quantidadeWise={quantidadeWise} />
        <p className="text-[10px] text-texto-3 mt-2">Motivos novos criados na aba Manual aparecem aqui depois de salvar a máquina.</p>
      </div>

      <ConfirmModal
        open={restaurar !== null}
        titulo={restaurar === 'entradas' ? 'Restaurar textos padrão' : 'Restaurar regras padrão'}
        mensagem={restaurar === 'entradas'
          ? 'Os textos das 8 entradas desta máquina voltam ao padrão agora. Continuar?'
          : 'As regras desta máquina voltam às 4 regras padrão agora (as alterações não salvas se perdem). Continuar?'}
        onConfirmar={confirmarRestaurar}
        onCancelar={() => setRestaurar(null)}
      />
    </div>
  )
}

function validarTextos(textos: Record<string, TextoEntrada>): string | null {
  for (const [canal, t] of Object.entries(textos)) {
    if (!t.nome.trim()) return `${canal}: informe o nome da entrada.`
    const sensor = TEXTOS_PADRAO_WISE[canal]?.ativo !== null
    if (sensor && (!t.ativo?.trim() || !t.normal?.trim())) return `${canal}: informe o texto de ativo e o de normal.`
  }
  return null
}
