// Painel de fábrica — a tela que abre no navegador de qualquer computador da rede digitando o
// endereço do servidor, sem login (pensada para ficar numa TV no corredor). Mostra as linhas
// **em medição** com a situação de agora e os indicadores do dia, e não leva a nenhuma outra
// tela: quem precisa de histórico entra no sistema pelo link "Entrar", no canto.
//
// Atualiza sozinha a cada 30 s, como o Overview, e também quando a aba volta a ficar visível
// (uma TV que dormiu não fica mostrando número velho).
import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import Logo from '../../components/Logo'
import { painelService, type Painel, type PainelLinha, type PainelMaquina, type SituacaoPainel } from '../../services/painelService'

const INTERVALO_MS = 30_000

const situacaoTexto: Record<SituacaoPainel, string> = {
  Rodando: 'Rodando',
  ParadaInterna: 'Parada interna',
  ParadaExterna: 'Parada externa',
  ParadaPlanejada: 'Parada planejada',
  SemComunicacao: 'Sem comunicação',
  SemSessao: 'Sem medição',
}

// Cor da faixa de cada máquina — as mesmas cores de situação do Overview, para quem olha de longe.
const situacaoCor: Record<SituacaoPainel, string> = {
  Rodando: 'bg-green-600',
  ParadaInterna: 'bg-red-500',
  ParadaExterna: 'bg-yellow-400',
  ParadaPlanejada: 'bg-orange-500',
  SemComunicacao: 'bg-amber-500',
  SemSessao: 'bg-texto-4',
}

const situacaoTextoCor: Record<SituacaoPainel, string> = {
  Rodando: 'text-green-700 dark:text-green-400',
  ParadaInterna: 'text-red-600 dark:text-red-400',
  ParadaExterna: 'text-yellow-700 dark:text-yellow-400',
  ParadaPlanejada: 'text-orange-700 dark:text-orange-400',
  SemComunicacao: 'text-amber-700 dark:text-amber-400',
  SemSessao: 'text-texto-3',
}

function porcento(valor: number | null | undefined): string {
  return valor == null ? '—' : `${valor.toFixed(1).replace('.', ',')} %`
}

function numero(valor: number): string {
  return valor.toLocaleString('pt-BR')
}

function duracao(ms: number): string {
  const minutos = Math.floor(ms / 60000)
  return minutos < 60 ? `${minutos} min` : `${Math.floor(minutos / 60)}h ${minutos % 60}m`
}

