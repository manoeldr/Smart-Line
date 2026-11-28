// O que as telas da seção Visão mostram quando a linha escolhida no topo não tem câmera.
import { cardPadded } from '../../styles/cards'

export default function SemCameras({ temLinha }: { temLinha: boolean }) {
  return (
    <div className={`${cardPadded} text-xs text-texto-2`}>
      <p className="text-sm font-medium text-texto mb-1">
        {temLinha ? 'Nenhuma câmera nesta linha' : 'Nenhuma linha escolhida'}
      </p>
      {temLinha
        ? <p>As câmeras são colocadas em uma linha em Configurações → Integrações. Para ver as de outra linha, troque a linha no topo da tela.</p>
        : <p>Escolha o cliente e a linha no topo da tela.</p>}
    </div>
  )
}
