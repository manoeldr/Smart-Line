import { gravarOuGuardar } from './fila'

export interface LeituraExtraDto {
  id: string
  sessaoId: string
  campoMaquinaId: string
  valor: number
  hora: string
}

export const leituraExtraService = {
  // Sem servidor, entra na fila (ver fila.ts).
  registrar: (sessaoId: string, campoMaquinaId: string, valor: number, hora: Date) => {
    const horaIso = hora.toISOString()
    return gravarOuGuardar<LeituraExtraDto>(
      {
        descricao: `campo extra ${hora.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}`,
        metodo: 'post', caminho: '/leituras-extra', corpo: { sessaoId, campoMaquinaId, valor, hora: horaIso },
      },
      () => ({ id: `local-${campoMaquinaId}-${horaIso}`, sessaoId, campoMaquinaId, valor, hora: horaIso }))
  },
}
