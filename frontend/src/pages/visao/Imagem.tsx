// Visão → Imagem: as câmeras da linha escolhida no topo, na ordem em que estão nela. Cada
// quadro tem a imagem (foto atualizada a cada segundo), os contadores, a última leitura e o
// botão Zerar (Administrador, Desenvolvedor e Auditor), que manda o sistema de visão zerar
// os contadores daquela câmera. Clicar na imagem amplia. Os números se atualizam a cada 5 s.
import { useState } from 'react'
import { useAuth } from '../../contexts/AuthContext'
import { visaoService, type SituacaoCameraDto } from '../../services/visaoService'
import { mensagemErro } from '../../services/api'
import { useParametroUrl } from '../../hooks/useParametroUrl'
import { useCamerasDaLinha } from './useCamerasDaLinha'
import { useFotoCamera } from './useFotoCamera'
import { corContador, numero, posicaoNaLinha, rotuloContador, tiposEmOrdem } from './contadores'
import SemCameras from './SemCameras'
import ConfirmModal from '../../components/ConfirmModal'
import Carregando from '../../components/Carregando'
import { cardBase, cardHeader } from '../../styles/cards'
import { btnDangerSm, btnSecondarySm } from '../../styles/buttons'
import { modalOverlay, modalPanel, modalHeader, modalTitle, modalSubtitle } from '../../styles/modals'
import { tempoDesde, dataHora } from '../../utils/tempo'

const INTERVALO_MS = 5000
const NIVEIS_QUE_ZERAM = ['Administrador', 'Desenvolvedor', 'Auditor']

// A imagem de uma câmera, ocupando o espaço que o pai der (proporção 16:9).
function FotoCamera({ camera, onAmpliar }: { camera: SituacaoCameraDto; onAmpliar?: () => void }) {
  const { url, erro } = useFotoCamera(camera.temCamera ? camera.id : null)

  let conteudo
  if (!camera.temCamera) {
    conteudo = <p className="text-xs text-zinc-400 px-6 text-center">Sem imagem: o endereço do sistema de visão não está cadastrado para esta câmera.</p>
  } else if (url) {
    conteudo = <img src={url} alt={`Imagem da câmera ${camera.nome ?? camera.codigo}`} className="w-full h-full object-contain" />
  } else if (erro) {
    conteudo = <p className="text-xs text-zinc-400 px-6 text-center">{erro}</p>
  } else {
    conteudo = <Carregando tamanho={24} />
  }

  const moldura = 'relative w-full aspect-video bg-black flex items-center justify-center overflow-hidden'
  if (!onAmpliar || !url) return <div className={moldura}>{conteudo}</div>
  return (
    <button type="button" onClick={onAmpliar} title="Ampliar" className={`${moldura} cursor-zoom-in`}>
      {conteudo}
      {/* A imagem parou de chegar: a última foto continua na tela, com o aviso por cima */}
      {erro && <span className="absolute bottom-0 inset-x-0 bg-black/70 text-[10px] text-amber-300 px-2 py-1">{erro}</span>}
    </button>
  )
}

function Contadores({ camera }: { camera: SituacaoCameraDto }) {
  const tipos = tiposEmOrdem(camera.contadores)
  if (tipos.length === 0) {
    return <p className="text-xs text-texto-3 px-4 py-3">Esta câmera ainda não enviou nenhuma leitura.</p>
  }
  return (
    <div className="grid gap-px bg-borda" style={{ gridTemplateColumns: `repeat(${Math.min(tipos.length, 4)}, minmax(0, 1fr))` }}>
      {tipos.map(tipo => (
        <div key={tipo} className="bg-superficie px-4 py-3">
          <p className="text-[10px] text-texto-3 flex items-center gap-1.5">
            <span className="w-2 h-2 flex-shrink-0" style={{ background: corContador(tipo, tipos) }} />
            {rotuloContador(tipo)}
          </p>
          <p className="text-xl font-medium text-texto tabular-nums mt-0.5">{numero(camera.contadores?.[tipo])}</p>
        </div>
      ))}
    </div>
  )
}

function Situacao({ camera }: { camera: SituacaoCameraDto }) {
  if (!camera.ultimaLeituraEm) {
    return <span className="text-[10px] px-1.5 py-0.5 bg-superficie-3 text-texto-2">Sem leituras</span>
  }
  return camera.semComunicacao
    ? <span className="text-[10px] px-1.5 py-0.5 bg-red-50 dark:bg-red-950 text-red-600 dark:text-red-400">Sem comunicação</span>
    : <span className="text-[10px] px-1.5 py-0.5 bg-green-50 dark:bg-green-950 text-green-700 dark:text-green-400">Comunicando</span>
}

