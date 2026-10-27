import { fetchAutenticado } from './api'
import { gravarOuGuardar, idLocal, traduzirId, ehIdLocal } from './fila'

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
  // Não entra na fila (arquivo grande demais para o localStorage): precisa do servidor na hora.
  uploadFoto: async (paradaId: string, arquivo: File): Promise<ParadaDto> => {
    const idNoServidor = traduzirId(paradaId)
    if (ehIdLocal(idNoServidor)) {
      throw new Error('Sem conexão com o servidor: a parada ainda não foi enviada. Tire a foto de novo quando a conexão voltar.')
    }
    const formData = new FormData()
    formData.append('foto', arquivo)

    const res = await fetchAutenticado(`/api/paradas/${idNoServidor}/foto`, {
      method: 'POST',
      body: formData,
    })
    if (!res.ok) throw new Error(`Erro ${res.status} ao enviar foto`)
    return res.json()
  },
}