// Aba "Licença" da Área do Desenvolvedor: gera a chave de licença de um MAC (o mesmo cálculo do
// SmartLine.LicenseGenerator), para ativar o sistema no computador do cliente, e guarda o
// caderninho de instalações do suporte. Vale também no pacote instalado — o suporte ativa outra
// máquina do cliente ali mesmo; quem protege é o nível Desenvolvedor, cuja senha deriva do
// segredo da licença e do MAC do computador.
//
// Do caderninho só ficam gravados a identificação e o MAC: a chave e a senha são derivadas do
// MAC a cada listagem. Então nenhuma senha fica no banco, e a lista vale em qualquer instalação
// da Sanmartin (o segredo é o mesmo).
import { useEffect, useState } from 'react'
import {
  desenvolvedorService,
  type ChaveGeradaDto,
  type CodigoRecuperacaoDto,
  type InstalacaoRegistradaDto,
  type SituacaoLicencaDevDto,
} from '../../services/desenvolvedorService'
import { mensagemErro } from '../../services/api'
import { btnPrimarySm, btnSecondarySm, btnIcon, btnIconDanger } from '../../styles/buttons'
import { inputBase, label as labelClass } from '../../styles/inputs'
import { cardPadded } from '../../styles/cards'
import { table, tableHeadRow, tableHeadCell, tableBodyRow, tableBodyCell, tableActionsCell } from '../../styles/tables'
import ConfirmModal from '../../components/ConfirmModal'

function formatarMac(mac: string) {
  return mac.match(/.{1,2}/g)?.join('-') ?? mac
}

function limparMac(mac: string) {
  return mac.trim().toUpperCase().replace(/[^0-9A-F]/g, '')
}

