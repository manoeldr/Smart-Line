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
        title="Em qual borne do WISE vai cada sensor"
        className={`inline-flex items-center gap-1 h-6 px-2 rounded-full border border-borda-forte text-[11px] text-texto-2 hover:bg-superficie-2 hover:text-texto transition-colors ${className}`}
      >
        <span className="inline-flex items-center justify-center w-3.5 h-3.5 rounded-full bg-accent-600 text-accent-fg text-[10px] font-semibold leading-none">?</span>
        Ligações do WISE
      </button>
      <MapaWiseModal open={aberto} onFechar={() => setAberto(false)} entradas={entradas} />
    </>
  )
}
