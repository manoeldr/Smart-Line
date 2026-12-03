// Um "?" que mostra um balão com uma explicação curta só de passar o mouse em cima, sem
// clicar e sem sair da tela (para ajuda que cabe em poucas linhas; quando precisa de desenho,
// é modal, como as Ligações do WISE). Também abre com o foco do teclado (Tab).
import { useRef, useState, type CSSProperties, type ReactNode } from 'react'

interface Props {
  // Para o leitor de tela: "Ajuda: Endereço"
  titulo: string
  children: ReactNode
}

const LARGURA = 224 // w-56: o balão é para uma frase curta
const MARGEM = 8

export default function BalaoAjuda({ titulo, children }: Props) {
  const [posicao, setPosicao] = useState<CSSProperties | null>(null)
  const botao = useRef<HTMLButtonElement>(null)

  // Posição fixa na janela, calculada na hora: assim o balão não é cortado pela rolagem do
  // modal nem sai pela borda direita quando o "?" está no canto.
  function abrir() {
    const r = botao.current?.getBoundingClientRect()
    if (!r) return
    const esquerda = Math.max(MARGEM, Math.min(r.left, window.innerWidth - LARGURA - MARGEM))
    setPosicao({ top: r.bottom + 6, left: esquerda, width: LARGURA })
  }

  const fechar = () => setPosicao(null)

  return (
    <span className="inline-flex" onMouseEnter={abrir} onMouseLeave={fechar}>
      <button
        ref={botao}
        type="button"
        onFocus={abrir}
        onBlur={fechar}
        aria-label={`Ajuda: ${titulo}`}
        className={`inline-flex items-center justify-center w-4 h-4 rounded-full border text-[10px] font-semibold cursor-help transition-colors ${
          posicao
            ? 'bg-accent-600 border-accent-600 text-accent-fg'
            : 'border-borda-forte text-texto-2'
        }`}
      >
        ?
      </button>
      {posicao && (
        <div role="tooltip" style={posicao} className="fixed z-50 bg-superficie border border-borda-forte shadow-lg px-2.5 py-2 text-xs font-normal text-texto-2 leading-relaxed">
          {children}
        </div>
      )}
    </span>
  )
}

/** Uma linha do balão: o nome do campo e o que ele é. */
export function ItemAjuda({ campo, children }: { campo: string; children: ReactNode }) {
  return (
    <p className="mb-2 last:mb-0">
      <span className="font-medium text-texto">{campo}:</span> {children}
    </p>
  )
}