export default function Imagem() {
  const { usuario } = useAuth()
  const podeZerar = NIVEIS_QUE_ZERAM.includes(usuario?.nivel ?? '')
  const { linhaId, cameras, carregando, erro, atualizar } = useCamerasDaLinha(INTERVALO_MS)

  // Câmera ampliada e a que está para ser zerada ficam na URL: o F5 reabre
  const [ampliadaId, setAmpliadaId] = useParametroUrl('camera')
  const [zerarId, setZerarId] = useParametroUrl('zerar')
  const [zerando, setZerando] = useState<string | null>(null)
  const [erroZerar, setErroZerar] = useState<{ id: string; mensagem: string } | null>(null)

  const ampliada = cameras.find(c => c.id === ampliadaId) ?? null
  const paraZerar = cameras.find(c => c.id === zerarId) ?? null

  async function zerar(camera: SituacaoCameraDto) {
    setZerarId(null)
    setZerando(camera.id)
    setErroZerar(null)
    try {
      await visaoService.zerar(camera.id)
      atualizar()
    } catch (e) {
      setErroZerar({ id: camera.id, mensagem: mensagemErro(e, 'Não foi possível zerar os contadores.') })
    } finally {
      setZerando(null)
    }
  }

  if (!linhaId) return <div className="p-4"><SemCameras temLinha={false} /></div>
  if (carregando) return <div className="p-10 flex justify-center"><Carregando tamanho={28} /></div>

  return (
    <div className="p-4 flex flex-col gap-3">
      {erro && (
        <div className="bg-red-50 dark:bg-red-950 border border-red-200 dark:border-red-800 px-3 py-2 text-xs text-red-600 dark:text-red-400">{erro}</div>
      )}

      {cameras.length === 0 && !erro && <SemCameras temLinha />}

      <div className="grid grid-cols-1 xl:grid-cols-2 min-[1900px]:grid-cols-3 gap-3">
        {cameras.map(camera => (
          <section key={camera.id} className={cardBase}>
            <div className={cardHeader}>
              <div className="min-w-0">
                <p className="text-sm font-medium text-texto truncate">{camera.nome ?? camera.codigo}</p>
                <p className="text-[10px] text-texto-3 truncate">
                  {posicaoNaLinha(camera.depoisDaMaquina)}{camera.nome ? ` · ${camera.codigo}` : ''}
                </p>
              </div>
              <Situacao camera={camera} />
            </div>

            <FotoCamera camera={camera} onAmpliar={() => setAmpliadaId(camera.id)} />

            <div className="border-t border-borda">
              <Contadores camera={camera} />
            </div>

            <div className="px-4 py-2.5 border-t border-borda flex items-center justify-between gap-3">
              <div className="text-[10px] text-texto-3 min-w-0">
                <p className="truncate">Última leitura: {camera.ultimaLeituraEm ? tempoDesde(camera.recebidaEm) : '—'}</p>
                {camera.zeradoEm && (
                  <p className="truncate">Zerado por {camera.zeradoPor ?? '—'} em {dataHora(camera.zeradoEm)}</p>
                )}
              </div>
              {podeZerar && camera.temCamera && (
                <button onClick={() => setZerarId(camera.id)} disabled={zerando === camera.id} className={`${btnDangerSm} flex-shrink-0`}>
                  {zerando === camera.id ? 'Zerando...' : 'Zerar'}
                </button>
              )}
            </div>

            {erroZerar?.id === camera.id && (
              <div className="px-4 py-2 border-t border-red-200 dark:border-red-800 bg-red-50 dark:bg-red-950 text-xs text-red-600 dark:text-red-400">
                {erroZerar.mensagem}
              </div>
            )}
          </section>
        ))}
      </div>

      <ConfirmModal
        open={paraZerar !== null}
        titulo="Zerar contadores"
        mensagem={paraZerar
          ? `Zerar os contadores da câmera ${paraZerar.nome ?? paraZerar.codigo}? A contagem recomeça do zero no sistema de visão. O que já foi contado continua nas estatísticas.`
          : ''}
        onConfirmar={() => paraZerar && zerar(paraZerar)}
        onCancelar={() => setZerarId(null)}
      />

      {ampliada && (
        <div className={modalOverlay} onClick={() => setAmpliadaId(null)}>
          <div className={`${modalPanel} w-[min(92vw,calc((92vh-9rem)*16/9))]`} onClick={e => e.stopPropagation()}>
            <div className={`${modalHeader} flex items-center justify-between gap-3`}>
              <div className="min-w-0">
                <p className={modalTitle}>{ampliada.nome ?? ampliada.codigo}</p>
                <p className={modalSubtitle}>{posicaoNaLinha(ampliada.depoisDaMaquina)} · {ampliada.codigo}</p>
              </div>
              <div className="flex items-center gap-3 flex-shrink-0">
                <Situacao camera={ampliada} />
                <button onClick={() => setAmpliadaId(null)} className={btnSecondarySm}>Fechar</button>
              </div>
            </div>
            <FotoCamera camera={ampliada} />
            <div className="border-t border-borda">
              <Contadores camera={ampliada} />
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