function relogio(iso: string | null): string {
  if (!iso) return '—'
  return new Date(iso).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

export default function PainelFabrica() {
  const [painel, setPainel] = useState<Painel | null>(null)
  const [erro, setErro] = useState(false)
  const [carregando, setCarregando] = useState(true)

  useEffect(() => {
    let ativo = true

    function carregar() {
      painelService.obter()
        .then(p => { if (ativo) { setPainel(p); setErro(false) } })
        // Servidor fora do ar ou rede caiu: mantém na tela o que já estava, com o aviso embaixo.
        .catch(() => { if (ativo) setErro(true) })
        .finally(() => { if (ativo) setCarregando(false) })
    }

    carregar()
    const id = setInterval(carregar, INTERVALO_MS)
    function aoVoltar() {
      if (document.visibilityState === 'visible') carregar()
    }
    document.addEventListener('visibilitychange', aoVoltar)

    return () => {
      ativo = false
      clearInterval(id)
      document.removeEventListener('visibilitychange', aoVoltar)
    }
  }, [])

  const clientes = painel?.clientes ?? []
  const umCliente = clientes.length === 1

  return (
    <div className="min-h-screen bg-fundo flex flex-col">

      <header className="flex items-center gap-4 px-6 py-4 border-b border-borda bg-superficie">
        <Logo tamanho={36} />
        <div className="flex-1 min-w-0">
          <p className="text-lg font-medium text-texto leading-tight">Painel de produção</p>
          <p className="text-sm text-texto-3 truncate">
            {umCliente ? clientes[0].nome : 'Smart Line Scan'}
          </p>
        </div>
        <p className="text-2xl font-medium text-texto tabular-nums">{relogio(painel?.atualizadoEm ?? null)}</p>
      </header>

      <main className="flex-1 p-6 flex flex-col gap-6">
        {carregando && <p className="text-sm text-texto-3">Carregando...</p>}

        {!carregando && clientes.length === 0 && (
          <div className="flex-1 flex items-center justify-center">
            <p className="text-xl text-texto-3">Nenhuma medição em andamento</p>
          </div>
        )}

        {clientes.map(cliente => (
          <section key={cliente.id} className="flex flex-col gap-4">
            {!umCliente && <h2 className="text-base font-medium text-texto-2">{cliente.nome}</h2>}
            {cliente.linhas.map(linha => <CardLinha key={linha.id} linha={linha} />)}
          </section>
        ))}
      </main>

      <footer className="flex items-center gap-4 px-6 py-3 border-t border-borda bg-superficie text-xs text-texto-3">
        <span>
          {erro
            ? 'Sem conexão com o servidor — tentando de novo.'
            : `Atualiza sozinho a cada ${INTERVALO_MS / 1000} s.`}
        </span>
        <span className="flex-1" />
        <Link to="/login" className="underline hover:text-texto-2">Entrar</Link>
      </footer>
    </div>
  )
}

function CardLinha({ linha }: { linha: PainelLinha }) {
  return (
    <div className="bg-superficie border border-borda">
      <div className="px-4 py-3 bg-superficie-2 border-b border-borda flex items-center gap-3 flex-wrap">
        <p className="text-base font-medium text-texto">{linha.nome}</p>
        {linha.maquinaReferencia && (
          <span className="text-xs text-texto-3">indicadores pela {linha.maquinaReferencia}</span>
        )}
      </div>

      <div className="grid grid-cols-2 sm:grid-cols-4 lg:grid-cols-7 gap-px bg-borda">
        <Indicador titulo="OEE" valor={porcento(linha.oee)} destaque />
        <Indicador titulo="Disponibilidade" valor={porcento(linha.disponibilidade)} />
        <Indicador titulo="Eficiência" valor={porcento(linha.performance)} />
        <Indicador titulo="Qualidade" valor={porcento(linha.qualidade)} />
        <Indicador titulo="Produção" valor={numero(linha.producao)} />
        <Indicador titulo="Refugo" valor={numero(linha.refugo)} />
        <Indicador titulo="Tempo parado" valor={`${duracao(linha.tempoParadoMs)} · ${linha.numParadas}`} />
      </div>

      <div className="p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-3">
        {linha.maquinas.map(maquina => <CardMaquina key={maquina.id} maquina={maquina} />)}
      </div>
    </div>
  )
}

function Indicador({ titulo, valor, destaque = false }: { titulo: string; valor: string; destaque?: boolean }) {
  return (
    <div className="bg-superficie px-3 py-3 text-center">
      <p className={`tabular-nums text-texto ${destaque ? 'text-2xl font-medium' : 'text-xl'}`}>{valor}</p>
      <p className="text-[11px] text-texto-3 mt-0.5">{titulo}</p>
    </div>
  )
}

function CardMaquina({ maquina }: { maquina: PainelMaquina }) {
  const semComunicacao = maquina.situacao === 'SemComunicacao'
  const minutos = maquina.semComunicacaoMinutos

  return (
    <div className="flex border border-borda bg-superficie">
      <div className={`w-1.5 shrink-0 ${situacaoCor[maquina.situacao]}`} />
      <div className="flex-1 min-w-0 p-3">
        <div className="flex items-baseline gap-2">
          <p className="text-base font-medium text-texto truncate">{maquina.nome}</p>
          {maquina.critica && <span className="text-[10px] text-texto-3 shrink-0">crítica</span>}
        </div>

        <p className={`text-sm font-medium mt-0.5 ${situacaoTextoCor[maquina.situacao]}`}>
          {situacaoTexto[maquina.situacao]}
          {semComunicacao && minutos != null && ` há ${duracao(minutos * 60000)}`}
          {!semComunicacao && maquina.situacao.startsWith('Parada') && ` · ${maquina.motivoParada ?? 'sem motivo'}`}
        </p>

        <div className="flex items-end gap-4 mt-2">
          <Valor titulo="OEE" valor={porcento(maquina.oee)} />
          <Valor titulo="Produção" valor={numero(maquina.producao)} />
          <Valor titulo="Refugo" valor={numero(maquina.refugo)} />
          <Valor titulo="Parado" valor={duracao(maquina.tempoParadoMs)} />
        </div>
      </div>
    </div>
  )
}

function Valor({ titulo, valor }: { titulo: string; valor: string }) {
  return (
    <div>
      <p className="text-sm text-texto tabular-nums">{valor}</p>
      <p className="text-[10px] text-texto-3">{titulo}</p>
    </div>
  )
}
