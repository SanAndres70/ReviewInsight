import { createContext } from 'react'
import type { AuthResponse, LoginRequest, RegisterRequest, UserProfile } from '../../shared/types/api'

export interface AuthContextValue {
  accessToken: string | null
  currentUser: UserProfile | null
  isAuthenticated: boolean
  isAuthResolved: boolean
  login: (payload: LoginRequest) => Promise<AuthResponse>
  register: (payload: RegisterRequest) => Promise<AuthResponse>
  logout: () => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)
