import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { act, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { Route, Routes } from 'react-router-dom'
import { ConsentPage } from './ConsentPage'
import { setupFakeTimerUser, stubReducedMotion } from '../test/motion'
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

const setup = (
  url: string,
  user: User | null | undefined = testUser,
  { keepDefaultQueryRetry = false }: { keepDefaultQueryRetry?: boolean } = {}
) =>
  renderWithProviders(
    <Routes>
      <Route path="/consent" element={<ConsentPage />} />
      <Route path="/login" element={<p>Login page</p>} />
    </Routes>,
    { initialEntries: [url], user, keepDefaultQueryRetry }
  )

// The art beside <main> shows the client's and the user's names as well.
const inMain = () => within(screen.getByRole('main'))

const HOLD_MS = 1000
/** Enough fake time for the mocked queries to answer. */
const SETTLE_MS = 50

const consentUrl = (scopes: string[]): string =>
  `/consent${VALID_PARAMS.replace('scope=openid%20profile', `scope=${encodeURIComponent(scopes.join(' '))}`)}`

const passTime = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds))

// jsdom does not implement form submission.
const stubFormSubmit = () => vi.spyOn(HTMLFormElement.prototype, 'submit').mockImplementation(() => {})

interface RecordedSubmit {
  form: string | null
  isCancelled: boolean
}

let stopRecording: (() => void) | undefined

/** Records whether the page cancelled each submit event, then cancels it, as jsdom cannot send a form. */
const recordSubmitEvents = (): RecordedSubmit[] => {
  const recorded: RecordedSubmit[] = []
  const handleSubmit = (event: SubmitEvent) => {
    const form = event.target as HTMLFormElement
    recorded.push({ form: form.getAttribute('aria-label'), isCancelled: event.defaultPrevented })
    event.preventDefault()
  }
  window.addEventListener('submit', handleSubmit)
  stopRecording = () => window.removeEventListener('submit', handleSubmit)
  return recorded
}

const requestSubmit = (name: string) =>
  act(() => screen.getByRole<HTMLFormElement>('form', { name }).requestSubmit())

const showPage = ({ persisted }: { persisted: boolean }) =>
  act(() => { window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted })) })

const expectWaiting = () => {
  expect(screen.getByRole('status')).toHaveTextContent(/^My Application is waiting for your decision$/)
  expect(screen.getByRole('button', { name: 'Allow access' })).toBeEnabled()
  expect(screen.getByRole('button', { name: 'Deny' })).toBeEnabled()
}

