// Aviso de versão nova na barra do topo — só para Administrador e Desenvolvedor, que são quem
// pode atualizar. Fica quieto quando não há novidade, quando não há internet ou quando quem
// está logado é de outro nível.
//
// A comparação é com a versão DESTE computador (a ponte do aplicativo informa), não com a do
// servidor: uma estação pode estar numa versão diferente da dele.
import { useEffect, useState } from 'react'
import { useAuth } from '../../contexts/AuthContext'
import { atualizacaoService, versaoMaisNova, type AtualizacaoDto } from '../../services/atualizacaoService'
import { situacaoDesktop } from '../../utils/desktop'
import AtualizacaoModal from '../../modals/AtualizacaoModal'

export default function AvisoAtualizacao() {
  const { usuario } = useAuth()
  const podeAtualizar = usuario?.nivel === 'Administrador' || usuario?.nivel === 'Desenvolvedor'
  const [atualizacao, setAtualizacao] = useState<AtualizacaoDto | null>(null)
  const [aberto, setAberto] = useState(false)

  useEffect(() => {
    if (!podeAtualizar) return
    let ativo = true
    atualizacaoService.verificar()
      .then(dto => { if (ativo) setAtualizacao(dto) })
      // Sem internet, repositório fora do ar, sem permissão: o aviso simplesmente não aparece.
      .catch(() => { /* silêncio é o certo aqui */ })
    return () => { ativo = false }
  }, [podeAtualizar])

  if (!podeAtualizar || !atualizacao) return null

  const versaoLocal = situacaoDesktop()?.versao ?? atualizacao.versaoInstalada
  if (!atualizacao.url || !versaoMaisNova(atualizacao.versaoDisponivel, versaoLocal)) return null

  return (
    <>
      <button
        onClick={() => setAberto(true)}
        className="h-8 px-2.5 rounded-lg border border-accent-200 dark:border-accent-800 bg-accent-50 dark:bg-accent-950 text-accent-600 dark:text-accent-400 text-xs font-medium flex items-center gap-1.5 transition-colors hover:bg-accent-100 dark:hover:bg-accent-900"
        title={`Versão ${atualizacao.versaoDisponivel} disponível`}
      >
        <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
          <path d="M21 12a9 9 0 1 1-2.64-6.36"/><polyline points="21 3 21 9 15 9"/>
        </svg>
        Atualizar
      </button>

      <AtualizacaoModal
        open={aberto}
        atualizacao={atualizacao}
        versaoLocal={versaoLocal}
        onFechar={() => setAberto(false)}
      />
    </>
  )
}
