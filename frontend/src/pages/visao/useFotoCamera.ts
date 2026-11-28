// A imagem de uma câmera como foto atualizada a cada segundo. Uma foto só é pedida depois
// que a anterior chegou (rede lenta não empilha pedidos) e nada é pedido com a aba do
// navegador escondida. Se o sistema de visão não entregar, avisa e tenta de novo a cada 5 s.
import { useEffect, useState } from 'react'
import { visaoService } from '../../services/visaoService'
import { mensagemErro } from '../../services/api'

const INTERVALO_MS = 1000
const INTERVALO_COM_ERRO_MS = 5000

export function useFotoCamera(id: string | null): { url: string | null; erro: string | null } {
  const [url, setUrl] = useState<string | null>(null)
  const [erro, setErro] = useState<string | null>(null)

  useEffect(() => {
    if (!id) return
    let ativo = true
    let timer: ReturnType<typeof setTimeout> | undefined
    let urlAtual: string | null = null
    const controle = new AbortController()

    async function buscar() {
      let espera = INTERVALO_MS
      if (!document.hidden) {
        try {
          const foto = await visaoService.foto(id!, controle.signal)
          if (!ativo) return
          const nova = URL.createObjectURL(foto)
          setUrl(nova)
          setErro(null)
          // A anterior só é liberada depois de a nova estar na tela
          if (urlAtual) URL.revokeObjectURL(urlAtual)
          urlAtual = nova
        } catch (e) {
          if (!ativo) return
          setErro(mensagemErro(e, 'Não foi possível buscar a imagem da câmera.'))
          espera = INTERVALO_COM_ERRO_MS
        }
      }
      if (ativo) timer = setTimeout(buscar, espera)
    }
    buscar()

    return () => {
      ativo = false
      controle.abort()
      if (timer) clearTimeout(timer)
      if (urlAtual) URL.revokeObjectURL(urlAtual)
      setUrl(null)
      setErro(null)
    }
  }, [id])

  return { url, erro }
}
