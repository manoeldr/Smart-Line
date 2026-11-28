// Adicionar ou editar uma câmera do sistema de visão (Configurações → Integrações): o código
// que a identifica nas leituras, onde ela está (linha e depois de qual máquina — a câmera
// fica num trecho de transporte) e, para ver a imagem e zerar, o endereço e a chave do
// sistema de visão. A chave nunca volta da API: na edição, em branco mantém a que está.
import { useState } from 'react'
import { integracoesService, type EquipamentoVisaoDto } from '../services/visaoService'
import { mensagemErro } from '../services/api'
import { btnPrimary, btnSecondarySm } from '../styles/buttons'
import { inputMdFull, label } from '../styles/inputs'
import { modalOverlayNested, modalPanel, modalHeader, modalTitle, modalSubtitle, modalBody, modalFooter } from '../styles/modals'

// Uma linha de qualquer cliente, com as máquinas na ordem da linha.
export interface LinhaParaCamera {
  id: string
  nome: string
  cliente: string
  maquinas: { id: string; nome: string }[]
}

interface Props {
  // Nulo = adicionar
  equipamento: EquipamentoVisaoDto | null
  linhas: LinhaParaCamera[]
  onFechar: () => void
  onSalvo: () => void
}

const CODIGO_VALIDO = /^[A-Za-z0-9_-]{1,40}$/

export default function EquipamentoVisaoModal({ equipamento, linhas, onFechar, onSalvo }: Props) {
  const [codigo, setCodigo] = useState(equipamento?.codigo ?? '')
  const [nome, setNome] = useState(equipamento?.nome ?? '')
  const [linhaId, setLinhaId] = useState(equipamento?.linhaId ?? '')
  const [depoisDe, setDepoisDe] = useState(equipamento?.depoisDaMaquinaLinhaId ?? '')
  const [endereco, setEndereco] = useState(equipamento?.enderecoSistema ?? '')
  const [chave, setChave] = useState('')
  const [removerChave, setRemoverChave] = useState(false)
  const [salvando, setSalvando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  const linha = linhas.find(l => l.id === linhaId) ?? null
  const temChave = equipamento?.temChaveSistema === true

  function trocarLinha(id: string) {
    setLinhaId(id)
    // A máquina de referência é da linha: trocar a linha volta a posição para o início
    setDepoisDe('')
  }

  async function salvar() {
    setSalvando(true)
    setErro(null)
    try {
      const dados = {
        codigo: codigo.trim(),
        nome: nome.trim() || null,
        linhaId: linhaId || null,
        depoisDaMaquinaLinhaId: depoisDe || null,
        enderecoSistema: endereco.trim() || null,
        // Editando: em branco mantém a chave que está (nulo); "remover" manda vazio
        chaveSistema: removerChave ? '' : (chave.trim() || null),
      }
      if (equipamento) await integracoesService.editarEquipamento(equipamento.id, dados)
      else await integracoesService.adicionarEquipamento(dados)
      onSalvo()
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível salvar a câmera.'))
    } finally {
      setSalvando(false)
    }
  }

  return (
    <div className={modalOverlayNested}>
      <div className={`${modalPanel} w-[480px] max-h-[92vh]`}>
        <div className={modalHeader}>
          <p className={modalTitle}>{equipamento ? 'Editar câmera' : 'Adicionar câmera'}</p>
          <p className={modalSubtitle}>
            {equipamento ? equipamento.codigo : 'Uma câmera do sistema de visão, num trecho de transporte da linha'}
          </p>
        </div>

        <div className={modalBody}>
          {erro && (
            <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">
              {erro}
            </div>
          )}

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className={label}>Código</label>
              <input value={codigo} onChange={e => setCodigo(e.target.value.toUpperCase())} maxLength={40} placeholder="ex.: VISAO-01" className={inputMdFull} />
              <p className="text-[10px] text-texto-3 mt-1">O mesmo que o sistema de visão envia em "equipamento".</p>
            </div>
            <div>
              <label className={label}>Nome (opcional)</label>
              <input value={nome} onChange={e => setNome(e.target.value)} maxLength={60} placeholder="ex.: Saída da enchedora" className={inputMdFull} />
            </div>
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className={label}>Linha</label>
              <select value={linhaId} onChange={e => trocarLinha(e.target.value)} className={inputMdFull}>
                <option value="">Nenhuma (não aparece em Visão)</option>
                {linhas.map(l => <option key={l.id} value={l.id}>{l.cliente} · {l.nome}</option>)}
              </select>
            </div>
            <div>
              <label className={label}>Posição na linha</label>
              <select value={depoisDe} onChange={e => setDepoisDe(e.target.value)} disabled={!linha} className={inputMdFull}>
                <option value="">Início da linha</option>
                {linha?.maquinas.map(m => <option key={m.id} value={m.id}>Depois da {m.nome}</option>)}
              </select>
            </div>
          </div>

          <div>
            <label className={label}>Endereço do sistema de visão (opcional)</label>
            <input value={endereco} onChange={e => setEndereco(e.target.value)} maxLength={200} placeholder="ex.: http://192.168.10.50:8080" className={inputMdFull} />
            <p className="text-[10px] text-texto-3 mt-1">Sem ele a câmera só envia os contadores: não há imagem nem o botão Zerar.</p>
          </div>

          <div>
            <label className={label}>Chave do sistema de visão (opcional)</label>
            <input
              type="password"
              autoComplete="new-password"
              value={chave}
              onChange={e => setChave(e.target.value)}
              disabled={removerChave}
              maxLength={200}
              placeholder={temChave ? 'Em branco mantém a chave cadastrada' : 'Fornecida por quem cuida do sistema de visão'}
              className={inputMdFull}
            />
            {temChave && (
              <label className="flex items-center gap-2 text-[10px] text-texto-2 mt-1.5 cursor-pointer">
                <input type="checkbox" checked={removerChave} onChange={e => setRemoverChave(e.target.checked)} className="accent-accent-600" />
                Remover a chave cadastrada
              </label>
            )}
          </div>
        </div>

        <div className={modalFooter}>
          <button onClick={onFechar} disabled={salvando} className={btnSecondarySm}>Cancelar</button>
          <button onClick={salvar} disabled={salvando || !CODIGO_VALIDO.test(codigo.trim())} className={btnPrimary}>
            {salvando ? 'Salvando...' : 'Salvar'}
          </button>
        </div>
      </div>
    </div>
  )
}
