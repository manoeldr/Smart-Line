// Versão em que este sistema está: no aplicativo instalado é a do próprio .exe (numa estação,
// a dela, não a do servidor); no navegador é a do servidor que respondeu.
import { useEffect, useState } from 'react'
import { situacaoDesktop } from '../utils/desktop'
import { atualizacaoService } from '../services/atualizacaoService'

export function useVersaoDoSistema(): string | null {
  const [versao, setVersao] = useState<string | null>(() => situacaoDesktop()?.versao ?? null)
  useEffect(() => {
    if (versao) return
    let ativo = true
    atualizacaoService.versaoDoServidor()
      .then(r => { if (ativo) setVersao(r.versao) })
      .catch(() => { /* sem versão: só não mostra */ })
    return () => { ativo = false }
  }, [versao])
  return versao
}
