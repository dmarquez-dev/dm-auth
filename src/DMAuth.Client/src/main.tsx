import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { z } from 'zod'
import { App } from './App.tsx'
import { AuthProvider } from './auth/AuthProvider.tsx'
import './index.css'

// The production Content-Security-Policy forbids eval. Without this, zod tests for eval when the
// first object schema parses, and the browser reports that test as a violation.
z.config({ jitless: true })

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      refetchOnWindowFocus: false,
    },
  },
})

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <App />
      </AuthProvider>
    </QueryClientProvider>
  </StrictMode>,
)
