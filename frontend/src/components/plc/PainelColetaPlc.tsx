// Bloco da coleta automática (PLC) no modal de detalhe da máquina: situação ao vivo, o que o
// PLC informou na última leitura e o botão de finalizar. É o par do PainelColetaIot.
// Atualiza a cada 5 s. Não mostra nada se a máquina não está em medição automática.
// Finalizar: quem iniciou, Administrador ou Desenvolvedor (o backend confere e explica).
import { useEffect, useState } from 'react'
import { useAuth } from '../../contexts/AuthContext'
import { coletaPlcService, type SituacaoColetaPlcDto } from '../../services/coletaPlcService'
import { mensagemErro } from '../../services/api'
import ConfirmModal from '../ConfirmModal'
import SituacaoColetaTexto from '../iot/SituacaoColetaTexto'
import { dataHora, tempoDesde } from '../../utils/tempo'
import { btnDangerSm } from '../../styles/buttons'

const INTERVALO_MS = 5000

interface Props {
  maquinaLinhaId: string
  maquinaNome: string
  onFinalizada: () => void
}

const numero = (n: number) => Number.isInteger(n) ? n.toLocaleString('pt-BR') : n.toLocaleString('pt-BR', { maximumFractionDigits: 2 })

export default function PainelColetaPlc({ maquinaLinhaId, maquinaNome, onFinalizada }: Props) {
  const { usuario } = useAuth()
  const [painel, setPainel] = useState<SituacaoColetaPlcDto | null>(null)
  const [agora, setAgora] = useState(new Date())
  const [confirmando, setConfirmando] = useState(false)
  const [finalizando, setFinalizando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  useEffect(() => {
    let ativo = true
    async function atualizar() {
      try {
        // Sem conteúdo (204) = a máquina não está em medição automática: o bloco não aparece
        const p = await coletaPlcService.situacaoDaMaquina(maquinaLinhaId)
        if (ativo) setPainel(p ?? null)
      } catch {
        // Falha de rede ou backend ocupado: mantém o último retrato, em vez de sumir e voltar
      } finally {
        if (ativo) setAgora(new Date())
      }
    }
    atualizar()
    const id = setInterval(atualizar, INTERVALO_MS)
    return () => { ativo = false; clearInterval(id) }
  }, [maquinaLinhaId])

  if (!painel) return null

  const p = painel
  const nivel = usuario?.nivel ?? ''
  const podeFinalizar = nivel === 'Administrador' || nivel === 'Desenvolvedor' || nivel === 'Auditor'

  async function finalizar() {
    setConfirmando(false)
    setFinalizando(true)
    setErro(null)
    try {
      await coletaPlcService.finalizar(p.acompanhamentoId)
      onFinalizada()
    } catch (e) {
      setErro(mensagemErro(e, 'Não foi possível finalizar a coleta.'))
    } finally {
      setFinalizando(false)
    }
  }

  return (
    <div className="mx-5 mt-4 border border-borda flex-shrink-0">
      <div className="px-3 py-2 bg-superficie-2 border-b border-borda flex items-center justify-between gap-3">
        <span className="text-xs text-texto-2 min-w-0">
          <span className="font-medium text-texto">Coleta automática (PLC)</span>
          {' · '}
          {p.situacao === 'AguardandoPrimeiraAmostra'
            ? <span className="font-medium text-amber-600 dark:text-amber-400">aguardando o PLC</span>
            : <SituacaoColetaTexto situacao={p.situacao} />}
          {p.situacao === 'Parada' && p.textoStatus && <span className="text-red-600 dark:text-red-400"> · {p.textoStatus}</span>}
        </span>
        {podeFinalizar && (
          <button onClick={() => setConfirmando(true)} disabled={finalizando} className={`${btnDangerSm} flex-shrink-0`}>
            {finalizando ? 'Finalizando...' : 'Finalizar coleta'}
          </button>
        )}
      </div>

      {erro && <p className="px-3 py-2 text-xs text-red-600 dark:text-red-400">{erro}</p>}

      <div className="px-3 py-2.5 text-xs">
        {/* Duas colunas: rótulo | valor */}
        <div className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1.5 items-baseline">
          <span className="text-texto-3">Última leitura</span>
          <span className="text-texto-2">
            {p.ultimaLeituraUtc ? tempoDesde(p.ultimaLeituraUtc, agora) : 'ainda não houve'}
            {p.falhasSeguidas > 0 && (
              <span className="text-amber-600 dark:text-amber-400">
                {' · '}{p.falhasSeguidas} {p.falhasSeguidas === 1 ? 'tentativa sem resposta' : 'tentativas sem resposta'}
              </span>
            )}
          </span>

          {p.falhasSeguidas > 0 && p.ultimoErro && (
            <>
              <span className="text-texto-3">Motivo</span>
              <span className="text-texto-2">{p.ultimoErro}</span>
            </>
          )}

          {p.textoStatus && (
            <>
              <span className="text-texto-3">Sinal do PLC</span>
              <span className="text-texto">
                {p.textoStatus}
                {p.semSinalDeSituacao && <span className="text-amber-600 dark:text-amber-400"> · agora nenhum sinal ligado (vale o último)</span>}
              </span>
            </>
          )}

          {p.situacao === 'Parada' && p.inicioParadaUtc && (
            <>
              <span className="text-texto-3">Parada</span>
              <span className="text-red-600 dark:text-red-400">
                desde {dataHora(p.inicioParadaUtc)} ({tempoDesde(p.inicioParadaUtc, agora).replace('há ', '')})
              </span>
            </>
          )}

          {p.contadorProducao !== null && (
            <>
              <span className="text-texto-3">Contador do PLC</span>
              <span className="text-texto">{numero(p.contadorProducao)}</span>
            </>
          )}

          {p.contadorRefugo !== null && (
            <>
              <span className="text-texto-3">Refugo do PLC</span>
              <span className="text-texto">{numero(p.contadorRefugo)}</span>
            </>
          )}

          {p.velocidadeAtual !== null && (
            <>
              <span className="text-texto-3">Velocidade</span>
              <span className="text-texto">
                {numero(p.velocidadeAtual)}
                {p.velocidadeNominal !== null && p.velocidadeNominal > 0 && <span className="text-texto-3"> de {numero(p.velocidadeNominal)}</span>}
              </span>
            </>
          )}

          {p.codigoFalha !== null && p.codigoFalha !== 0 && (
            <>
              <span className="text-texto-3">Código de falha</span>
              <span className="text-texto">{p.codigoFalha}</span>
            </>
          )}
        </div>
      </div>

      <ConfirmModal
        open={confirmando}
        titulo="Finalizar coleta"
        mensagem={`Finalizar a coleta automática da ${maquinaNome}? A produção ainda não gravada é gravada antes, e a máquina fica sem coleta até alguém iniciar de novo.`}
        onConfirmar={finalizar}
        onCancelar={() => setConfirmando(false)}
      />
    </div>
  )
}
