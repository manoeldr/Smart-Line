import { ehFalhaDeRede, fetchAutenticado } from './api'
import { gravarOuGuardar, guardarFoto, idLocal, traduzirId, ehIdLocal, filaVazia } from './fila'
import { marcarSemConexao } from './conexaoServidor'

function horaCurta(d: Date) {
  return d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })
}

export interface ParadaDto {
  id: string
  sessaoId: string
  motivoId: string | null
  inicio: string
  fim: string | null
  fotoPath: string | null
}

export const paradaService = {
  // Sem servidor, a parada nasce com um id local e entra na fila; o fechar que vier depois
  // cita esse id, e o reenvio troca pelo id de verdade (ver fila.ts).
  abrir: (sessaoId: string, inicio: Date) => {
    const local = idLocal()
    const inicioIso = inicio.toISOString()
    return gravarOuGuardar<ParadaDto>(
      { descricao: `parada aberta ${horaCurta(inicio)}`, metodo: 'post', caminho: '/paradas', corpo: { sessaoId, inicio: inicioIso }, criaIdLocal: local },
      () => ({ id: local, sessaoId, motivoId: null, inicio: inicioIso, fim: null, fotoPath: null }))
  },

  fechar: (paradaId: string, motivoId: string, fim: Date) =>
    gravarOuGuardar<ParadaDto>(
      { descricao: `parada fechada ${horaCurta(fim)}`, metodo: 'patch', caminho: `/paradas/${paradaId}/fechar`, corpo: { motivoId, fim: fim.toISOString() } },
      () => ({ id: paradaId, sessaoId: '', motivoId, inicio: '', fim: fim.toISOString(), fotoPath: null })),

  // Envia a foto da parada — usa FormData (multipart), diferente das outras chamadas que são JSON.
  // Sem servidor (ou com a parada ainda só local, ou com fila na frente), a foto fica guardada
  // no computador e vai com a fila (ver fila.ts); a tela segue como se tivesse enviado.
  uploadFoto: async (paradaId: string, arquivo: File): Promise<ParadaDto | null> => {
    const descricao = `foto da parada ${horaCurta(new Date())}`
    const idNoServidor = traduzirId(paradaId)
    if (ehIdLocal(idNoServidor) || !filaVazia()) {
      await guardarFoto(paradaId, arquivo, descricao)
      return null
    }
    const formData = new FormData()
    formData.append('foto', arquivo)

    let res: Response
    try {
      res = await fetchAutenticado(`/api/paradas/${idNoServidor}/foto`, { method: 'POST', body: formData })
    } catch (e) {
      if (!ehFalhaDeRede(e)) throw e
      marcarSemConexao()
      await guardarFoto(paradaId, arquivo, descricao)
      return null
    }
    if ([502, 503, 504].includes(res.status)) {
      marcarSemConexao()
      await guardarFoto(paradaId, arquivo, descricao)
      return null
    }
    if (!res.ok) throw new Error(`Erro ${res.status} ao enviar foto`)
    return res.json()
  },
}