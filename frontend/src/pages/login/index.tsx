// Tela de login. Não usa o Layout padrão (sem sidebar/topbar), é uma página isolada.
// "Esqueci minha senha": o banco é local, sem internet — o usuário mostra ao suporte o login e o
// MAC deste computador (o mesmo da ativação), recebe o código do dia e define a senha nova aqui.
import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../../contexts/AuthContext'
import { authService } from '../../services/authService'
import { licencaService } from '../../services/licencaService'
import { CHAVE_VOLTAR_APOS_LOGIN, ehFalhaDeRede, mensagemErro } from '../../services/api'
import { btnPrimary, btnSecondary } from '../../styles/buttons'
import { inputMdFull, label } from '../../styles/inputs'
import Logo from '../../components/Logo'

export default function Login() {
  const { login } = useAuth()
  const navigate = useNavigate()
  const [form, setForm] = useState({ login: '', senha: '' })
  const [erro, setErro] = useState<string | null>(null)
  // Veio de uma sessão expirada (o login vale 8 h): avisa e, ao entrar, volta para onde estava.
  const [expirou] = useState(() => new URLSearchParams(window.location.search).get('expirou') === '1')
  const [loading, setLoading] = useState(false)

  // Esqueci minha senha
  const [recuperando, setRecuperando] = useState(false)
  const [mac, setMac] = useState<string | null>(null)
  const [rec, setRec] = useState({ codigo: '', novaSenha: '', confirmacao: '' })
  const [erroRec, setErroRec] = useState<string | null>(null)
  const [salvandoRec, setSalvandoRec] = useState(false)
  const [senhaTrocada, setSenhaTrocada] = useState(false)

  useEffect(() => {
    if (!recuperando || mac) return
    licencaService.getStatus().then(s => setMac(s.macAddress)).catch(() => setMac(''))
  }, [recuperando, mac])

  function abrirRecuperacao() {
    setRecuperando(true)
    setErro(null)
    setErroRec(null)
    setSenhaTrocada(false)
    setRec({ codigo: '', novaSenha: '', confirmacao: '' })
  }

  async function handleRecuperar(e: React.FormEvent) {
    e.preventDefault()
    setErroRec(null)
    if (rec.novaSenha.length < 4) { setErroRec('A senha nova precisa ter pelo menos 4 caracteres.'); return }
    if (rec.novaSenha !== rec.confirmacao) { setErroRec('A confirmação não confere com a senha nova.'); return }
    setSalvandoRec(true)
    try {
      await authService.recuperarSenha({ login: form.login.trim(), codigo: rec.codigo.trim(), novaSenha: rec.novaSenha })
      setSenhaTrocada(true)
      setRecuperando(false)
      setForm(f => ({ ...f, senha: '' }))
    } catch (err: unknown) {
      setErroRec(ehFalhaDeRede(err) ? 'Não foi possível conectar ao servidor' : mensagemErro(err, 'Código de recuperação inválido.'))
    } finally {
      setSalvandoRec(false)
    }
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault()
    setErro(null)
    setLoading(true)
    try {
      const res = await authService.login(form)
      localStorage.setItem('token', res.token)
      login(res.token, res.usuario)
      let voltar: string | null = null
      try {
        voltar = sessionStorage.getItem(CHAVE_VOLTAR_APOS_LOGIN)
        sessionStorage.removeItem(CHAVE_VOLTAR_APOS_LOGIN)
      } catch { /* sem armazenamento */ }
      navigate(voltar && voltar.startsWith('/') && !voltar.startsWith('/login') ? voltar : '/overview', { replace: true })
    } catch (err: unknown) {
      // A resposta do servidor é técnica; para quem está entrando basta saber o que houve.
      setErro(ehFalhaDeRede(err) ? 'Não foi possível conectar ao servidor' : 'Usuário ou senha incorretos')
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="min-h-screen bg-fundo flex items-center justify-center p-4">
      <div className="w-full max-w-sm">
        <div className="flex items-center gap-3 mb-8 justify-center">
          <Logo tamanho={40} />
          <div>
            <p className="text-lg font-medium text-texto">Smart Line Scan</p>
            <p className="text-xs text-texto-2">Sanmartin</p>
          </div>
        </div>
        <div className="bg-superficie border border-borda rounded-xl p-6">
          <h1 className="text-sm font-medium text-texto mb-5">{recuperando ? 'Recuperar a senha' : 'Entrar na sua conta'}</h1>
          {senhaTrocada && !recuperando && (
            <p className="text-xs text-green-700 dark:text-green-400 bg-green-50 dark:bg-green-950 px-3 py-2 rounded-sm mb-4">
              Senha trocada. Entre com a senha nova.
            </p>
          )}
          {recuperando ? (
            <form onSubmit={handleRecuperar} className="flex flex-col gap-4">
              <p className="text-xs text-texto-2">
                Informe ao suporte o seu login e o código deste computador abaixo. Eles mandam o <strong>código de recuperação</strong>, que vale só hoje.
              </p>
              <div className="flex flex-col gap-1.5">
                <label className={label}>Login</label>
                <input
                  type="text"
                  value={form.login}
                  onChange={e => setForm(f => ({ ...f, login: e.target.value }))}
                  placeholder="seu.login"
                  required
                  className={`${inputMdFull} rounded-sm`}
                />
              </div>
              <div className="flex flex-col gap-1.5">
                <label className={label}>Código deste computador</label>
                <p className="font-mono text-sm text-texto select-all bg-superficie-2 px-3 py-2 rounded-sm">
                  {mac === null ? 'consultando...' : mac === '' ? 'não disponível' : mac.match(/.{1,2}/g)?.join('-')}
                </p>
              </div>
              <div className="flex flex-col gap-1.5">
                <label className={label}>Código de recuperação</label>
                <input
                  type="text"
                  value={rec.codigo}
                  onChange={e => setRec(r => ({ ...r, codigo: e.target.value }))}
                  placeholder="XXXX-XXXX-XXXX-XXXX-XXXX-XXXX"
                  required
                  autoComplete="off"
                  className={`${inputMdFull} rounded-sm font-mono`}
                />
              </div>
              <div className="flex flex-col gap-1.5">
                <label className={label}>Senha nova</label>
                <input type="password" value={rec.novaSenha} onChange={e => setRec(r => ({ ...r, novaSenha: e.target.value }))} required className={`${inputMdFull} rounded-sm`} />
              </div>
              <div className="flex flex-col gap-1.5">
                <label className={label}>Confirme a senha nova</label>
                <input type="password" value={rec.confirmacao} onChange={e => setRec(r => ({ ...r, confirmacao: e.target.value }))} required className={`${inputMdFull} rounded-sm`} />
              </div>
              {erroRec && (
                <p className="text-xs text-red-500 bg-red-50 dark:bg-red-950 px-3 py-2 rounded-sm">{erroRec}</p>
              )}
              <button type="submit" disabled={salvandoRec} className={`${btnPrimary} w-full rounded-sm`}>
                {salvandoRec ? 'Salvando...' : 'Trocar a senha'}
              </button>
              <button type="button" onClick={() => setRecuperando(false)} disabled={salvandoRec} className={`${btnSecondary} w-full rounded-sm`}>
                Voltar
              </button>
            </form>
          ) : (
          <>
          {expirou && (
            <p className="text-xs text-amber-700 dark:text-amber-400 bg-amber-50 dark:bg-amber-950 px-3 py-2 rounded-sm mb-4">
              Sua sessão expirou. Entre de novo para continuar de onde parou.
            </p>
          )}
          <form onSubmit={handleSubmit} className="flex flex-col gap-4">
            <div className="flex flex-col gap-1.5">
              <label className={label}>Login</label>
              <input
                type="text"
                value={form.login}
                onChange={e => setForm(f => ({ ...f, login: e.target.value }))}
                placeholder="seu.login"
                required
                className={`${inputMdFull} rounded-sm`}
              />
            </div>
            <div className="flex flex-col gap-1.5">
              <label className={label}>Senha</label>
              <input
                type="password"
                value={form.senha}
                onChange={e => setForm(f => ({ ...f, senha: e.target.value }))}
                placeholder="••••••••"
                required
                className={`${inputMdFull} rounded-sm`}
              />
            </div>
            {erro && (
              <p className="text-xs text-red-500 bg-red-50 dark:bg-red-950 px-3 py-2 rounded-sm">
                {erro}
              </p>
            )}
            <button type="submit" disabled={loading} className={`${btnPrimary} w-full rounded-sm`}>
              {loading ? 'Entrando...' : 'Entrar'}
            </button>
            <button type="button" onClick={abrirRecuperacao} className="text-xs text-texto-3 hover:text-texto self-center">
              Esqueci minha senha
            </button>
          </form>
          </>
          )}
        </div>
      </div>
    </div>
  )
}