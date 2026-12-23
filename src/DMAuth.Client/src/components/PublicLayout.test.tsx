import { describe, it, expect, vi, afterEach } from 'vitest'
import { screen, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { PublicLayout } from './PublicLayout'
import { renderWithProviders } from '../test/renderWithProviders'

const setup = () =>
  renderWithProviders(
    <Routes>
      <Route element={<PublicLayout />}>
        <Route path="/login" element={<p>Login content</p>} />
      </Route>
    </Routes>,
    { initialEntries: ['/login'] }
  )

describe('PublicLayout', () => {
  afterEach(() => { vi.unstubAllEnvs() })

  it('renders the DM Auth brand header', () => {
    setup()
    expect(screen.getByText('DM Auth')).toBeInTheDocument()
  })

  it('renders child route content inside the main area', () => {
    setup()
    expect(within(screen.getByRole('main')).getByText('Login content')).toBeInTheDocument()
  })

  it('shows the fallback app version below the form when no build version is set', () => {
    vi.stubEnv('VITE_APP_VERSION', '')
    setup()
    expect(within(screen.getByRole('main')).getByText('Version 1.0.0-dev')).toBeInTheDocument()
  })
})
