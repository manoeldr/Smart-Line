// Aba "Geral" da tela de Configurações — Administrador/Desenvolvedor. O que é deste computador
// e não cabe nas outras abas (atalho, versão) e os cadastros da instalação inteira (motivos de
// paradas planejadas). O que mexe no computador passa pela ponte do aplicativo (utils/desktop.ts)
// e só funciona dentro do programa instalado.
import { useEffect, useState } from 'react'
import { btnSecondary } from '../../styles/buttons'
import { cardPadded } from '../../styles/cards'
import { noDesktop, situacaoDesktop, pedirAoDesktop, ouvirDesktop } from '../../utils/desktop'
import { useVersaoDoSistema } from '../../hooks/useVersaoDoSistema'
import MotivosPlanejados from './MotivosPlanejados'

type Aviso = { ok: boolean; texto: string }

export default function AbaGeral() {
  const situacao = situacaoDesktop()
  // No programa, a versão deste computador; no navegador, a do servidor
  const versao = useVersaoDoSistema()
  const [criandoAtalho, setCriandoAtalho] = useState(false)
  const [avisoAtalho, setAvisoAtalho] = useState<Aviso | null>(null)

  useEffect(() => ouvirDesktop(resposta => {
    if (resposta.tipo === 'atalhoCriado') {
      setCriandoAtalho(false)
      setAvisoAtalho({ ok: !!resposta.ok, texto: resposta.mensagem ?? '' })
    }
  }), [])

  function criarAtalho() {
    setCriandoAtalho(true)
    setAvisoAtalho(null)
    pedirAoDesktop({ tipo: 'criarAtalho' })
  }

  return (
    <div className="grid grid-cols-2 gap-6 items-stretch">
      {/* ── Atalho (o pacote é uma pasta descompactada: o atalho é o jeito de achar o programa) ── */}
      <div className={`${cardPadded} h-full flex flex-col`}>
        <p className="text-sm font-medium text-texto mb-1">Atalho na área de trabalho</p>
        {!noDesktop() || !situacao ? (
          <p className="text-xs text-texto-3">
            O atalho é criado pelo Smart Line Scan instalado no computador. Abra o programa lá e volte nesta aba.
          </p>
        ) : (
          <>
            <p className="text-xs text-texto-3 mb-4">
              Cria um atalho "Smart Line Scan" na área de trabalho deste computador, apontando para o
              programa nesta pasta. Se já existir, é refeito.
            </p>
            {avisoAtalho && <Mensagem aviso={avisoAtalho} />}
            <button onClick={criarAtalho} disabled={criandoAtalho} className={`${btnSecondary} mt-1`}>
              {criandoAtalho ? 'Criando...' : 'Criar atalho'}
            </button>
          </>
        )}
      </div>

      {/* ── Versão ── */}
      <div className={`${cardPadded} h-full flex flex-col`}>
        <p className="text-sm font-medium text-texto mb-1">Versão</p>
        <p className="text-2xl font-medium text-texto mb-2">{versao ?? '—'}</p>
        <p className="text-xs text-texto-3">
          {situacao
            ? 'Versão do Smart Line Scan neste computador. Quando sair uma nova, o aviso aparece na barra do topo para Administrador e Desenvolvedor.'
            : 'Versão do servidor que está atendendo esta tela.'}
        </p>
      </div>

      {/* ── Motivos de paradas planejadas (lista da instalação) ── */}
      <div className={`${cardPadded} col-span-2`}>
        <MotivosPlanejados />
      </div>
    </div>
  )
}

function Mensagem({ aviso }: { aviso: Aviso }) {
  const cor = aviso.ok
    ? 'text-green-700 dark:text-green-400 bg-green-50 dark:bg-green-950'
    : 'text-red-600 dark:text-red-400 bg-red-50 dark:bg-red-950'
  return <p className={`text-[11px] px-3 py-2 mt-3 ${cor}`}>{aviso.texto}</p>
}
