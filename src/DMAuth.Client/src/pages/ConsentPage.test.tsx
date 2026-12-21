import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { act, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { ConsentPage } from './ConsentPage'
import { renderWithProviders } from '../test/renderWithProviders'
import { consentApi } from '../api/consentApi'
import type { User } from '../types/auth'

vi.mock('../api/consentApi', () => ({
  consentApi: {
    getAntiforgeryToken: vi.fn(),
    getConsentClient: vi.fn(),
  },
}))

vi.mock('../api/authApi', () => ({
  authApi: {
    me: vi.fn(() => new Promise(() => {})),
    login: vi.fn(),
    logout: vi.fn(),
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

const VALID_PARAMS =
  '?client_id=my-app' +
  '&redirect_uri=http%3A%2F%2Flocalhost%2Fcb' +
  '&scope=openid%20profile' +
  '&state=abc123' +
  '&code_challenge=challenge' +
  '&code_challenge_method=S256'

const ANTIFORGERY_TOKEN = { fieldName: '__RequestVerificationToken', token: 'tok-123' }

const setup = (url: string, user: User | null | undefined = testUser) =>
  renderWithProviders(
    <Routes>
      <Route path="/consent" element={<ConsentPage />} />
      <Route path="/login" element={<p>Login page</p>} />
    </Routes>,
    { initialEntries: [url], user }
  )

describe('ConsentPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    vi.mocked(consentApi.getAntiforgeryToken).mockResolvedValue({ data: ANTIFORGERY_TOKEN } as never)
    vi.mocked(consentApi.getConsentClient).mockResolvedValue({ data: { clientName: 'My Application' } } as never)
  })
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
    vi.unstubAllEnvs()
  })

  it('posts the approve form to the API base URL when VITE_API_BASE_URL is set', () => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test/')
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByRole('form', { name: /approve access/i }))
      .toHaveAttribute('action', 'https://api.example.test/connect/consent')
  })

  it('posts the approve form to /connect/consent when VITE_API_BASE_URL is unset', () => {
    vi.stubEnv('VITE_API_BASE_URL', undefined)
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByRole('form', { name: /approve access/i }))
      .toHaveAttribute('action', '/connect/consent')
  })

  it('redirects to /login when the user is not authenticated', () => {
    setup(`/consent${VALID_PARAMS}`, null)
    expect(screen.getByText('Login page')).toBeInTheDocument()
  })

  it('shows an error message when required OAuth params are missing', () => {
    setup('/consent?client_id=only', testUser)
    expect(screen.getByText(/invalid authorization request/i)).toBeInTheDocument()
  })

  it('labels the requester "An application" and never the client ID on first render', () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByText('An application')).toBeInTheDocument()
    expect(screen.queryByText(/my-app/)).toBeNull()
  })

  it('renders the requested scopes', () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getAllByText('OpenID').length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('Verify your identity')).toBeInTheDocument()
    expect(screen.getByText('Profile')).toBeInTheDocument()
    expect(screen.getByText('Read your display name and username')).toBeInTheDocument()
  })

  it('renders the Allow access and Deny buttons', () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByRole('button', { name: /allow access/i })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /deny/i })).toBeInTheDocument()
  })

  it('shows the authenticated user display name', () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByText('Alice')).toBeInTheDocument()
  })

  it('fetches the antiforgery token exactly once for an authenticated user', async () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    const allowButton = screen.getByRole('button', { name: /allow access/i })
    await waitFor(() => expect(allowButton).toBeEnabled())
    expect(consentApi.getAntiforgeryToken).toHaveBeenCalledTimes(1)
  })

  it('navigates an unauthenticated user to /login without fetching the antiforgery token', async () => {
    setup(`/consent${VALID_PARAMS}`, null)
    expect(await screen.findByText('Login page')).toBeInTheDocument()
    expect(consentApi.getAntiforgeryToken).not.toHaveBeenCalled()
  })

  it('puts the antiforgery token in the approve form under its field name', async () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    const approveForm = screen.getByRole('form', { name: /approve access/i })
    await waitFor(() =>
      expect(approveForm).toHaveFormValues({ __RequestVerificationToken: 'tok-123' }))
  })

  it('posts the deny form to the API deny endpoint', () => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test/')
    setup(`/consent${VALID_PARAMS}`, testUser)
    const denyForm = screen.getByRole('form', { name: /deny access/i })
    expect(denyForm).toHaveAttribute('action', 'https://api.example.test/connect/consent/deny')
    expect(denyForm).toHaveAttribute('method', 'post')
  })

  it('submits client_id, redirect_uri, state and the antiforgery token with the deny form', async () => {
    setup(`/consent${VALID_PARAMS}`, testUser)
    const denyForm = screen.getByRole('form', { name: /deny access/i })
    await waitFor(() =>
      expect(denyForm).toHaveFormValues({
        client_id: 'my-app',
        redirect_uri: 'http://localhost/cb',
        state: 'abc123',
        __RequestVerificationToken: 'tok-123',
      }))
  })

  it('clicking Deny never assigns window.location.href', async () => {
    const user = userEvent.setup()
    let navigatedTo = ''
    vi.stubGlobal('location', {
      pathname: '/consent',
      search: VALID_PARAMS,
      get href() { return navigatedTo },
      set href(v: string) { navigatedTo = v },
    })

    setup(`/consent${VALID_PARAMS}`, testUser)
    const denyButton = screen.getByRole('button', { name: /deny/i })
    await waitFor(() => expect(denyButton).toBeEnabled())
    await user.click(denyButton)

    expect(navigatedTo).toBe('')
  })

  it('disables the Allow access button while the antiforgery token is loading', () => {
    vi.mocked(consentApi.getAntiforgeryToken).mockReturnValueOnce(new Promise(() => {}))
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByRole('button', { name: /allow access/i })).toBeDisabled()
  })

  it('disables the Deny button while the antiforgery token is loading', () => {
    vi.mocked(consentApi.getAntiforgeryToken).mockReturnValueOnce(new Promise(() => {}))
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(screen.getByRole('button', { name: /deny/i })).toBeDisabled()
  })

  it('shows an alert when the antiforgery token cannot be fetched', async () => {
    vi.mocked(consentApi.getAntiforgeryToken).mockRejectedValueOnce(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(await screen.findByRole('alert')).toBeInTheDocument()
  })

  it('disables the Allow access button when the antiforgery token cannot be fetched', async () => {
    vi.mocked(consentApi.getAntiforgeryToken).mockRejectedValueOnce(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await screen.findByRole('alert')
    expect(screen.getByRole('button', { name: /allow access/i })).toBeDisabled()
  })

  it('disables the Deny button when the antiforgery token cannot be fetched', async () => {
    vi.mocked(consentApi.getAntiforgeryToken).mockRejectedValueOnce(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await screen.findByRole('alert')
    expect(screen.getByRole('button', { name: /deny/i })).toBeDisabled()
  })

  it('shows the client name and no client ID text once the name is fetched', async () => {
    vi.mocked(consentApi.getConsentClient).mockResolvedValueOnce({ data: { clientName: 'Acme Portal' } } as never)
    setup(`/consent${VALID_PARAMS}`, testUser)
    expect(await screen.findByText('Acme Portal')).toBeInTheDocument()
    expect(screen.queryByText('Client ID: my-app')).toBeNull()
    expect(screen.queryByText('my-app')).toBeNull()
    expect(screen.queryByText(/my-app/)).toBeNull()
    expect(consentApi.getConsentClient).toHaveBeenCalledWith('my-app')
  })

  it('labels the requester "An application" when the client name is not found', async () => {
    vi.useFakeTimers()
    const notFound = Object.assign(new Error('Request failed with status code 404'), {
      isAxiosError: true,
      response: { status: 404, data: { message: 'Client not found.' } },
    })
    vi.mocked(consentApi.getConsentClient).mockRejectedValueOnce(notFound)
    setup(`/consent${VALID_PARAMS}`, testUser)
    await act(() => vi.runAllTimersAsync())
    expect(consentApi.getConsentClient).toHaveBeenCalledWith('my-app')
    expect(screen.getByText('An application')).toBeInTheDocument()
    expect(screen.queryByText(/my-app/)).toBeNull()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('labels the requester "An application" when the client name cannot be fetched', async () => {
    vi.useFakeTimers()
    vi.mocked(consentApi.getConsentClient).mockRejectedValueOnce(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await act(() => vi.runAllTimersAsync())
    expect(consentApi.getConsentClient).toHaveBeenCalledWith('my-app')
    expect(screen.getByText('An application')).toBeInTheDocument()
    expect(screen.queryByText(/my-app/)).toBeNull()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('labels the requester "An application" and enables the Allow access and Deny buttons while the client name is still loading', async () => {
    vi.useFakeTimers()
    vi.mocked(consentApi.getConsentClient).mockReturnValueOnce(new Promise(() => {}))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await act(() => vi.runAllTimersAsync())
    expect(screen.getByText('An application')).toBeInTheDocument()
    expect(screen.queryByText(/my-app/)).toBeNull()
    expect(screen.getByRole('button', { name: /allow access/i })).toBeEnabled()
    expect(screen.getByRole('button', { name: /deny/i })).toBeEnabled()
  })

  it('enables the Allow access and Deny buttons when the client name cannot be fetched', async () => {
    vi.useFakeTimers()
    vi.mocked(consentApi.getConsentClient).mockRejectedValueOnce(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await act(() => vi.runAllTimersAsync())
    expect(consentApi.getConsentClient).toHaveBeenCalledWith('my-app')
    expect(screen.getByRole('button', { name: /allow access/i })).toBeEnabled()
    expect(screen.getByRole('button', { name: /deny/i })).toBeEnabled()
  })

  it('navigates an unauthenticated user to /login without fetching the client name', async () => {
    setup(`/consent${VALID_PARAMS}`, null)
    expect(await screen.findByText('Login page')).toBeInTheDocument()
    expect(consentApi.getConsentClient).not.toHaveBeenCalled()
  })

  it('does not fetch the client name when the client_id parameter is missing', async () => {
    vi.useFakeTimers()
    setup('/consent?redirect_uri=http%3A%2F%2Flocalhost%2Fcb&scope=openid&state=abc123', testUser)
    await act(() => vi.runAllTimersAsync())
    expect(screen.getByText(/invalid authorization request/i)).toBeInTheDocument()
    expect(consentApi.getConsentClient).not.toHaveBeenCalled()
  })
})
