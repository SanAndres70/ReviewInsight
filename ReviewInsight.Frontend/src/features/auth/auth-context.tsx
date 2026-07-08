import { useEffect, useState, type PropsWithChildren } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { apiClient } from '../../shared/api/client'
import type { AuthResponse, UserProfile } from '../../shared/types/api'
import { clearStoredAccessToken, getStoredAccessToken, setStoredAccessToken } from '../../shared/lib/storage'
import { AuthContext, type AuthContextValue } from './auth-context-definition'

export function AuthProvider({ children }: PropsWithChildren) {
  const queryClient = useQueryClient()
  const [accessToken, setAccessToken] = useState<string | null>(() => getStoredAccessToken())
  const [currentUser, setCurrentUser] = useState<UserProfile | null>(null)
  const [isAuthResolved, setIsAuthResolved] = useState(() => !getStoredAccessToken())

  useEffect(() => {
    let cancelled = false

    async function resolveUser() {
      if (!accessToken) {
        setCurrentUser(null)
        setIsAuthResolved(true)
        return
      }

      try {
        const user = await queryClient.fetchQuery({
          queryKey: ['auth', 'me', accessToken],
          queryFn: () => apiClient.getMe(accessToken),
          staleTime: 60_000,
        })

        if (!cancelled) {
          setCurrentUser(user)
          setIsAuthResolved(true)
        }
      } catch {
        if (!cancelled) {
          clearStoredAccessToken()
          setAccessToken(null)
          setCurrentUser(null)
          setIsAuthResolved(true)
        }
      }
    }

    void resolveUser()

    return () => {
      cancelled = true
    }
  }, [accessToken, queryClient])

  async function applyAuthResult(promise: Promise<AuthResponse>) {
    const response = await promise
    setStoredAccessToken(response.accessToken)
    setAccessToken(response.accessToken)
    setCurrentUser(response.user)
    setIsAuthResolved(true)
    queryClient.setQueryData(['auth', 'me', response.accessToken], response.user)
    return response
  }

  const value: AuthContextValue = {
    accessToken,
    currentUser,
    isAuthenticated: Boolean(accessToken && currentUser),
    isAuthResolved,
    login: (payload) => applyAuthResult(apiClient.login(payload)),
    register: (payload) => applyAuthResult(apiClient.register(payload)),
    logout: () => {
      clearStoredAccessToken()
      setAccessToken(null)
      setCurrentUser(null)
      setIsAuthResolved(true)
      void queryClient.invalidateQueries({ queryKey: ['auth'] })
    },
  }

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
