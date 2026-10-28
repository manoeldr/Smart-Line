import { createContext, useContext, useState, useEffect, type ReactNode } from 'react'
import { situacaoDesktop, pedirAoDesktop } from '../utils/desktop'

type Theme = 'light' | 'dark'

interface ThemeContextType {
  theme: Theme
  toggleTheme: () => void
}

const ThemeContext = createContext<ThemeContextType | null>(null)

// eslint-disable-next-line react-refresh/only-export-components
export function useTheme() {
  const ctx = useContext(ThemeContext)
  if (!ctx) throw new Error('useTheme deve ser usado dentro de ThemeProvider')
  return ctx
}

// O tema escolhido fica guardado neste navegador (F5 e próximas visitas voltam nele). O
// index.html aplica a classe antes do React subir, para a tela não piscar clara.
// No programa instalado, o tema é do COMPUTADOR (o aplicativo guarda e informa em
// window.smartlineDesktop.tema): o localStorage é por endereço, e sem isso a estação mudava
// de tema ao conectar a um servidor.
const CHAVE_TEMA = 'smartline.tema'

function temaGuardado(): Theme {
  const doComputador = situacaoDesktop()?.tema
  if (doComputador === 'dark' || doComputador === 'light') return doComputador
  try {
    return localStorage.getItem(CHAVE_TEMA) === 'dark' ? 'dark' : 'light'
  } catch {
    return 'light'
  }
}

export function ThemeProvider({ children }: { children: ReactNode }) {
  const [theme, setTheme] = useState<Theme>(temaGuardado)

  useEffect(() => {
    document.documentElement.classList.toggle('dark', theme === 'dark')
    try { localStorage.setItem(CHAVE_TEMA, theme) } catch { /* sem armazenamento: só não lembra */ }
  }, [theme])

  function toggleTheme() {
    setTheme(prev => {
      const novo = prev === 'light' ? 'dark' : 'light'
      pedirAoDesktop({ tipo: 'salvarTema', tema: novo })
      return novo
    })
  }

  return (
    <ThemeContext.Provider value={{ theme, toggleTheme }}>
      {children}
    </ThemeContext.Provider>
  )
}