describe('ConsentPage', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    vi.mocked(consentApi.getAntiforgeryToken).mockResolvedValue({ data: ANTIFORGERY_TOKEN } as never)
    vi.mocked(consentApi.getConsentClient).mockResolvedValue({ data: { clientName: 'My Application' } } as never)
  })
  afterEach(() => {
    stopRecording?.()
    stopRecording = undefined
    vi.restoreAllMocks()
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
    expect(inMain().getByText('An application')).toBeInTheDocument()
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
    expect(inMain().getByText('Alice')).toBeInTheDocument()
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

  it('shows the alert after one failed antiforgery request and never retries it', async () => {
    vi.useFakeTimers()
    vi.mocked(consentApi.getAntiforgeryToken).mockRejectedValue(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser, { keepDefaultQueryRetry: true })
    await passTime(SETTLE_MS)
    expect(screen.getByRole('alert')).toHaveTextContent(/^Could not prepare the consent request\./)

    // Any retry still waiting would run here.
    await act(() => vi.runAllTimersAsync())
    expect(consentApi.getAntiforgeryToken).toHaveBeenCalledTimes(1)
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
    expect(await inMain().findByText('Acme Portal')).toBeInTheDocument()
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
    expect(inMain().getByText('An application')).toBeInTheDocument()
    expect(screen.queryByText(/my-app/)).toBeNull()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('labels the requester "An application" when the client name cannot be fetched', async () => {
    vi.useFakeTimers()
    vi.mocked(consentApi.getConsentClient).mockRejectedValueOnce(new Error('Network failure'))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await act(() => vi.runAllTimersAsync())
    expect(consentApi.getConsentClient).toHaveBeenCalledWith('my-app')
    expect(inMain().getByText('An application')).toBeInTheDocument()
    expect(screen.queryByText(/my-app/)).toBeNull()
    expect(screen.queryByRole('alert')).toBeNull()
  })

  it('labels the requester "An application" and enables the Allow access and Deny buttons while the client name is still loading', async () => {
    vi.useFakeTimers()
    vi.mocked(consentApi.getConsentClient).mockReturnValueOnce(new Promise(() => {}))
    setup(`/consent${VALID_PARAMS}`, testUser)
    await act(() => vi.runAllTimersAsync())
    expect(inMain().getByText('An application')).toBeInTheDocument()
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

  it('shows a loading status while the session loads', () => {
    renderWithProviders(<ConsentPage />, { initialEntries: [`/consent${VALID_PARAMS}`] })
    expect(screen.getByRole('status')).toHaveTextContent('Loading…')
    expect(screen.queryByRole('heading', { name: 'Authorize access' })).toBeNull()
  })

  it.each([
    { scopes: ['openid'] },
    { scopes: ['openid', 'profile', 'email', 'offline_access', 'reports.read'] },
  ])('draws one request line per requested scope for $scopes.length scope(s)', ({ scopes }) => {
    setup(consentUrl(scopes))
    expect(screen.getAllByTestId('line-request')).toHaveLength(scopes.length)
    expect(screen.queryAllByTestId('line-grant')).toHaveLength(0)
  })

  it('names the waiting client in the status once its name has loaded', async () => {
    setup(`/consent${VALID_PARAMS}`)
    expect(await screen.findByText('My Application is waiting for your decision')).toBe(screen.getByRole('status'))
  })

  it('never shows the client ID while an unnamed client is waiting, connecting and returning', async () => {
    vi.mocked(consentApi.getConsentClient).mockRejectedValueOnce(new Error('Network failure'))
    stubFormSubmit()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    expect(screen.getByRole('status')).toHaveTextContent(/^An application is waiting for your decision$/)
    expect(document.body).not.toHaveTextContent('my-app')

    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^Connecting an application$/)
    expect(document.body).not.toHaveTextContent('my-app')

    await passTime(HOLD_MS)
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to an application$/)
    expect(document.body).not.toHaveTextContent('my-app')
  })

  it('never shows the client ID after an unnamed client is denied', async () => {
    vi.mocked(consentApi.getConsentClient).mockRejectedValueOnce(new Error('Network failure'))
    recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Deny' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to an application without access$/)
    expect(document.body).not.toHaveTextContent('my-app')
  })

  it('disables both buttons, reports the connection and draws one grant line per scope when Allow is pressed', async () => {
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    expect(screen.getByRole('button', { name: 'Allow access' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Deny' })).toBeDisabled()
    expect(screen.getByRole('status')).toHaveTextContent(/^Connecting My Application$/)
    expect(screen.getAllByTestId('line-grant')).toHaveLength(2)
    expect(screen.getAllByTestId('line-request')).toHaveLength(2)
  })

  it('submits the approve form once, 1000ms after Allow is pressed', async () => {
    const submit = stubFormSubmit()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    await passTime(HOLD_MS - 1)
    expect(submit).not.toHaveBeenCalled()

    await passTime(1)
    expect(submit).toHaveBeenCalledTimes(1)
    expect(submit.mock.contexts[0]).toBe(screen.getByRole('form', { name: 'Approve access' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to My Application$/)

    await passTime(HOLD_MS * 5)
    expect(submit).toHaveBeenCalledTimes(1)
  })

  it('cancels a second submit of the approve form during the hold and still submits it once', async () => {
    const submit = stubFormSubmit()
    const submitEvents = recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    await passTime(HOLD_MS / 2)
    requestSubmit('Approve access')
    expect(submitEvents).toEqual([
      { form: 'Approve access', isCancelled: true },
      { form: 'Approve access', isCancelled: true },
    ])

    await passTime(HOLD_MS / 2)
    expect(submit).toHaveBeenCalledTimes(1)
    await passTime(HOLD_MS * 5)
    expect(submit).toHaveBeenCalledTimes(1)
  })

  it('cancels a submit of the deny form during the hold', async () => {
    stubFormSubmit()
    const submitEvents = recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    requestSubmit('Deny access')
    expect(submitEvents.at(-1)).toEqual({ form: 'Deny access', isCancelled: true })
    expect(screen.getByRole('status')).toHaveTextContent(/^Connecting My Application$/)
  })

  it('never submits the form when the page unmounts during the hold', async () => {
    const submit = stubFormSubmit()
    const user = setupFakeTimerUser()
    const { unmount } = setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    unmount()
    await passTime(HOLD_MS * 5)
    expect(submit).not.toHaveBeenCalled()
  })

  it('returns to waiting and drops the held submit when the page is restored during the hold', async () => {
    const submit = stubFormSubmit()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    showPage({ persisted: true })
    expectWaiting()

    await passTime(HOLD_MS * 5)
    expect(submit).not.toHaveBeenCalled()
    expectWaiting()
  })

  it('returns to waiting when the page is restored after the approve form was sent', async () => {
    stubFormSubmit()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    await passTime(HOLD_MS)
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to My Application$/)
    showPage({ persisted: true })
    expectWaiting()
  })

  it('returns to waiting when the page is restored after Deny', async () => {
    recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Deny' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to My Application without access$/)
    showPage({ persisted: true })
    expectWaiting()
  })

  it('keeps holding when a pageshow event is not a restore', async () => {
    const submit = stubFormSubmit()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    showPage({ persisted: false })
    expect(screen.getByRole('status')).toHaveTextContent(/^Connecting My Application$/)
    await passTime(HOLD_MS)
    expect(submit).toHaveBeenCalledTimes(1)
  })

  it('leaves the approve submit to the browser with reduced motion', async () => {
    stubReducedMotion(true)
    const submit = stubFormSubmit()
    const submitEvents = recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    expect(submitEvents).toEqual([{ form: 'Approve access', isCancelled: false }])
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to My Application$/)
    await passTime(HOLD_MS * 5)
    expect(submit).not.toHaveBeenCalled()
  })

  it('reads the reduced motion preference when Allow is pressed', async () => {
    const submit = stubFormSubmit()
    const submitEvents = recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    stubReducedMotion(true)
    await user.click(screen.getByRole('button', { name: 'Allow access' }))
    expect(submitEvents).toEqual([{ form: 'Approve access', isCancelled: false }])
    await passTime(HOLD_MS * 5)
    expect(submit).not.toHaveBeenCalled()
  })

  it('leaves the deny submit to the browser, disables both buttons and reports the denial', async () => {
    const submitEvents = recordSubmitEvents()
    const user = setupFakeTimerUser()
    setup(`/consent${VALID_PARAMS}`)
    await passTime(SETTLE_MS)
    await user.click(screen.getByRole('button', { name: 'Deny' }))
    expect(submitEvents).toEqual([{ form: 'Deny access', isCancelled: false }])
    expect(screen.getByRole('button', { name: 'Allow access' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Deny' })).toBeDisabled()
    expect(screen.getByRole('status')).toHaveTextContent(/^Returning to My Application without access$/)
  })
})
