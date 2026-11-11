// Indicador de carregamento do sistema: a engrenagem da marca girando no sentido horário, na
// cor do texto do tema. Substitui todos os "Carregando..." (pedido de 11/11). Sem texto: a
// engrenagem já diz. Fica centralizada na área em que aparece; `className` dá a altura
// (ex.: `min-h-[60vh]` para o meio da tela) ou margens.
import { ENGRENAGEM } from '../utils/engrenagem'

interface Props {
  // Lado da engrenagem em px (16 em linha com texto pequeno, 28 numa área inteira)
  tamanho?: number
  className?: string
  // Para leitores de tela
  rotulo?: string
}

export default function Carregando({ tamanho = 20, className = '', rotulo = 'Carregando' }: Props) {
  return (
    <div className={`flex items-center justify-center w-full ${className}`} role="status" aria-label={rotulo}>
      <svg width={tamanho} height={tamanho} viewBox="0 0 24 24" aria-hidden="true" className="animate-spin text-texto-3" style={{ animationDuration: '1.6s' }}>
        <path d={ENGRENAGEM} fill="currentColor" fillRule="evenodd" />
      </svg>
    </div>
  )
}
