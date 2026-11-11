// Marca do Smart Line Scan: engrenagem branca num quadrado preto (no escuro, com um anel
// cinza para o quadrado não sumir no fundo). Usada no menu lateral, no login e na ativação.
import { ENGRENAGEM } from '../utils/engrenagem'

interface Props {
  /** Lado do quadrado, em px (o desenho ocupa metade). */
  tamanho?: number
  className?: string
}

export default function Logo({ tamanho = 32, className = '' }: Props) {
  const desenho = Math.round(tamanho / 2)
  return (
    <div
      className={`bg-black dark:ring-1 dark:ring-zinc-700 flex items-center justify-center flex-shrink-0 ${tamanho >= 40 ? 'rounded-xl' : 'rounded-lg'} ${className}`}
      style={{ width: tamanho, height: tamanho }}
      aria-label="Smart Line Scan"
    >
      <svg width={desenho} height={desenho} viewBox="0 0 24 24" aria-hidden="true">
        <path d={ENGRENAGEM} fill="white" fillRule="evenodd" stroke="white" strokeWidth="0.6" strokeLinejoin="round" />
      </svg>
    </div>
  )
}
