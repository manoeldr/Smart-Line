// Quando a máquina crítica da linha não está sendo medida, não existe "a" máquina de
// referência: fixar as meias-luas na de pior OEE diz pouco. Nesse caso elas passam por uma
// máquina de cada vez, trocando sozinhas — no Overview e no painel de fábrica, igual.
//
// Com a crítica em medição, devolve indefinido e os blocos voltam aos indicadores da linha.
import { useEffect, useState } from 'react'
import type { LinhaDashboardDto } from '../../services/dashboardService'
import type { MaquinaNosGauges } from './GaugesCritica'

/** De quanto em quanto tempo troca a máquina mostrada. */
export const TROCA_MAQUINA_MS = 30_000

/**
 * @param chaveDaLinha identifica a linha na tela: trocar de linha recomeça o rodízio do começo.
 */
export function useRodizioDeMaquinas(
  geral: LinhaDashboardDto | null | undefined,
  chaveDaLinha: string | undefined,
): MaquinaNosGauges | undefined {
  const chave = chaveDaLinha ?? ''
  // As máquinas que têm sessão no período, na ordem da linha.
  const medindo = geral?.maquinas.filter(m => m.temSessao) ?? []
  const emRodizio = !!geral && !geral.referenciaCritica && medindo.length > 0
  const [rodizio, setRodizio] = useState({ chave: '', indice: 0 })

  useEffect(() => {
    if (!emRodizio) return
    const id = setInterval(
      () => setRodizio(r => ({ chave, indice: r.chave === chave ? r.indice + 1 : 0 })),
      TROCA_MAQUINA_MS)
    return () => clearInterval(id)
  }, [emRodizio, chave])

  if (!emRodizio) return undefined

  // Rodízio de outra linha (acabou de trocar) começa do zero, sem esperar o próximo intervalo.
  const indice = (rodizio.chave === chave ? rodizio.indice : 0) % medindo.length
  const maquina = medindo[indice]

  return {
    nome: maquina.nome,
    oee: maquina.oee,
    disponibilidade: maquina.disponibilidade,
    performance: maquina.performance,
    qualidade: maquina.qualidade,
    producao: maquina.producao,
    refugo: maquina.refugo,
    posicao: medindo.length > 1 ? `${indice + 1} de ${medindo.length}` : undefined,
  }
}
