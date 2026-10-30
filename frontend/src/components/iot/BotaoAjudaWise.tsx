// O "?" que abre o mapa de ligações do WISE (MapaWiseModal). Guarda o estado aberto/fechado
// para quem o usa não precisar.
import { useState } from 'react'
import MapaWiseModal, { type EntradaDoMapa } from './MapaWiseModal'

interface Props {
  entradas: EntradaDoMapa[]
  className?: string
}

export default function BotaoAjudaWise({ entradas, className = '' }: Props) {
  const [aberto, setAberto] = useState(false)
  return (
    <>
      <button
        type="button"
        onClick={() => setAberto(true)}
        title="Ligações do WISE: em qual borne vai cada sensor"
        aria-label="Ligações do WISE"
        className={`inline-flex items-center justify-center w-5 h-5 rounded-full border border-borda-forte text-[11px] font-semibold text-texto-2 hover:bg-accent-600 hover:border-accent-600 hover:text-accent-fg transition-colors ${className}`}
      >
        ?
      </button>
      <MapaWiseModal open={aberto} onFechar={() => setAberto(false)} entradas={entradas} />
    </>
  )
}
