// Aviso de versão nova, para Administrador e Desenvolvedor. Mostra a versão deste computador,
// a publicada, as notas da release e — o ponto importante — quantas máquinas estão medindo
// agora, porque atualizar o servidor interrompe a coleta delas por alguns segundos.
//
// Quem baixa e troca os arquivos é o aplicativo deste computador (ponte do WebView2): numa
// estação, a tela vem do servidor, então pela API atualizaríamos o servidor em vez dela.
import { useEffect, useState } from 'react'
import type { AtualizacaoDto } from '../services/atualizacaoService'
import { noDesktop, pedirAoDesktop, ouvirDesktop, situacaoDesktop } from '../utils/desktop'
import { btnPrimary, btnSecondary } from '../styles/buttons'
import { modalOverlay, modalPanel, modalHeader, modalTitle, modalSubtitle } from '../styles/modals'

interface Props {
  open: boolean
  atualizacao: AtualizacaoDto
  /** Versão deste computador (da ponte); sem aplicativo, a do servidor */
  versaoLocal: string
  onFechar: () => void
}

function tamanho(bytes: number | null): string {
  if (!bytes) return ''
  const mb = bytes / 1024 / 1024
  return ` · ${mb.toFixed(1).replace('.', ',')} MB`
}

export default function AtualizacaoModal({ open, atualizacao, versaoLocal, onFechar }: Props) {
  const [andamento, setAndamento] = useState<string | null>(null)
  const [erro, setErro] = useState<string | null>(null)

  useEffect(() => ouvirDesktop(resposta => {
    if (resposta.tipo === 'atualizacaoAndamento') { setAndamento(resposta.mensagem ?? null); setErro(null) }
    if (resposta.tipo === 'atualizacaoErro') { setAndamento(null); setErro(resposta.mensagem ?? 'Não foi possível atualizar.') }
  }), [])

  if (!open) return null

  const estacao = situacaoDesktop()?.modoCliente === true
  const emAndamento = andamento !== null

  function atualizar() {
    setErro(null)
    setAndamento('Começando...')
    pedirAoDesktop({ tipo: 'atualizar', url: atualizacao.url, versao: atualizacao.versaoDisponivel })
  }

  return (
    <div className={modalOverlay}>
      <div className={`${modalPanel} w-[520px] max-h-[80vh]`}>
        <div className={modalHeader}>
          <p className={modalTitle}>Atualização disponível</p>
          <p className={modalSubtitle}>
            Versão {atualizacao.versaoDisponivel}{tamanho(atualizacao.tamanhoBytes)} · você está na {versaoLocal}
          </p>
        </div>

        <div className="px-5 py-4 flex flex-col gap-3 overflow-y-auto">
          {atualizacao.notas && (
            <div>
              <p className="text-xs text-texto-2 mb-1">O que mudou</p>
              <pre className="text-xs text-texto whitespace-pre-wrap font-sans bg-superficie-2 p-3">{atualizacao.notas}</pre>
            </div>
          )}

          <div className="text-xs text-texto-2 flex flex-col gap-1.5">
            <p>
              O programa vai fechar e abrir de novo sozinho, em alguns segundos. Os dados desta
              instalação não são tocados: banco, fotos das paradas, licença e configuração ficam
              como estão.
            </p>
            {atualizacao.maquinasMedindo > 0 && !estacao && (
              <p className="text-amber-700 dark:text-amber-400">
                {atualizacao.maquinasMedindo === 1
                  ? 'Há 1 máquina medindo agora'
                  : `Há ${atualizacao.maquinasMedindo} máquinas medindo agora`}
                : a coleta fica parada enquanto o sistema reinicia, e esse tempo entra como
                sem comunicação. As medições continuam depois, sem perder o que já foi registrado.
              </p>
            )}
            {estacao && (
              <p>Esta é uma estação: atualizar aqui não mexe no servidor nem nas medições.</p>
            )}
          </div>

          {!noDesktop() && (
            <p className="text-xs text-amber-700 dark:text-amber-400">
              Esta tela está aberta num navegador. A atualização precisa ser feita no Smart Line
              Scan instalado no computador que você quer atualizar.
            </p>
          )}

          {andamento && <p className="text-xs text-accent-600 dark:text-accent-400">{andamento}</p>}
          {erro && <p className="text-xs text-red-500">{erro}</p>}
        </div>

        <div className="px-5 py-3 border-t border-borda flex justify-end gap-2">
          <button onClick={onFechar} disabled={emAndamento} className={btnSecondary}>
            {emAndamento ? 'Aguarde...' : 'Agora não'}
          </button>
          <button onClick={atualizar} disabled={!noDesktop() || emAndamento || !atualizacao.url} className={btnPrimary}>
            Atualizar agora
          </button>
        </div>
      </div>
    </div>
  )
}
