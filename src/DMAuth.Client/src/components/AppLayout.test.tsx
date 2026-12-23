import { useState } from 'react'
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useQueryClient } from '@tanstack/react-query'
import { AxiosError, AxiosHeaders } from 'axios'
import type { InternalAxiosRequestConfig } from 'axios'
import { Route, Routes } from 'react-router-dom'
import { AppLayout } from './AppLayout'
import { renderWithProviders } from '../test/renderWithProviders'
import { authApi } from '../api/authApi'
import { apiClient } from '../api/client'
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

// The page inside the layout. Its button reads the signed-in user straight from the query
// cache, because the email in the layout stays on screen after the cache is cleared.
const CachePage = () => {
  const queryClient = useQueryClient()
  const [cachedEmail, setCachedEmail] = useState('not read')
  const handleRead = () =>
    setCachedEmail(queryClient.getQueryData<User>(['auth', 'me'])?.email ?? 'none')

  return (
    <>
      <button type="button" onClick={handleRead}>Read cache</button>
      <p>Cached email: {cachedEmail}</p>
    </>
  )
}

const setup = () =>
  renderWithProviders(
    <Routes>
      <Route element={<AppLayout />}>
        <Route path="/dashboard" element={<CachePage />} />
      </Route>
    </Routes>,
    { initialEntries: ['/dashboard'], user: testUser }
  )

const getMainNav = () => within(screen.getByRole('navigation', { name: 'Main' }))

const getSignOutButton = () => getMainNav().getByRole('button', { name: 'Sign out' })

const DASHBOARD_URL = 'http://localhost:3000/dashboard'

const SIGN_OUT_ERROR = 'Could not sign you out. Try again.'

const stubLocation = () => {
  const location = { pathname: '/dashboard', search: '', href: DASHBOARD_URL }
  vi.stubGlobal('location', location)
  return () => location.href
}

const httpError = (status: number, config?: InternalAxiosRequestConfig) =>
  new AxiosError(`Request failed with status code ${status}`, undefined, config, undefined, {
    status,
    statusText: '',
    data: undefined,
    headers: {},
    config: config ?? { headers: new AxiosHeaders() },
  })

describe('AppLayout', () => {
  // A reset also drops `Once` results a failed test left unused, and restores the defaults above.
  beforeEach(() => { vi.resetAllMocks() })
  afterEach(() => {
    vi.unstubAllEnvs()
    vi.unstubAllGlobals()
  })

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

  it.each([
    { label: 'an HTTP 500', error: httpError(500) },
    { label: 'a network error with no response', error: new AxiosError('Network Error', 'ERR_NETWORK') },
  ])('shows an alert when signing out fails with $label', async ({ error }) => {
    stubLocation()
    const user = userEvent.setup()
    vi.mocked(authApi.logout).mockRejectedValueOnce(error)
    setup()

    await user.click(getSignOutButton())

    expect(await screen.findByRole('alert')).toHaveTextContent(SIGN_OUT_ERROR)
  })

  it('keeps the query cache and the location when signing out fails', async () => {
    const getHref = stubLocation()
    const user = userEvent.setup()
    vi.mocked(authApi.logout).mockRejectedValueOnce(httpError(500))
    setup()

    await user.click(getSignOutButton())
    await screen.findByRole('alert')
    await user.click(screen.getByRole('button', { name: 'Read cache' }))

    expect(screen.getByText(`Cached email: ${testUser.email}`)).toBeInTheDocument()
    expect(getHref()).toBe(DASHBOARD_URL)
  })

  it('removes the alert while a second sign-out attempt is pending', async () => {
    stubLocation()
    const user = userEvent.setup()
    vi.mocked(authApi.logout)
      .mockRejectedValueOnce(httpError(500))
      .mockReturnValueOnce(new Promise(() => {}))
    setup()

    await user.click(getSignOutButton())
    await screen.findByRole('alert')
    await user.click(getSignOutButton())

    expect(authApi.logout).toHaveBeenCalledTimes(2)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('clears the query cache and goes to /login when a second sign-out attempt succeeds', async () => {
    const getHref = stubLocation()
    const user = userEvent.setup()
    vi.mocked(authApi.logout)
      .mockRejectedValueOnce(httpError(500))
      .mockResolvedValueOnce({ data: undefined } as never)
    setup()

    await user.click(getSignOutButton())
    await screen.findByRole('alert')
    await user.click(getSignOutButton())

    await waitFor(() => expect(getHref()).toBe('/login'))
    await user.click(screen.getByRole('button', { name: 'Read cache' }))
    expect(screen.getByText('Cached email: none')).toBeInTheDocument()
  })

  it('clears the query cache and goes to /login without an alert when signing out answers 401', async () => {
    const getHref = stubLocation()
    const user = userEvent.setup()
    // Sent through the real apiClient, so its interceptor sets the returnUrl address first.
    vi.mocked(authApi.logout).mockImplementationOnce(() =>
      apiClient.post<void>('/api/users/logout', undefined, {
        adapter: config => Promise.reject(httpError(401, config)),
      })
    )
    setup()

    await user.click(getSignOutButton())

    await waitFor(() => expect(getHref()).toBe('/login'))
    await user.click(screen.getByRole('button', { name: 'Read cache' }))
    expect(screen.getByText('Cached email: none')).toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
