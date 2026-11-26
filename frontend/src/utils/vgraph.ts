// Dados do V-Graph da linha (ver components/graficos/GraficoVLinha.tsx): a velocidade nominal de
// cada máquina na ordem da linha e o ritmo real de quem mediu. Fora do componente para o
// Overview e o relatório montarem os pontos.
import type { MaquinaLinha } from '../types'

// Azul claro das máquinas (a crítica e a linha do ritmo real usam o azul da produção)
export const COR_NOMINAL = 'color-mix(in srgb, #1961ac 35%, white)'
// Vermelho do traço pontilhado do pico de produção (o mesmo da nominal nos outros gráficos)
export const COR_PICO = '#ef4444'

export interface PontoVGraph {
  // Rótulo do eixo: a descrição (abreviação) da máquina quando cadastrada, senão o nome
  maquina: string
  nome: string
  critica: boolean
  nominal: number
  // Ritmo real (garrafas/h): a velocidade agora na medição ao vivo (últimos 5 min da coleta) ou,
  // sem ela, a média da medição (produção ÷ tempo rodando); nulo sem medição ou sem produção
  atual: number | null
  // Pico de produção da sessão (garrafas/h): a maior velocidade momentânea, o traço pontilhado
  // sobre a barra; nulo sem pico ainda
  pico: number | null
}

// usarSessaoDia: produção e tempo da sessão do dia filtrado (relatório, Overview com data).
// picos: pico de produção por máquina da linha (id → garrafas/h), vindo da visão Linha ou do
// detalhe das sessões. ritmosAgora: velocidade agora por máquina (só ao vivo); sem ela, a média.
export function pontosVGraph(
  maquinas: MaquinaLinha[],
  usarSessaoDia = false,
  picos: Record<string, number | null | undefined> = {},
  ritmosAgora: Record<string, number | null | undefined> = {},
): PontoVGraph[] {
  return maquinas
    .filter(m => m.ativo)
    .sort((a, b) => a.ordem - b.ordem)
    .map(m => {
      const producao = usarSessaoDia ? (m.sessaoDia?.producao ?? 0) : m.producao
      const rodandoMs = usarSessaoDia ? (m.sessaoDia?.tempoRodandoMs ?? 0) : (m.tempoRodandoMs ?? 0)
      const horas = rodandoMs / 3_600_000
      const media = m.medeProducao && horas > 0.05 && producao > 0 ? Math.round(producao / horas) : null
      const agora = usarSessaoDia ? null : ritmosAgora[m.id]
      const atual = m.medeProducao && agora != null ? agora : media
      return { maquina: m.maquinaDescricao?.trim() || m.maquinaNome, nome: m.maquinaNome, critica: m.critica, nominal: m.velocidadeNominal ?? 0, atual, pico: picos[m.id] ?? null }
    })
}

