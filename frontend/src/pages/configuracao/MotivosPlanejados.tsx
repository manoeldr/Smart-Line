// Motivos de paradas planejadas (almoço, setup, troca de turno…), na aba Geral: uma lista só
// para a instalação, usada pelo "Pausar medição" de todas as máquinas. Aqui dá para acrescentar,
// trocar o texto e tirar da lista (as paradas já registradas continuam mostrando o nome).
import { useEffect, useState } from 'react'
import { configuracaoService, type MotivoPlanejadoDto } from '../../services/configuracaoService'
import { mensagemErro } from '../../services/api'
import ConfirmModal from '../../components/ConfirmModal'
import { btnIcon, btnIconDanger, btnPrimarySm, btnSecondarySm } from '../../styles/buttons'
import { inputBase } from '../../styles/inputs'
import Carregando from '../../components/Carregando'

const TAMANHO_MAXIMO = 28 // o que cabe numa linha da linha do tempo do relatório (mesmo limite do backend)

export default function MotivosPlanejados() {
  const [motivos, setMotivos] = useState<MotivoPlanejadoDto[] | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [novo, setNovo] = useState('')
  const [editando, setEditando] = useState<{ id: string; nome: string } | null>(null)
  const [removendo, setRemovendo] = useState<MotivoPlanejadoDto | null>(null)
  const [ocupado, setOcupado] = useState(false)

  useEffect(() => {
    let ativo = true
    configuracaoService.getMotivosPlanejados()
      .then(m => { if (ativo) setMotivos(m) })
      .catch(e => { if (ativo) setErro(mensagemErro(e, 'Não foi possível carregar os motivos.')) })
    return () => { ativo = false }
  }, [])

  async function executar(acao: () => Promise<void>) {
    setOcupado(true)
    setErro(null)
    try { await acao() }
    catch (e) { setErro(mensagemErro(e, 'Não foi possível salvar.')) }
    finally { setOcupado(false) }
  }

  const nomeNovo = novo.trim()
  const jaExiste = (nome: string, exceto?: string) =>
    (motivos ?? []).some(m => m.id !== exceto && m.nome.toLowerCase() === nome.toLowerCase())

  function adicionar() {
    if (!nomeNovo || jaExiste(nomeNovo)) return
    executar(async () => {
      const criado = await configuracaoService.criarMotivoPlanejado(nomeNovo)
      setMotivos(m => [...(m ?? []).filter(x => x.id !== criado.id), criado].sort((a, b) => a.nome.localeCompare(b.nome)))
      setNovo('')
    })
  }

  function salvarEdicao() {
    if (!editando) return
    const nome = editando.nome.trim()
    const atual = motivos?.find(m => m.id === editando.id)
    if (!nome || !atual) return
    if (nome === atual.nome || jaExiste(nome, editando.id)) { setEditando(null); return }
    executar(async () => {
      const salvo = await configuracaoService.renomearMotivoPlanejado(editando.id, nome)
      setMotivos(m => (m ?? []).map(x => x.id === salvo.id ? salvo : x).sort((a, b) => a.nome.localeCompare(b.nome)))
      setEditando(null)
    })
  }

  function confirmarRemocao() {
    const alvo = removendo
    setRemovendo(null)
    if (!alvo) return
    executar(async () => {
      await configuracaoService.removerMotivoPlanejado(alvo.id)
      setMotivos(m => (m ?? []).filter(x => x.id !== alvo.id))
    })
  }

  return (
    <div className="flex flex-col h-full">
      <p className="text-sm font-medium text-texto mb-1">Motivos de paradas planejadas</p>
      <p className="text-xs text-texto-3 mb-3">
        A lista que aparece ao pausar uma medição (almoço, setup, troca de turno…), igual para todas as máquinas.
        Tirar um motivo da lista não muda as paradas já registradas com ele.
      </p>

      {erro && <p className="text-[11px] text-red-600 dark:text-red-400 bg-red-50 dark:bg-red-950 px-3 py-2 mb-3">{erro}</p>}

      {/* Novo motivo */}
      <div className="flex gap-2 mb-3">
        <input
          value={novo}
          maxLength={TAMANHO_MAXIMO}
          onChange={e => setNovo(e.target.value)}
          onKeyDown={e => { if (e.key === 'Enter') adicionar() }}
          placeholder="Novo motivo (ex.: Almoço)"
          className={inputBase}
        />
        <button onClick={adicionar} disabled={ocupado || !nomeNovo || jaExiste(nomeNovo)} className={`${btnPrimarySm} flex-shrink-0`}>
          Adicionar
        </button>
      </div>
      {nomeNovo && jaExiste(nomeNovo) && <p className="text-[10px] text-amber-600 dark:text-amber-400 -mt-2 mb-2">Esse motivo já está na lista.</p>}

      {/* Lista */}
      {!motivos ? (
        !erro && <Carregando tamanho={16} />
      ) : motivos.length === 0 ? (
        <p className="text-xs text-texto-3">Nenhum motivo cadastrado ainda.</p>
      ) : (
        <ul className="border border-borda divide-y divide-borda max-h-64 overflow-y-auto">
          {motivos.map(m => (
            <li key={m.id} className="flex items-center gap-2 px-3 py-1.5 text-xs">
              {editando?.id === m.id ? (
                <>
                  <input
                    autoFocus
                    value={editando.nome}
                    maxLength={TAMANHO_MAXIMO}
                    onChange={e => setEditando({ id: m.id, nome: e.target.value })}
                    onKeyDown={e => { if (e.key === 'Enter') salvarEdicao(); if (e.key === 'Escape') setEditando(null) }}
                    className={inputBase}
                  />
                  <button onClick={salvarEdicao} disabled={ocupado || !editando.nome.trim()} className={`${btnPrimarySm} flex-shrink-0`}>Salvar</button>
                  <button onClick={() => setEditando(null)} disabled={ocupado} className={`${btnSecondarySm} flex-shrink-0`}>Cancelar</button>
                </>
              ) : (
                <>
                  <span className="flex-1 text-texto truncate">{m.nome}</span>
                  <button onClick={() => setEditando({ id: m.id, nome: m.nome })} disabled={ocupado} title="Editar o texto" className={btnIcon}>
                    <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7"/><path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z"/></svg>
                  </button>
                  <button onClick={() => setRemovendo(m)} disabled={ocupado} title="Tirar da lista" className={btnIconDanger}>
                    <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2"><polyline points="3 6 5 6 21 6"/><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"/><path d="M10 11v6"/><path d="M14 11v6"/></svg>
                  </button>
                </>
              )}
            </li>
          ))}
        </ul>
      )}

      <ConfirmModal
        open={removendo !== null}
        titulo="Tirar motivo da lista"
        mensagem={removendo ? `Tirar "${removendo.nome}" da lista de paradas planejadas? As paradas já registradas com ele não mudam.` : ''}
        onConfirmar={confirmarRemocao}
        onCancelar={() => setRemovendo(null)}
      />
    </div>
  )
}
