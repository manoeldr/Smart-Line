import { useState, useEffect } from 'react'
import { Routes, Route, Navigate, useLocation } from 'react-router-dom'
import Layout from './components/layout/Layout'
import ProtectedRoute from './components/layout/ProtectedRoute'
import Overview from './pages/overview'
import Login from './pages/login'
import Medicao from './pages/medicao'
import Configuracao from './pages/configuracao'
import Dashboard from './pages/dashboard'
import Ativacao from './pages/ativacao'
import Desenvolvedor from './pages/desenvolvedor'
import Relatorios from './pages/relatorios'
import PainelFabrica from './pages/painel'
import VisaoEstatisticas from './pages/visao/Estatisticas'
import VisaoImagem from './pages/visao/Imagem'
import { licencaService } from './services/licencaService'
import { noDesktop } from './utils/desktop'
import Carregando from './components/Carregando'

// Quem abriu a tela digitando o endereço do servidor no navegador cai no painel de fábrica,
// sem login. Dentro do aplicativo (o servidor e as estações) e no localhost (o próprio servidor
// e o npm run dev) o sistema abre normal, no login — é o que distingue "alguém da rede olhando a
// produção" de "alguém operando o sistema".
function deveAbrirNoPainel(): boolean {
  if (noDesktop()) return false
  const maquina = window.location.hostname
  return maquina !== 'localhost' && maquina !== '127.0.0.1' && maquina !== '[::1]' && maquina !== '::1'
}

// Área da tela, para a cor de destaque (ver index.css): Configurações em cinza, Área do
// Desenvolvedor em vermelho, o resto (operacional, login, ativação) em preto.
function areaDaRota(caminho: string): 'operacional' | 'configuracao' | 'desenvolvedor' {
  if (caminho.startsWith('/configuracao')) return 'configuracao'
  if (caminho.startsWith('/desenvolvedor')) return 'desenvolvedor'
  return 'operacional'
}

export default function Router() {
  const { pathname } = useLocation()
  useEffect(() => {
    document.documentElement.dataset.area = areaDaRota(pathname)
  }, [pathname])

  // Verifica se essa máquina está licenciada antes de renderizar qualquer rota —
  // se não estiver, mostra a tela de ativação no lugar de tudo (inclusive o login).
  const [verificando, setVerificando] = useState(true)
  const [licencaAtiva, setLicencaAtiva] = useState(false)
  const [macAddress, setMacAddress] = useState('')

  async function verificarLicenca() {
    try {
      const status = await licencaService.getStatus()
      setLicencaAtiva(status.ativa)
      setMacAddress(status.macAddress)
    } catch {
      setLicencaAtiva(false)
    } finally {
      setVerificando(false)
    }
  }

  useEffect(() => {
    verificarLicenca()
  }, [])

  if (verificando) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-fundo">
        <Carregando tamanho={32} />
      </div>
    )
  }

  if (!licencaAtiva) {
    return <Ativacao macAddress={macAddress} onAtivado={verificarLicenca} />
  }

  // Endereço do servidor digitado no navegador: o painel é a tela inicial. As outras rotas
  // seguem acessíveis para quem entrar pelo link "Entrar" do painel.
  if (pathname === '/' && deveAbrirNoPainel()) {
    return <Navigate to="/painel" replace />
  }

  return (
    <Routes>
      <Route path="/painel" element={<PainelFabrica />} />
      <Route path="/login" element={<Login />} />
      <Route element={<ProtectedRoute />}>
        <Route path="/" element={<Layout />}>
          <Route index element={<Navigate to="/overview" replace />} />
          <Route path="overview" element={<Overview />} />
          <Route path="medicao" element={<Medicao />} />
          <Route path="dashboard" element={<Dashboard />} />
          <Route path="relatorios" element={<Relatorios />} />
          <Route path="visao" element={<Navigate to="/visao/imagem" replace />} />
          <Route path="visao/estatisticas" element={<VisaoEstatisticas />} />
          <Route path="visao/imagem" element={<VisaoImagem />} />
          <Route path="configuracao" element={<Configuracao />} />
          <Route path="desenvolvedor" element={<Desenvolvedor />} />
        </Route>
      </Route>
    </Routes>
  )
}