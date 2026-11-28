// Aba "Simulador de visão" da Área do Desenvolvedor: liga um sistema de visão simulado dentro
// do próprio backend, para testar a integração sem depender do sistema real. Ligado, ele
// manda leituras como o sistema de visão mandaria, responde ao botão Zerar e entrega uma
// imagem de teste. Ligar cadastra as câmeras SIM-VISAO-01… em Configurações → Integrações
// (sem linha: para aparecerem em Visão, coloque-as numa linha por lá).
// O formulário fica guardado no navegador. Atualiza a cada 2 s.
import { useEffect, useState } from 'react'
import { simuladorVisaoService, type OpcoesSimuladorVisaoDto, type SimuladorVisaoDto } from '../../services/visaoService'
import { mensagemErro } from '../../services/api'
import { btnPrimarySm, btnDangerSm } from '../../styles/buttons'
import { inputBase, label as labelClass } from '../../styles/inputs'
import { cardPadded } from '../../styles/cards'
import { table, tableHeadRow, tableHeadCell, tableBodyRow, tableBodyCell } from '../../styles/tables'
import { dataHora } from '../../utils/tempo'
import Carregando from '../../components/Carregando'

const INTERVALO_MS = 2000
const CHAVE_FORMULARIO = 'smartline.dev.simuladorVisao'

const OPCOES_PADRAO: OpcoesSimuladorVisaoDto = {
  cameras: 2,
  intervaloSegundos: 5,
  garrafasPorMinuto: 600,
  tombadasPercentual: 1,
}

function opcoesGuardadas(): OpcoesSimuladorVisaoDto {
  try {
    const guardado = localStorage.getItem(CHAVE_FORMULARIO)
    return guardado ? { ...OPCOES_PADRAO, ...JSON.parse(guardado) } : OPCOES_PADRAO
  } catch {
    return OPCOES_PADRAO
  }
}

const CAMPOS: { campo: keyof OpcoesSimuladorVisaoDto; rotulo: string; min: number; max: number; passo: number }[] = [
  { campo: 'cameras', rotulo: 'Câmeras', min: 1, max: 9, passo: 1 },
  { campo: 'intervaloSegundos', rotulo: 'Intervalo entre leituras (s)', min: 1, max: 3600, passo: 1 },
  { campo: 'garrafasPorMinuto', rotulo: 'Garrafas por minuto', min: 0, max: 200000, passo: 10 },
  { campo: 'tombadasPercentual', rotulo: '% de tombadas', min: 0, max: 100, passo: 0.1 },
]

export default function AbaSimuladorVisao() {
  const [situacao, setSituacao] = useState<SimuladorVisaoDto | null>(null)
  const [opcoes, setOpcoes] = useState<OpcoesSimuladorVisaoDto>(opcoesGuardadas)
  const [ocupado, setOcupado] = useState(false)
  const [erro, setErro] = useState<string | null>(null)

  useEffect(() => {
    let ativo = true
    async function carregar() {
      try {
        const s = await simuladorVisaoService.situacao()
        if (ativo) setSituacao(s)
      } catch (e) {
        if (ativo) setErro(mensagemErro(e, 'Não foi possível consultar o simulador.'))
      }
    }
    carregar()
    const id = setInterval(carregar, INTERVALO_MS)
    return () => {
      ativo = false
      clearInterval(id)
    }
  }, [])

  function mudar(campo: keyof OpcoesSimuladorVisaoDto, texto: string) {
    const valor = Number(texto.replace(',', '.'))
    if (Number.isNaN(valor)) return
    setOpcoes(o => {
      const novas = { ...o, [campo]: valor }
      try { localStorage.setItem(CHAVE_FORMULARIO, JSON.stringify(novas)) } catch { /* sem armazenamento: só não lembra */ }
      return novas
    })
  }

  async function executar(acao: () => Promise<SimuladorVisaoDto>, falha: string) {
    setOcupado(true)
    setErro(null)
    try {
      setSituacao(await acao())
    } catch (e) {
      setErro(mensagemErro(e, falha))
    } finally {
      setOcupado(false)
    }
  }

  if (!situacao && !erro) return <div className="p-10 flex justify-center"><Carregando tamanho={28} /></div>
  const ligado = situacao?.ligado === true

  return (
    <div className="flex flex-col gap-4">
      {erro && (
        <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">{erro}</div>
      )}

      <div className={cardPadded}>
        <div className="flex items-start justify-between gap-4 mb-3">
          <div>
            <p className="text-sm font-medium text-texto">Sistema de visão simulado</p>
            <p className="text-xs text-texto-3 mt-0.5">
              {ligado
                ? `Ligado desde ${dataHora(situacao?.ligadoEm)}: enviando leituras, respondendo ao Zerar e entregando a imagem de teste.`
                : 'Desligado. Ligar cadastra as câmeras SIM-VISAO-01… em Configurações → Integrações; coloque-as numa linha para aparecerem em Visão.'}
            </p>
          </div>
          {ligado
            ? <button onClick={() => executar(simuladorVisaoService.desligar, 'Não foi possível desligar o simulador.')} disabled={ocupado} className={`${btnDangerSm} flex-shrink-0`}>Desligar</button>
            : <button onClick={() => executar(() => simuladorVisaoService.ligar(opcoes), 'Não foi possível ligar o simulador.')} disabled={ocupado} className={`${btnPrimarySm} flex-shrink-0`}>Ligar</button>}
        </div>

        <div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
          {CAMPOS.map(c => (
            <div key={c.campo}>
              <label className={labelClass} htmlFor={`sim-visao-${c.campo}`}>{c.rotulo}</label>
              <input
                id={`sim-visao-${c.campo}`}
                type="number"
                min={c.min}
                max={c.max}
                step={c.passo}
                value={ligado && situacao?.opcoes ? situacao.opcoes[c.campo] : opcoes[c.campo]}
                onChange={e => mudar(c.campo, e.target.value)}
                disabled={ligado}
                className={inputBase}
              />
            </div>
          ))}
        </div>
        {ligado && <p className="text-[10px] text-texto-3 mt-2">Para mudar as opções, desligue e ligue de novo (os contadores recomeçam do zero).</p>}
      </div>

      {ligado && (
        <div className={cardPadded}>
          <p className="text-sm font-medium text-texto mb-3">Câmeras simuladas</p>
          <table className={table}>
            <thead>
              <tr className={tableHeadRow}>
                <th className={tableHeadCell}>Código</th>
                <th className={`${tableHeadCell} !text-right`}>Em pé</th>
                <th className={`${tableHeadCell} !text-right`}>Tombadas</th>
              </tr>
            </thead>
            <tbody>
              {situacao?.cameras.map(c => (
                <tr key={c.codigo} className={tableBodyRow}>
                  <td className={`${tableBodyCell} font-medium`}>{c.codigo}</td>
                  <td className={`${tableBodyCell} text-right tabular-nums`}>{c.emPe.toLocaleString('pt-BR')}</td>
                  <td className={`${tableBodyCell} text-right tabular-nums`}>{c.tombadas.toLocaleString('pt-BR')}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <p className="text-[10px] text-texto-3 mt-2">
            Desligar não apaga as câmeras SIM-VISAO nem as leituras que elas mandaram: elas ficam "sem comunicação" até serem removidas em Configurações → Integrações.
          </p>
        </div>
      )}
    </div>
  )
}
