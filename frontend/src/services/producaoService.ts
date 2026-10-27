import { gravarOuGuardar } from './fila'

export interface ProducaoDto {
  id: string
  sessaoId: string
  quantidade: number
  refugo: number
  hora: string
}

export const producaoService = {
  // Sem servidor, entra na fila e volta uma leitura "como se" gravada (ver fila.ts).
  registrar: (sessaoId: string, quantidade: number, refugo: number, hora: Date) => {
    const horaIso = hora.toISOString()
    return gravarOuGuardar<ProducaoDto>(
      {
        descricao: `leitura ${hora.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' })}`,
        metodo: 'post', caminho: '/producoes', corpo: { sessaoId, quantidade, refugo, hora: horaIso },
      },
      () => ({ id: `local-${horaIso}`, sessaoId, quantidade, refugo, hora: horaIso }))
  },
}