export default function AbaLicenca() {
  const [situacao, setSituacao] = useState<SituacaoLicencaDevDto | null>(null)
  const [mac, setMac] = useState('')
  const [chave, setChave] = useState<ChaveGeradaDto | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [gerando, setGerando] = useState(false)
  // Chave do último valor copiado, para o "Copiado" aparecer só no botão certo
  const [copiado, setCopiado] = useState<string | null>(null)

  async function copiar(texto: string, qual: string) {
    try {
      await navigator.clipboard.writeText(texto)
      setCopiado(qual)
    } catch { /* sem área de transferência: o texto fica na tela para selecionar */ }
  }

  useEffect(() => {
    let ativo = true
    desenvolvedorService.licenca()
      .then(s => { if (ativo) setSituacao(s) })
      .catch(e => { if (ativo) setErro(mensagemErro(e, 'Não foi possível consultar a licença.')) })
    return () => { ativo = false }
  }, [])

  const macLimpo = limparMac(mac)
  const macValido = macLimpo.length === 12

  async function gerar() {
    setGerando(true)
    setErro(null)
    setCopiado(null)
    try {
      setChave(await desenvolvedorService.gerarChave(macLimpo))
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível gerar a chave.'))
    } finally {
      setGerando(false)
    }
  }

  // ── Código de recuperação de senha ("Esqueci minha senha" na tela de login do cliente) ──
  const [loginRecuperacao, setLoginRecuperacao] = useState('')
  const [codigo, setCodigo] = useState<CodigoRecuperacaoDto | null>(null)
  const [gerandoCodigo, setGerandoCodigo] = useState(false)

  async function gerarCodigo() {
    setGerandoCodigo(true)
    setErro(null)
    setCopiado(null)
    try {
      setCodigo(await desenvolvedorService.gerarCodigoRecuperacao(macLimpo, loginRecuperacao.trim()))
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível gerar o código.'))
    } finally {
      setGerandoCodigo(false)
    }
  }

  // ── Caderninho de instalações ──────────────────────────────────────────────
  const [instalacoes, setInstalacoes] = useState<InstalacaoRegistradaDto[]>([])
  const [erroLista, setErroLista] = useState<string | null>(null)
  const [busca, setBusca] = useState('')
  // Formulário aberto: 'nova' ou o id em edição
  const [editando, setEditando] = useState<string | null>(null)
  const [form, setForm] = useState({ identificacao: '', mac: '', observacoes: '' })
  const [salvando, setSalvando] = useState(false)
  const [removendo, setRemovendo] = useState<InstalacaoRegistradaDto | null>(null)

  // Recarrega depois de salvar ou remover (a primeira carga é o useEffect abaixo).
  async function carregarInstalacoes() {
    try {
      setInstalacoes(await desenvolvedorService.instalacoes())
    } catch (e) {
      setErroLista(mensagemErro(e, 'Não foi possível carregar as instalações.'))
    }
  }

  useEffect(() => {
    let ativo = true
    desenvolvedorService.instalacoes()
      .then(l => { if (ativo) setInstalacoes(l) })
      .catch(e => { if (ativo) setErroLista(mensagemErro(e, 'Não foi possível carregar as instalações.')) })
    return () => { ativo = false }
  }, [])

  function abrirNova(macInicial = '') {
    setEditando('nova')
    setForm({ identificacao: '', mac: macInicial, observacoes: '' })
    setErroLista(null)
  }

  function abrirEdicao(i: InstalacaoRegistradaDto) {
    setEditando(i.id)
    setForm({ identificacao: i.identificacao, mac: formatarMac(i.macAddress), observacoes: i.observacoes ?? '' })
    setErroLista(null)
  }

  function fecharForm() {
    setEditando(null)
    setErroLista(null)
  }

  async function salvar() {
    setSalvando(true)
    setErroLista(null)
    try {
      await desenvolvedorService.salvarInstalacao({
        id: editando === 'nova' ? undefined : editando ?? undefined,
        identificacao: form.identificacao,
        macAddress: limparMac(form.mac),
        observacoes: form.observacoes,
      })
      setEditando(null)
      await carregarInstalacoes()
    } catch (e) {
      setErroLista(mensagemErro(e, 'Não foi possível salvar a instalação.'))
    } finally {
      setSalvando(false)
    }
  }

  async function remover() {
    if (!removendo) return
    const alvo = removendo
    setRemovendo(null)
    try {
      await desenvolvedorService.removerInstalacao(alvo.id)
      await carregarInstalacoes()
    } catch (e) {
      setErroLista(mensagemErro(e, 'Não foi possível remover a instalação.'))
    }
  }

  const formMacValido = limparMac(form.mac).length === 12
  const termo = busca.trim().toLowerCase()
  const filtradas = termo
    ? instalacoes.filter(i =>
        i.identificacao.toLowerCase().includes(termo) ||
        i.macAddress.toLowerCase().includes(termo) ||
        formatarMac(i.macAddress).toLowerCase().includes(termo) ||
        (i.observacoes ?? '').toLowerCase().includes(termo))
    : instalacoes
  // O MAC que acabou de ser consultado já está registrado?
  const registradaDoMac = chave ? instalacoes.find(i => i.macAddress === chave.macAddress) : undefined

  return (
    <div className="grid grid-cols-2 gap-4 items-stretch">
      <div className="flex flex-col gap-4">
      <div className={`${cardPadded} flex flex-col gap-3 flex-1`}>
        <p className="text-xs font-medium text-texto">Gerar chave de licença</p>
        <p className="text-xs text-texto-2">
          Digite o MAC que aparece na tela de ativação do computador do cliente. A chave vale para aquele MAC;
          o sistema aceita se ele for de qualquer placa de rede física daquele computador.
        </p>
        <div className="flex items-end gap-2">
          <div className="flex-1">
            <label className={labelClass}>MAC address</label>
            <input
              className={`${inputBase} font-mono`}
              value={mac}
              onChange={e => { setMac(e.target.value); setChave(null); setCodigo(null); setCopiado(null) }}
              onKeyDown={e => { if (e.key === 'Enter' && macValido && !gerando) gerar() }}
              placeholder="00-11-22-33-44-AA"
              autoFocus
            />
          </div>
          <button onClick={gerar} disabled={!macValido || gerando} className={btnPrimarySm}>
            {gerando ? 'Gerando...' : 'Gerar chave'}
          </button>
        </div>
        {mac && !macValido && <p className="text-[10px] text-texto-3">O MAC tem 12 caracteres hexadecimais (com ou sem separadores).</p>}
        {erro && <p className="text-xs text-red-500">{erro}</p>}

        {chave && (
          <div className="bg-superficie-2 p-3 flex flex-col gap-2">
            <p className="text-[10px] text-texto-3">MAC {formatarMac(chave.macAddress)}</p>
            <div>
              <p className="text-[10px] text-texto-3">Chave de licença</p>
              <div className="flex items-center gap-3">
                <p className="font-mono text-base text-texto select-all">{chave.chave}</p>
                <button onClick={() => copiar(chave.chave, 'chave')} className={btnSecondarySm}>
                  {copiado === 'chave' ? 'Copiado' : 'Copiar'}
                </button>
              </div>
            </div>
            <div>
              <p className="text-[10px] text-texto-3">Senha do Desenvolvedor naquele computador (login "desenvolvedor")</p>
              <div className="flex items-center gap-3">
                <p className="font-mono text-base text-texto select-all">{chave.senhaDesenvolvedor}</p>
                <button onClick={() => copiar(chave.senhaDesenvolvedor, 'senha')} className={btnSecondarySm}>
                  {copiado === 'senha' ? 'Copiado' : 'Copiar'}
                </button>
              </div>
            </div>
            {registradaDoMac ? (
              <p className="text-[10px] text-texto-3">Já está na lista como "{registradaDoMac.identificacao}".</p>
            ) : (
              <button onClick={() => abrirNova(formatarMac(chave.macAddress))} className={`${btnSecondarySm} self-start`}>
                Guardar na lista
              </button>
            )}
          </div>
        )}

        {/* Senha esquecida: código do dia para o MAC acima e um login; o usuário digita em "Esqueci minha senha" */}
        <div className="border-t border-borda pt-3 flex flex-col gap-2">
          <p className="text-xs font-medium text-texto">Código de recuperação de senha</p>
          <p className="text-xs text-texto-2">
            Para quem esqueceu a senha num computador sem acesso a um Administrador: com o MAC acima e o login,
            gera o código de hoje. O usuário clica em "Esqueci minha senha" na tela de login, digita o código e a senha nova.
          </p>
          <div className="flex items-end gap-2">
            <div className="flex-1">
              <label className={labelClass}>Login do usuário</label>
              <input
                className={inputBase}
                value={loginRecuperacao}
                onChange={e => { setLoginRecuperacao(e.target.value); setCodigo(null) }}
                onKeyDown={e => { if (e.key === 'Enter' && macValido && loginRecuperacao.trim() && !gerandoCodigo) gerarCodigo() }}
                placeholder="ex.: joao.silva"
              />
            </div>
            <button onClick={gerarCodigo} disabled={!macValido || !loginRecuperacao.trim() || gerandoCodigo} className={btnPrimarySm}>
              {gerandoCodigo ? 'Gerando...' : 'Gerar código'}
            </button>
          </div>
          {codigo && (
            <div className="bg-superficie-2 p-3 flex flex-col gap-1">
              <p className="text-[10px] text-texto-3">
                Login "{codigo.login}" · MAC {formatarMac(codigo.macAddress)} · vale hoje ({new Date(codigo.validoEm + 'T00:00:00').toLocaleDateString('pt-BR')}) e até a virada de amanhã
              </p>
              <div className="flex items-center gap-3">
                <p className="font-mono text-base text-texto select-all">{codigo.codigo}</p>
                <button onClick={() => copiar(codigo.codigo, 'codigo')} className={btnSecondarySm}>
                  {copiado === 'codigo' ? 'Copiado' : 'Copiar'}
                </button>
              </div>
            </div>
          )}
        </div>
      </div>

      {situacao && (
        <div className={`${cardPadded} flex flex-col gap-2 flex-1`}>
          <p className="text-xs font-medium text-texto">Este computador</p>
          <p className="text-xs text-texto-2">
            Licença: <span className={situacao.licencaAtiva ? 'text-emerald-600 dark:text-emerald-400' : 'text-red-600 dark:text-red-400'}>
              {situacao.licencaAtiva ? 'ativa' : 'não ativada'}
            </span>
          </p>
          <p className="text-xs text-texto-2">
            Senha do Desenvolvedor aqui: <span className="font-mono text-texto select-all">{situacao.senhaDesenvolvedor}</span>
          </p>
          <div className="text-xs text-texto-2">
            Placas de rede físicas:
            <ul className="mt-1 flex flex-col gap-1">
              {situacao.macsFisicos.map(m => (
                <li key={m} className="flex items-center gap-2">
                  <span className="font-mono text-texto">{formatarMac(m)}</span>
                  {m === situacao.macPreferido && <span className="text-[10px] text-texto-3">(a tela de ativação mostra este)</span>}
                  <button onClick={() => { setMac(m); setChave(null) }} className="text-[10px] text-accent-600 dark:text-accent-400 hover:underline">usar</button>
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}
      </div>

      {/* ── Caderninho de instalações ──────────────────────────────────────── */}
      <div className={`${cardPadded} flex flex-col gap-3 h-full`}>
        <div className="flex items-center gap-3 flex-wrap">
          <p className="text-xs font-medium text-texto">Instalações</p>
          <span className="text-[10px] text-texto-3">
            {instalacoes.length === 0
              ? 'guarde aqui os computadores que você atende'
              : `${instalacoes.length} computador${instalacoes.length > 1 ? 'es' : ''}`}
          </span>
          <span className="flex-1" />
          {instalacoes.length > 4 && (
            <input
              className={`${inputBase} w-48`}
              value={busca}
              onChange={e => setBusca(e.target.value)}
              placeholder="Buscar por nome ou MAC"
            />
          )}
          {editando === null && (
            <button onClick={() => abrirNova()} className={btnPrimarySm}>Adicionar</button>
          )}
        </div>

        <p className="text-xs text-texto-2">
          Só o nome e o MAC ficam guardados: a chave e a senha são calculadas a partir do MAC toda
          vez que a lista abre. Perder este banco não perde senha nenhuma — basta ter os MACs.
        </p>

        {editando !== null && (
          <div className="bg-superficie-2 p-3 flex flex-col gap-3">
            <div className="flex items-end gap-2 flex-wrap">
              <div className="flex-1 min-w-48">
                <label className={labelClass}>Identificação</label>
                <input
                  className={inputBase}
                  value={form.identificacao}
                  onChange={e => setForm(f => ({ ...f, identificacao: e.target.value }))}
                  placeholder="Ex.: Cervejaria X — PC servidor"
                  autoFocus
                />
              </div>
              <div className="w-44">
                <label className={labelClass}>MAC address</label>
                <input
                  className={`${inputBase} font-mono`}
                  value={form.mac}
                  onChange={e => setForm(f => ({ ...f, mac: e.target.value }))}
                  placeholder="00-11-22-33-44-AA"
                />
              </div>
            </div>
            <div>
              <label className={labelClass}>Observações</label>
              <input
                className={inputBase}
                value={form.observacoes}
                onChange={e => setForm(f => ({ ...f, observacoes: e.target.value }))}
                placeholder="Ex.: estação do laboratório, instalado em 10/2026"
              />
            </div>
            <div className="flex items-center gap-2">
              <button onClick={salvar} disabled={!formMacValido || salvando} className={btnPrimarySm}>
                {salvando ? 'Salvando...' : 'Salvar'}
              </button>
              <button onClick={fecharForm} disabled={salvando} className={btnSecondarySm}>Cancelar</button>
              {!formMacValido && form.mac && (
                <span className="text-[10px] text-texto-3">O MAC tem 12 caracteres hexadecimais.</span>
              )}
            </div>
          </div>
        )}

        {erroLista && <p className="text-xs text-red-500">{erroLista}</p>}

        {instalacoes.length > 0 && (
          <div className="overflow-x-auto">
            <table className={table}>
              <thead>
                <tr className={tableHeadRow}>
                  <th className={tableHeadCell}>Identificação</th>
                  <th className={tableHeadCell}>MAC</th>
                  <th className={tableHeadCell}>Chave de licença</th>
                  <th className={tableHeadCell}>Senha do Desenvolvedor</th>
                  <th className={tableHeadCell} />
                </tr>
              </thead>
              <tbody>
                {filtradas.map(i => (
                  <tr key={i.id} className={tableBodyRow}>
                    <td className={tableBodyCell}>
                      <p className="text-texto">{i.identificacao}</p>
                      {i.observacoes && <p className="text-[10px] text-texto-3">{i.observacoes}</p>}
                    </td>
                    <td className={`${tableBodyCell} font-mono whitespace-nowrap`}>{formatarMac(i.macAddress)}</td>
                    <td className={tableBodyCell}>
                      <div className="flex items-center gap-2">
                        <span className="font-mono select-all whitespace-nowrap">{i.chave}</span>
                        <button onClick={() => copiar(i.chave, `${i.id}-chave`)} className="text-[10px] text-accent-600 dark:text-accent-400 hover:underline">
                          {copiado === `${i.id}-chave` ? 'copiado' : 'copiar'}
                        </button>
                      </div>
                    </td>
                    <td className={tableBodyCell}>
                      <div className="flex items-center gap-2">
                        <span className="font-mono select-all whitespace-nowrap">{i.senhaDesenvolvedor}</span>
                        <button onClick={() => copiar(i.senhaDesenvolvedor, `${i.id}-senha`)} className="text-[10px] text-accent-600 dark:text-accent-400 hover:underline">
                          {copiado === `${i.id}-senha` ? 'copiado' : 'copiar'}
                        </button>
                      </div>
                    </td>
                    <td className={tableActionsCell}>
                      <button onClick={() => abrirEdicao(i)} className={btnIcon} title="Editar">
                        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7"/><path d="M18.5 2.5a2.12 2.12 0 0 1 3 3L12 15l-4 1 1-4Z"/></svg>
                      </button>
                      <button onClick={() => setRemovendo(i)} className={btnIconDanger} title="Remover">
                        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6M14 11v6"/></svg>
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
            {filtradas.length === 0 && <p className="text-xs text-texto-3 mt-2">Nenhuma instalação com esse texto.</p>}
          </div>
        )}
      </div>

      <ConfirmModal
        open={removendo !== null}
        titulo="Remover instalação"
        mensagem={`Remover "${removendo?.identificacao}" da lista? A licença do computador não é afetada — só o registro aqui.`}
        onConfirmar={remover}
        onCancelar={() => setRemovendo(null)}
      />
    </div>
  )
}
