// Regras de classificação separadas por WISE: com a máquina tendo mais de um WISE dedicado,
// uma aba por WISE (WISE 1, WISE 2...) e, nas abas a partir da 2, "Copiar as regras do WISE 1".
// As regras de um WISE olham só os sensores dele. Com um WISE só, é o editor direto, sem abas.
// Controlado: recebe a lista completa (todos os WISE) e devolve a lista completa alterada.
import { useState } from 'react'
import EditorRegras from './EditorRegras'
import { comRegrasDoWise, copiarRegras, regrasDoWise, type MotivoOpcao, type RegraEdit } from './regrasEdicao'
import type { TextoEntrada } from '../../utils/entradasWise'
import { btnSecondarySm, btnToggle } from '../../styles/buttons'

interface Props {
  regras: RegraEdit[]
  onChange: (regras: RegraEdit[]) => void
  motivos: MotivoOpcao[]
  textos: Record<string, TextoEntrada>
  quantidadeWise: number
}

export default function RegrasPorWise({ regras, onChange, motivos, textos, quantidadeWise }: Props) {
  const quantidade = Math.min(4, Math.max(1, quantidadeWise))
  const [wiseAtual, setWiseAtual] = useState(1)
  const atual = Math.min(wiseAtual, quantidade)
  const numeros = Array.from({ length: quantidade }, (_, i) => i + 1)

  if (quantidade === 1) {
    return <EditorRegras regras={regrasDoWise(regras, 1)} onChange={novas => onChange(comRegrasDoWise(regras, 1, novas))} motivos={motivos} textos={textos} />
  }

  const doAtual = regrasDoWise(regras, atual)

  return (
    <div className="flex flex-col gap-2">
      <div className="flex items-center justify-between gap-3">
        <div className="grid gap-2 flex-1" style={{ gridTemplateColumns: `repeat(${quantidade}, minmax(0, 1fr))` }}>
          {numeros.map(n => (
            <button key={n} type="button" onClick={() => setWiseAtual(n)} className={btnToggle(atual === n)}>
              WISE {n}
              <span className="ml-1 text-[10px] opacity-70">({regrasDoWise(regras, n).length})</span>
            </button>
          ))}
        </div>
        {atual > 1 && (
          <button
            type="button"
            onClick={() => onChange(comRegrasDoWise(regras, atual, copiarRegras(regras, 1, atual)))}
            disabled={regrasDoWise(regras, 1).length === 0}
            title={doAtual.length > 0 ? `As regras atuais do WISE ${atual} são trocadas pelas do WISE 1` : undefined}
            className={btnSecondarySm}
          >
            Copiar as regras do WISE 1
          </button>
        )}
      </div>
      <p className="text-[10px] text-texto-3">
        As regras do WISE {atual} olham só os sensores dele. Entre os WISE, as do WISE 1 são testadas antes das do WISE 2, e assim por diante.
      </p>
      <EditorRegras
        key={atual}
        regras={doAtual}
        onChange={novas => onChange(comRegrasDoWise(regras, atual, novas))}
        motivos={motivos}
        textos={textos}
        numeroWise={atual}
      />
    </div>
  )
}
