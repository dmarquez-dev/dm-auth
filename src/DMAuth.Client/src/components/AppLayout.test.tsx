import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { Outlet } from 'react-router-dom'
import { AppLayout } from './AppLayout'
import { renderWithProviders } from '../test/renderWithProviders'
import { authApi } from '../api/authApi'
import type { User } from '../types/auth'

vi.mock('../api/authApi', () => ({
  authApi: {
    me: vi.fn(() => new Promise(() => {})),
    login: vi.fn(),
    logout: vi.fn(() => Promise.resolve({ data: undefined })),
    register: vi.fn(),
  },
}))

const testUser: User = {
  userId: 'u1',
  username: 'alice',
  email: 'alice@test.com',
  displayName: 'Alice',
  emailVerified: true,
}

const setup = () =>
  renderWithProviders(
    <Routes>
      <Route element={<AppLayout />}>
        <Route path="/dashboard" element={<Outlet />} />
      </Route>
    </Routes>,
    { initialEntries: ['/dashboard'], user: testUser }
  )

const getMainNav = () => within(screen.getByRole('navigation', { name: 'Main' }))

describe('AppLayout', () => {
  beforeEach(() => { vi.clearAllMocks() })
  afterEach(() => { vi.unstubAllEnvs() })

  it('renders the DM Auth brand name', () => {
    setup()
    expect(getMainNav().getByText('DM Auth')).toBeInTheDocument()
  })

  it('renders nav links for Dashboard, Clients, and Profile', () => {
    setup()
    expect(screen.getByRole('link', { name: /dashboard/i })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /clients/i })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /profile/i })).toBeInTheDocument()
  })

  it('renders a Connected apps nav link that points to /connected-apps', () => {
    setup()
    expect(screen.getByRole('link', { name: 'Connected apps' })).toHaveAttribute('href', '/connected-apps')
  })

  it.each([
    { name: 'Dashboard', href: '/dashboard' },
    { name: 'Clients', href: '/clients' },
    { name: 'Connected apps', href: '/connected-apps' },
    { name: 'Profile', href: '/profile' },
  ])('links $name to $href inside the main navigation', ({ name, href }) => {
    setup()
    expect(getMainNav().getByRole('link', { name })).toHaveAttribute('href', href)
  })

  it('marks only the link of the current page as current', () => {
    setup()
    expect(getMainNav().getByRole('link', { current: 'page' })).toHaveTextContent('Dashboard')
  })

  it('shows the fallback app version in the footer when no build version is set', () => {
    vi.stubEnv('VITE_APP_VERSION', '')
    setup()
    expect(within(screen.getByRole('contentinfo')).getByText('Version 1.0.0-dev')).toBeInTheDocument()
  })

  it('shows the authenticated user email once in the main navigation', () => {
    setup()
    expect(getMainNav().getAllByText(testUser.email)).toHaveLength(1)
  })

  it('calls authApi.logout when the Sign out button is clicked', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.logout).mockResolvedValueOnce({ data: undefined } as never)
    setup()
    await user.click(getMainNav().getByRole('button', { name: /sign out/i }))
    expect(authApi.logout).toHaveBeenCalledOnce()
  })
})
