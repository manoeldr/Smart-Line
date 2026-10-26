// Detalhe da sessão de cada máquina da linha (a em andamento, ou a do dia escolhido no filtro).
// Dois blocos do Overview usam os mesmos dados — a linha do tempo das máquinas e, quando a
// máquina crítica não está em medição, as meias-luas que passam por uma máquina de cada vez —
// então a busca fica aqui, numa vez só, em vez de dentro de cada bloco.
//
// O painel de fábrica não usa este hook: lá os detalhes já vêm prontos do endpoint público (o
// de detalhe exige login).
import { useEffect, useState } from 'react'
import { sessaoDetalheService, type SessaoDetalheDto } from '../../services/sessaoDetalheService'
import type { Linha } from '../../types'

export interface SessoesDaLinha {
  /** Uma por máquina com sessão, na ordem da linha. Nulo enquanto carrega. */
  sessoes: SessaoDetalheDto[] | null
  /** Instante a que os dados se referem (a parada em curso conta até aqui). */
  agoraMs: number
}

export function useSessoesDaLinha(linha: Linha | undefined, versao: number): SessoesDaLinha {
  const [dados, setDados] = useState<SessoesDaLinha>(() => ({ sessoes: null, agoraMs: Date.now() }))

  useEffect(() => {
    if (!linha) return
    let ativo = true
    const agoraMs = Date.now()

    const comSessao = [...linha.maquinas]
      .filter(m => m.ativo && (m.sessaoDia?.sessaoId || m.sessaoAtivaId))
      .sort((a, b) => a.ordem - b.ordem)

    Promise.all(comSessao.map(async m => {
      const sessaoId = m.sessaoDia?.sessaoId ?? m.sessaoAtivaId!
      try {
        return await sessaoDetalheService.getSessaoDetalhe(sessaoId)
      } catch {
        return null
      }
    })).then(lista => {
      if (ativo) setDados({ sessoes: lista.filter((s): s is SessaoDetalheDto => s !== null), agoraMs })
    })

    return () => { ativo = false }
  }, [linha, versao])

  // Sem linha na tela não há o que buscar nem o que desenhar.
  return linha ? dados : { sessoes: [], agoraMs: dados.agoraMs }
}
