// As câmeras da linha escolhida no topo, com a situação de agora, atualizadas sozinhas.
import { useCallback, useEffect, useState } from 'react'
import { useAuth } from '../../contexts/AuthContext'
import { visaoService, type SituacaoCameraDto } from '../../services/visaoService'
import { mensagemErro } from '../../services/api'

export function useCamerasDaLinha(intervaloMs: number) {
  const { linhaId } = useAuth()
  const [cameras, setCameras] = useState<SituacaoCameraDto[]>([])
  // Linha cujas câmeras estão na tela: "Carregando" só enquanto não for a escolhida
  const [linhaCarregada, setLinhaCarregada] = useState<string | null>(null)
  const [erro, setErro] = useState<string | null>(null)
  const [recarregar, setRecarregar] = useState(0)

  useEffect(() => {
    if (!linhaId) return
    let ativo = true
    async function carregar() {
      try {
        const dados = await visaoService.situacao(linhaId)
        if (!ativo) return
        setCameras(dados)
        setLinhaCarregada(linhaId)
        setErro(null)
      } catch (e) {
        // Com as câmeras já na tela, uma falha na atualização só mantém o que estava
        if (ativo) setErro(mensagemErro(e, 'Não foi possível carregar as câmeras.'))
      }
    }
    carregar()
    const id = setInterval(carregar, intervaloMs)
    return () => {
      ativo = false
      clearInterval(id)
    }
  }, [linhaId, intervaloMs, recarregar])

  const atualizar = useCallback(() => setRecarregar(n => n + 1), [])
  const carregando = !!linhaId && linhaCarregada !== linhaId && !erro

  return { linhaId, cameras: linhaCarregada === linhaId ? cameras : [], carregando, erro, atualizar }
}
