// Barra do topo: como está a conexão com o servidor e o que está guardado esperando para ser
// enviado. Numa estação o status aparece o tempo inteiro (é a única coisa que ela não controla);
// no próprio servidor só aparece se houver algo na fila.
//
// Clicar abre a lista do que está aguardando — e é onde se resolve um item que o servidor
// recusou (tentar de novo ou descartar), já que a fila não envia nada fora de ordem.
import { useEffect, useRef, useState } from 'react'
import { useConexaoServidor } from '../../services/conexaoServidor'
import { useFila, tentarDeNovo, descartarDaFila } from '../../services/fila'
import { situacaoDesktop, pedirAoDesktop, ouvirDesktop } from '../../utils/desktop'
import { btnSecondarySm, btnDangerSm } from '../../styles/buttons'

function tempoDesde(ms: number): string {
  const segundos = Math.max(0, Math.round((Date.now() - ms) / 1000))
  if (segundos < 60) return `${segundos} s`
  if (segundos < 3600) return `${Math.floor(segundos / 60)} min`
  return `${Math.floor(segundos / 3600)} h ${Math.floor((segundos % 3600) / 60)} min`
}

export default function StatusServidor() {
  const conexao = useConexaoServidor()
  const fila = useFila()
  const estacao = situacaoDesktop()?.modoCliente === true
  const [aberto, setAberto] = useState(false)
  const [desconectando, setDesconectando] = useState<string | null>(null)
  const caixaRef = useRef<HTMLDivElement>(null)
  // Relógio só para o "há X min" andar
  const [, setTique] = useState(0)

  useEffect(() => {
    if (conexao.conectado !== false) return
    const id = setInterval(() => setTique(t => t + 1), 1000)
    return () => clearInterval(id)
  }, [conexao.conectado])

  useEffect(() => {
    if (!aberto) return
    function clique(e: MouseEvent) {
      if (caixaRef.current && !caixaRef.current.contains(e.target as Node)) setAberto(false)
    }
    document.addEventListener('mousedown', clique)
    return () => document.removeEventListener('mousedown', clique)
  }, [aberto])

  // Resposta do aplicativo ao pedido de voltar ao modo local (ele reinicia em seguida)
  useEffect(() => ouvirDesktop(resposta => {
    if (resposta.tipo === 'servidorSalvo') setDesconectando(String(resposta.mensagem ?? ''))
  }), [])

  function desconectar() {
    setDesconectando('Voltando ao modo local...')
    pedirAoDesktop({ tipo: 'salvarServidor', modo: 'servidor', endereco: '' })
  }

  const semConexao = conexao.conectado === false
  const comErro = fila.some(i => i.erro)
  const pendentes = fila.length

  // No servidor, sem nada na fila, não há o que mostrar.
  if (!estacao && pendentes === 0) return null

  const cor = semConexao || comErro
    ? 'bg-red-500'
    : pendentes > 0
      ? 'bg-amber-500'
      : conexao.conectado
        ? 'bg-green-600'
        : 'bg-texto-4'

  const texto = semConexao
    ? `Sem conexão com o servidor${conexao.semConexaoDesde ? ` há ${tempoDesde(conexao.semConexaoDesde)}` : ''}`
    : conexao.conectado
      ? 'Servidor conectado'
      : 'Verificando o servidor...'

  return (
    <div ref={caixaRef} className="relative">
      <button
        onClick={() => setAberto(a => !a)}
        className="h-8 px-2.5 rounded-lg border border-borda-forte flex items-center gap-2 text-xs text-texto-2 hover:bg-superficie-2 transition-colors"
        title="Conexão com o servidor"
      >
        <span className={`w-2 h-2 rounded-full ${cor}`} />
        {estacao && <span>{texto}</span>}
        {pendentes > 0 && (
          <span className={comErro ? 'text-red-600 dark:text-red-400' : 'text-amber-700 dark:text-amber-400'}>
            {estacao && '· '}{pendentes === 1 ? '1 registro aguardando' : `${pendentes} registros aguardando`}
          </span>
        )}
      </button>

      {aberto && (
        <div className="absolute right-0 top-10 z-40 w-80 bg-superficie border border-borda shadow-lg p-3 flex flex-col gap-2">
          <p className="text-xs font-medium text-texto">{texto}</p>
          {estacao && (
            <div className="flex flex-col gap-1.5 border-b border-borda-suave pb-2">
              <p className="text-xs text-texto-3">
                Este computador está conectado ao servidor {situacaoDesktop()?.endereco}. Para trabalhar sem ele, volte ao modo local:
                a tela troca para os dados deste computador, sem fechar o programa. Uma medição em andamento continua guardada
                no servidor, e o que ficou aguardando aqui vai quando você se conectar a ele de novo.
              </p>
              {desconectando
                ? <p className="text-xs text-texto-2">{desconectando}</p>
                : <button onClick={desconectar} className={`${btnDangerSm} self-start !border-red-500 dark:!border-red-500`}>Desconectar-se do servidor</button>}
            </div>
          )}
          {pendentes === 0 ? (
            <p className="text-xs text-texto-3">Nada aguardando envio.</p>
          ) : (
            <>
              <p className="text-xs text-texto-3">
                Gravações feitas sem servidor ficam guardadas neste computador e vão sozinhas quando ele voltar, na ordem.
              </p>
              <ul className="flex flex-col gap-1 max-h-56 overflow-y-auto">
                {fila.map(item => (
                  <li key={item.id} className="text-xs border-b border-borda-suave pb-1 last:border-0">
                    <div className="flex items-baseline justify-between gap-2">
                      <span className="text-texto">{item.descricao}</span>
                      <span className="text-texto-3 whitespace-nowrap">{new Date(item.criadoEm).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}</span>
                    </div>
                    {item.erro && (
                      <div className="mt-1 flex flex-col gap-1">
                        <p className="text-red-600 dark:text-red-400">O servidor recusou: {item.erro}</p>
                        <div className="flex gap-2">
                          <button onClick={tentarDeNovo} className={btnSecondarySm}>Tentar de novo</button>
                          <button onClick={() => descartarDaFila(item.id)} className={btnDangerSm}>Descartar</button>
                        </div>
                      </div>
                    )}
                  </li>
                ))}
              </ul>
            </>
          )}
        </div>
      )}
    </div>
  )
}
