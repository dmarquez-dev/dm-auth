import type { ReactNode } from 'react'

import { useQueryClient, useQuery } from '@tanstack/react-query'
import { isAxiosError } from 'axios'

import { authApi } from '../api/authApi'
import { AuthContext } from './AuthContext'

interface AuthProviderProps {
  children: ReactNode
}

export function AuthProvider({ children }: AuthProviderProps) {
  const queryClient = useQueryClient()

  const { data: user = null, isLoading } = useQuery({
    queryKey: ['auth', 'me'],
    queryFn: () => authApi.me().then(response => response.data),
    retry: false,
    staleTime: 5 * 60 * 1000,
  })

  const logout = async () => {
    try {
      await authApi.logout()
    } catch (error) {
      // A 401 means the session is already over, so the user is signed out. Going on to
      // /login also replaces the returnUrl address the apiClient interceptor has just set:
      // someone who asked to leave needs no way back.
      if (!isAxiosError(error) || error.response?.status !== 401) throw error
    }
    queryClient.clear()
    window.location.href = '/login'
  }

  return (
    <AuthContext value={{
      user,
      isAuthenticated: user !== null,
      isLoading,
      logout,
    }}>
      {children}
    </AuthContext>
  )
}
