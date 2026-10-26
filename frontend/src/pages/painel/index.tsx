// Painel de fábrica — a tela que abre no navegador de qualquer computador da rede digitando o
// endereço do servidor, sem login (pensada para ficar numa TV no corredor).
//
// É uma cópia do Overview das linhas em medição: os mesmos blocos (indicadores da máquina
// crítica, cards das máquinas, principal motivo de parada e linha do tempo), com os mesmos
// componentes — nada é recalculado nem redesenhado aqui. Com mais de uma linha medindo, a tela
// alterna sozinha entre elas, porque numa TV ninguém rola a página.
//
// Só mostra: não abre detalhe, não classifica parada, não finaliza. Quem precisa disso entra no
// sistema pelo link "Entrar", no canto.
import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import Logo from '../../components/Logo'
import LinhaCard from '../overview/LinhaCard'
import GaugesCritica from '../overview/GaugesCritica'
import GraficoPrincipalMotivo from '../overview/GraficoPrincipalMotivo'
import TimelineMaquinas from '../overview/TimelineMaquinas'
import { painelService, type Painel, type PainelLinha } from '../../services/painelService'

/** De quanto em quanto tempo os dados são buscados de novo — o mesmo do Overview. */
const INTERVALO_MS = 30_000
/** De quanto em quanto tempo a tela troca de linha, quando há mais de uma medindo. */
const TROCA_LINHA_MS = 30_000
/** Troca da máquina nos gauges, quando a crítica da linha não está sendo medida. */
const TROCA_MAQUINA_MS = 30_000

function relogio(iso: string | null): string {
  if (!iso) return '—'
  return new Date(iso).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit', second: '2-digit' })
}

/** Linhas de todos os clientes numa lista só, com o nome do cliente junto. */
interface LinhaNoPainel extends PainelLinha {
  clienteNome: string
}

export default function PainelFabrica() {
  const [painel, setPainel] = useState<Painel | null>(null)
  const [erro, setErro] = useState(false)
  const [carregando, setCarregando] = useState(true)
  // Qual linha está na tela agora (índice na lista achatada)
  const [atual, setAtual] = useState(0)
  // Qual máquina está nos gauges, quando a crítica da linha não está sendo medida. Guarda
  // junto a linha a que o rodízio se refere: trocar de linha recomeça do começo.
  const [rodizio, setRodizio] = useState({ linha: 0, maquina: 0 })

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

  const linhas: LinhaNoPainel[] = (painel?.clientes ?? [])
    .flatMap(c => c.linhas.map(l => ({ ...l, clienteNome: c.nome })))

  // Troca de linha sozinha. Só faz sentido com mais de uma medindo.
  useEffect(() => {
    if (linhas.length < 2) return
    const id = setInterval(() => setAtual(i => (i + 1) % linhas.length), TROCA_LINHA_MS)
    return () => clearInterval(id)
  }, [linhas.length])

  // Uma linha que saiu do ar (medição finalizada) não pode deixar a tela em branco.
  const indice = linhas.length === 0 ? 0 : Math.min(atual, linhas.length - 1)
  const linha = linhas[indice]

  // Sem a máquina crítica em medição não existe "a" máquina de referência da linha: em vez de
  // fixar na de pior OEE, os gauges passam por uma máquina medindo de cada vez.
  const rodiziarMaquinas = !!linha && !linha.geral.referenciaCritica && linha.sessoes.length > 0
  const maquinaNosGauges = rodizio.linha === indice ? rodizio.maquina : 0
  const sessaoNosGauges = rodiziarMaquinas
    ? linha.sessoes[maquinaNosGauges % linha.sessoes.length]
    : undefined

  useEffect(() => {
    if (!rodiziarMaquinas) return
    const id = setInterval(
      () => setRodizio(r => ({ linha: indice, maquina: r.linha === indice ? r.maquina + 1 : 0 })),
      TROCA_MAQUINA_MS)
    return () => clearInterval(id)
  }, [rodiziarMaquinas, indice])

  return (
    <div className="min-h-screen bg-fundo flex flex-col">

      <header className="flex items-center gap-4 px-6 py-3 border-b border-borda bg-superficie">
        <Logo tamanho={32} />
        <div className="min-w-0">
          <p className="text-base font-medium text-texto leading-tight">
            {linha ? linha.linha.nome : 'Painel de produção'}
          </p>
          <p className="text-xs text-texto-3 truncate">{linha ? linha.clienteNome : 'Smart Line Scan'}</p>
        </div>

        {/* Nomes das linhas em medição: a que está na tela fica destacada */}
        {linhas.length > 1 && (
          <div className="flex items-center gap-1.5 flex-wrap">
            {linhas.map((l, i) => (
              <button
                key={l.linha.id}
                onClick={() => setAtual(i)}
                className={`px-2 py-1 text-[11px] transition-colors ${
                  i === indice ? 'bg-accent-600 text-accent-fg' : 'bg-superficie-2 text-texto-2 hover:text-texto'
                }`}
              >
                {l.linha.nome}
              </button>
            ))}
          </div>
        )}

        <span className="flex-1" />
        <p className="text-xl font-medium text-texto tabular-nums">{relogio(painel?.atualizadoEm ?? null)}</p>
      </header>

      <main className="flex-1 p-4 flex flex-col gap-3">
        {carregando && <p className="text-sm text-texto-3">Carregando...</p>}

        {!carregando && !linha && (
          <div className="flex-1 flex items-center justify-center">
            <p className="text-xl text-texto-3">Nenhuma medição em andamento</p>
          </div>
        )}

        {linha && (
          <>
            <GaugesCritica
              dados={linha.geral}
              maquina={sessaoNosGauges && {
                nome: sessaoNosGauges.maquinaNome,
                oee: sessaoNosGauges.oee,
                disponibilidade: sessaoNosGauges.disponibilidade,
                performance: sessaoNosGauges.eficiencia,
                qualidade: sessaoNosGauges.qualidade,
                producao: sessaoNosGauges.producao,
                refugo: sessaoNosGauges.refugo,
                posicao: linha.sessoes.length > 1
                  ? `${(maquinaNosGauges % linha.sessoes.length) + 1} de ${linha.sessoes.length}`
                  : undefined,
              }}
            />
            <LinhaCard
              linha={linha.linha}
              filtroAtivo={false}
              dataFiltro={null}
              colunas={Math.max(1, linha.linha.maquinas.filter(m => m.ativo).length)}
            />
            <div className="grid grid-cols-2 gap-3">
              <GraficoPrincipalMotivo dados={linha.geral} />
              <TimelineMaquinas
                linha={linha.linha}
                versao={0}
                prontas={{ sessoes: linha.sessoes, agoraMs: new Date(painel!.atualizadoEm).getTime() }}
              />
            </div>
          </>
        )}
      </main>

      <footer className="flex items-center gap-4 px-6 py-2 border-t border-borda bg-superficie text-xs text-texto-3">
        <span>
          {erro
            ? 'Sem conexão com o servidor — tentando de novo.'
            : `Atualiza sozinho a cada ${INTERVALO_MS / 1000} s${linhas.length > 1 ? ` e troca de linha a cada ${TROCA_LINHA_MS / 1000} s` : ''}.`}
        </span>
        <span className="flex-1" />
        <Link to="/login" className="underline hover:text-texto-2">Entrar</Link>
      </footer>
    </div>
  )
}
