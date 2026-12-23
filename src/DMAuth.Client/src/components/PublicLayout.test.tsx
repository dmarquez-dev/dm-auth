import { describe, it, expect, vi, afterEach } from 'vitest'
import { screen, within } from '@testing-library/react'
import { Route, Routes } from 'react-router-dom'
import { PublicLayout } from './PublicLayout'
import { SplitScreen } from './SplitScreen'
import { renderWithProviders } from '../test/renderWithProviders'

const setup = (url = '/login') =>
  renderWithProviders(
    <Routes>
      <Route element={<PublicLayout />}>
        <Route path="/login" element={<p>Login content</p>} />
        <Route path="/register" element={<p>Register content</p>} />
      </Route>
    </Routes>,
    { initialEntries: [url] }
  )

describe('PublicLayout', () => {
  afterEach(() => { vi.unstubAllEnvs() })

  it('renders the DM Auth brand header', () => {
    setup()
    expect(screen.getByRole('img', { name: 'DM Auth' })).toBeInTheDocument()
  })

  it('reads "DM" then "Auth" in the circles and has no other "DM Auth" text', () => {
    setup()
    const art = screen.getByRole('img', { name: 'DM Auth' })
    expect(within(art).getAllByText(/./).map(text => text.textContent)).toEqual(['DM', 'Auth'])
    expect(screen.queryByText(/DM Auth/)).not.toBeInTheDocument()
  })

  it.each(['/login', '/register'])('draws three request lines and no other line on %s', url => {
    setup(url)
    const art = screen.getByRole('img', { name: 'DM Auth' })
    expect(within(art).getAllByTestId(/^line-/).map(line => line.dataset.testid)).toEqual([
      'line-request',
      'line-request',
      'line-request',
    ])
    expect(within(art).getAllByText(/./).map(text => text.textContent)).toEqual(['DM', 'Auth'])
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

describe('SplitScreen', () => {
  it('shows the "DM Auth" wordmark by default', () => {
    renderWithProviders(<SplitScreen art={<p>Art</p>}>Content</SplitScreen>)
    expect(screen.getByText('DM Auth')).toBeInTheDocument()
  })
})
