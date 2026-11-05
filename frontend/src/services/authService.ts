import { api } from './api'
import type { Usuario } from '../types'

interface LoginRequest {
  login: string
  senha: string
}

interface LoginResponse {
  token: string
  usuario: Usuario
}

export const authService = {
  login: (data: LoginRequest) => api.post<LoginResponse>('/auth/login', data),
  // "Esqueci minha senha": o código do dia vem do suporte (gerado para este computador e este login)
  recuperarSenha: (data: { login: string; codigo: string; novaSenha: string }) => api.post<void>('/auth/recuperar-senha', data),
}
