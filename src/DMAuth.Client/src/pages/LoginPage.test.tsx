import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { act, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { UserEvent } from '@testing-library/user-event'
import { useEffect } from 'react'
import { Route, Routes, useLocation } from 'react-router-dom'
import { LoginPage } from './LoginPage'
import { PublicLayout } from '../components/PublicLayout'
import { setupFakeTimerUser, stubReducedMotion } from '../test/motion'
import { renderWithProviders } from '../test/renderWithProviders'
import { authApi } from '../api/authApi'

vi.mock('../api/authApi', () => ({
  authApi: {
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    me: vi.fn(() => new Promise(() => {})),
  },
}))

interface VisitRecorderProps {
  onVisit: (path: string) => void
}

function VisitRecorder({ onVisit }: VisitRecorderProps) {
  const location = useLocation()
  useEffect(() => { onVisit(location.pathname) }, [location, onVisit])
  return null
}

/** Renders the page in its layout. `visits` grows by one path per router navigation. */
const setup = (url = '/login') => {
  const visits: string[] = []
  const handleVisit = (path: string) => { visits.push(path) }
  renderWithProviders(
    <>
      <VisitRecorder onVisit={handleVisit} />
      <Routes>
        <Route element={<PublicLayout />}>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<p>Register page</p>} />
        </Route>
        <Route path="/dashboard" element={<p>Dashboard page</p>} />
        <Route path="/clients" element={<p>Clients page</p>} />
      </Routes>
    </>,
    { initialEntries: [url], user: null }
  )
  return { visits }
}

// Replaces window.location with a stub whose assign() is a spy, keeping the real origin
// so the API base URL still resolves against it.
const stubLocationAssign = () => {
  const assign = vi.fn()
  vi.stubGlobal('location', {
    origin: window.location.origin,
    pathname: '/login',
    search: '',
    href: `${window.location.origin}/login`,
    assign,
  })
  return assign
}

const signIn = async (user: ReturnType<typeof userEvent.setup>) => {
  vi.mocked(authApi.login).mockResolvedValueOnce({ data: {} } as never)
  // invalidateQueries awaits the ['auth', 'me'] refetch — resolve it so the redirect is reached
  vi.mocked(authApi.me).mockResolvedValueOnce({
    data: { userId: 'u1', username: 'alice', email: 'a@test.com', displayName: 'Alice', emailVerified: true },
  } as never)
  await user.type(screen.getByLabelText(/email/i), 'a@test.com')
  await user.type(screen.getByLabelText(/password/i), 'Secret1!')
  await user.click(screen.getByRole('button', { name: /sign in/i }))
}

const HOLD_MS = 1000

const AUTHORIZE_URL = '/connect/authorize?client_id=x'
const AUTHORIZE_LOGIN = `/login?returnUrl=${encodeURIComponent(AUTHORIZE_URL)}`

const ME_RESPONSE = {
  data: { userId: 'u1', username: 'alice', email: 'a@test.com', displayName: 'Alice', emailVerified: true },
}

const passTime = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds))

const showPage = ({ persisted }: { persisted: boolean }) =>
  act(async () => { window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted })) })

const createDeferred = () => {
  let resolve!: (value: never) => void
  let reject!: (error: Error) => void
  const promise = new Promise<never>((resolvePromise, rejectPromise) => {
    resolve = resolvePromise
    reject = rejectPromise
  })
  return { promise, resolve, reject }
}

/** Leaves the next login and the refetch after it pending until the test settles them. */
const holdRequests = () => {
  const login = createDeferred()
  const refetch = createDeferred()
  vi.mocked(authApi.login).mockReturnValueOnce(login.promise)
  vi.mocked(authApi.me).mockReturnValueOnce(refetch.promise)
  return {
    resolveLogin: () => act(async () => { login.resolve({ data: {} } as never) }),
    resolveRefetch: () => act(async () => { refetch.resolve(ME_RESPONSE as never) }),
    rejectRefetch: () => act(async () => { refetch.reject(new Error('Network Error')) }),
  }
}

const submitCredentials = async (user: UserEvent) => {
  await user.type(screen.getByLabelText(/email/i), 'a@test.com')
  await user.type(screen.getByLabelText(/password/i), 'Secret1!')
  await user.click(screen.getByRole('button', { name: 'Sign in' }))
}

const expectAtRest = () => {
  expect(screen.getAllByTestId('line-request')).toHaveLength(3)
  expect(screen.queryAllByTestId('line-grant')).toHaveLength(0)
}

const expectReady = () => {
  expectAtRest()
  expect(screen.getByRole('button', { name: 'Sign in' })).toBeEnabled()
}

const expectConnecting = () => {
  expect(screen.getAllByTestId('line-request')).toHaveLength(3)
  expect(screen.getAllByTestId('line-grant')).toHaveLength(3)
  expect(screen.getByRole('button', { name: 'Signing in…' })).toBeDisabled()
}

describe('LoginPage', () => {
  // Also drops a one-time response that an earlier test queued and never used.
  beforeEach(() => { vi.resetAllMocks() })
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
    vi.unstubAllEnvs()
  })

  it('navigates through the router to an app-relative returnUrl after a successful login', async () => {
    stubReducedMotion(true)
    const user = userEvent.setup()
    const assign = stubLocationAssign()
    setup('/login?returnUrl=%2Fclients')
    await signIn(user)
    expect(await screen.findByText('Clients page')).toBeVisible()
    expect(assign).not.toHaveBeenCalled()
  })

  it('leaves the SPA for the API /connect/authorize returnUrl after a successful login', async () => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test/')
    const returnUrl = 'https://api.example.test/connect/authorize?client_id=dmauth_x&state=s1'
    stubReducedMotion(true)
    const user = userEvent.setup()
    const assign = stubLocationAssign()
    setup(`/login?returnUrl=${encodeURIComponent(returnUrl)}`)
    await signIn(user)
    await vi.waitFor(() => expect(assign).toHaveBeenCalledWith(returnUrl))
    expect(assign).toHaveBeenCalledTimes(1)
    expect(screen.queryByText('Dashboard page')).not.toBeInTheDocument()
  })

  it.each([
    ['unset', undefined, '/connect/authorize?client_id=x'],
    ['set', 'https://api.example.test/', 'https://api.example.test/connect/authorize?client_id=x'],
  ])('resumes an app-relative /connect/authorize returnUrl on the API when VITE_API_BASE_URL is %s', async (_label, apiBaseUrl, expected) => {
    vi.stubEnv('VITE_API_BASE_URL', apiBaseUrl)
    stubReducedMotion(true)
    const user = userEvent.setup()
    const assign = stubLocationAssign()
    setup(`/login?returnUrl=${encodeURIComponent('/connect/authorize?client_id=x')}`)
    await signIn(user)
    await vi.waitFor(() => expect(assign).toHaveBeenCalledWith(expected))
    expect(assign).toHaveBeenCalledTimes(1)
    expect(screen.queryByText('Dashboard page')).not.toBeInTheDocument()
  })

  it.each([
    ['a protocol-relative URL', undefined, '//example.org'],
    ['a protocol-relative /connect/authorize URL', undefined, '//evil/connect/authorize'],
    ['an absolute /connect/authorize URL on a foreign origin when the API base is unset', undefined, 'https://evil/connect/authorize'],
    ['a slash and a backslash before a host', undefined, '/\\example.org'],
    ['a path that only starts with /connect/authorize', undefined, '/connect/authorizex'],
    ['another path under /connect/', undefined, '/connect/consent'],
    ['a path that resolves to one under /connect/', undefined, '/clients/../connect/consent'],
    ['a tab between two leading slashes', undefined, '/\u0009/example.org'],
    ['a path followed by a tab', undefined, '/clients\u0009'],
    ['an /connect/authorize URL on a foreign origin', 'https://api.example.test/', 'https://evil.example/connect/authorize?client_id=dmauth_x'],
    ['an API-origin URL that is not /connect/authorize', 'https://api.example.test/', 'https://api.example.test/api/users/me'],
  ])('falls back to /dashboard for %s after a successful login', async (_label, apiBaseUrl, returnUrl) => {
    vi.stubEnv('VITE_API_BASE_URL', apiBaseUrl)
    stubReducedMotion(true)
    const user = userEvent.setup()
    const assign = stubLocationAssign()
    setup(`/login?returnUrl=${encodeURIComponent(returnUrl)}`)
    await signIn(user)
    expect(await screen.findByText('Dashboard page')).toBeVisible()
    expect(assign).not.toHaveBeenCalled()
  })

  it('renders email field, password field, and submit button', () => {
    setup()
    expect(screen.getByLabelText(/email/i)).toBeInTheDocument()
    expect(screen.getByLabelText(/password/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument()
  })

  it('shows validation errors when the form is submitted empty', async () => {
    const user = userEvent.setup()
    setup()
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(await screen.findByText('Email is required')).toBeVisible()
    expect(screen.getByText('Password is required')).toBeVisible()
  })

  it('shows a validation error for an invalid email format', async () => {
    const user = userEvent.setup()
    setup()
    await user.type(screen.getByLabelText(/email/i), 'notanemail')
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(await screen.findByText('Enter a valid email')).toBeVisible()
  })

  it('calls authApi.login with the entered credentials', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.login).mockResolvedValueOnce({ data: {} } as never)
    setup()
    await user.type(screen.getByLabelText(/email/i), 'a@test.com')
    await user.type(screen.getByLabelText(/password/i), 'Secret1!')
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(authApi.login).toHaveBeenCalledWith({ email: 'a@test.com', password: 'Secret1!' })
  })

  it('navigates to /dashboard after a successful login', async () => {
    stubReducedMotion(true)
    const user = userEvent.setup()
    vi.mocked(authApi.login).mockResolvedValueOnce({ data: {} } as never)
    // invalidateQueries awaits the ['auth', 'me'] refetch — resolve it so navigate() is reached
    vi.mocked(authApi.me).mockResolvedValueOnce({
      data: { userId: 'u1', username: 'alice', email: 'a@test.com', displayName: 'Alice', emailVerified: true },
    } as never)
    setup()
    await user.type(screen.getByLabelText(/email/i), 'a@test.com')
    await user.type(screen.getByLabelText(/password/i), 'Secret1!')
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(await screen.findByText('Dashboard page')).toBeVisible()
  })

  it('shows "Incorrect email or password" on a 401 response', async () => {
    const user = userEvent.setup()
    const error = Object.assign(new Error('Unauthorized'), {
      isAxiosError: true,
      response: { status: 401 },
    })
    vi.mocked(authApi.login).mockRejectedValueOnce(error)
    setup()
    await user.type(screen.getByLabelText(/email/i), 'a@test.com')
    await user.type(screen.getByLabelText(/password/i), 'wrong')
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(await screen.findByText('Incorrect email or password.')).toBeVisible()
  })

  it('shows a generic error message on a non-401 failure', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.login).mockRejectedValueOnce(new Error('Network Error'))
    setup()
    await user.type(screen.getByLabelText(/email/i), 'a@test.com')
    await user.type(screen.getByLabelText(/password/i), 'Secret1!')
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(await screen.findByText('Something went wrong. Please try again.')).toBeVisible()
  })

  it('shows the form error in an alert when the sign-in fails', async () => {
    const user = userEvent.setup()
    vi.mocked(authApi.login).mockRejectedValueOnce(new Error('Network Error'))
    setup()
    await user.type(screen.getByLabelText(/email/i), 'a@test.com')
    await user.type(screen.getByLabelText(/password/i), 'Secret1!')
    await user.click(screen.getByRole('button', { name: /sign in/i }))
    expect(await screen.findByRole('alert')).toHaveTextContent(/^Something went wrong\. Please try again\.$/)
  })

  it('shows the "Account created" banner when ?registered=1 is in the URL', () => {
    setup('/login?registered=1')
    expect(screen.getByText(/account created/i)).toBeVisible()
  })

  it('fills the three lines in order while the page stays, once the login resolves', async () => {
    const { resolveLogin } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    expectAtRest()
    expect(screen.getByRole('button', { name: 'Signing in…' })).toBeDisabled()

    await resolveLogin()
    expectConnecting()
    const [first, second, third] = screen.getAllByTestId('line-grant')
    expect(first).toHaveClass('animate-line-connect', 'line-delay-grant-1')
    expect(second).toHaveClass('animate-line-connect', 'line-delay-grant-2')
    expect(third).toHaveClass('animate-line-connect', 'line-delay-grant-3')
    expect(visits).toEqual(['/login'])
  })

  it.each([
    ['/dashboard', '/login'],
    ['/clients', '/login?returnUrl=%2Fclients'],
  ])('navigates to %s once, 1000ms after the login resolves', async (destination, url) => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup(url)
    await submitCredentials(user)
    await passTime(HOLD_MS * 2)
    expect(authApi.me).not.toHaveBeenCalled()

    await resolveLogin()
    expect(authApi.me).toHaveBeenCalledTimes(1)
    await resolveRefetch()
    await passTime(HOLD_MS - 1)
    expect(visits).toEqual(['/login'])
    expectConnecting()

    await passTime(1)
    expect(visits).toEqual(['/login', destination])
    await passTime(HOLD_MS * 5)
    expect(visits).toEqual(['/login', destination])
  })

  it('leaves for the API once, 1000ms after the login resolves', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const assign = stubLocationAssign()
    setup(AUTHORIZE_LOGIN)
    await submitCredentials(user)
    await resolveLogin()
    expect(authApi.me).toHaveBeenCalledTimes(1)
    await resolveRefetch()
    await passTime(HOLD_MS - 1)
    expect(assign).not.toHaveBeenCalled()

    await passTime(1)
    expect(assign).toHaveBeenCalledTimes(1)
    expect(assign).toHaveBeenCalledWith(AUTHORIZE_URL)
    expectConnecting()
    await passTime(HOLD_MS * 5)
    expect(assign).toHaveBeenCalledTimes(1)
  })

  it('waits past 1000ms for a slow refetch before it navigates', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    await resolveLogin()
    await passTime(HOLD_MS * 3)
    expect(visits).toEqual(['/login'])
    expectConnecting()

    await resolveRefetch()
    expect(visits).toEqual(['/login', '/dashboard'])
  })

  it('waits past 1000ms for a slow refetch before it leaves for the API', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const assign = stubLocationAssign()
    setup(AUTHORIZE_LOGIN)
    await submitCredentials(user)
    await resolveLogin()
    await passTime(HOLD_MS * 3)
    expect(assign).not.toHaveBeenCalled()

    await resolveRefetch()
    expect(assign).toHaveBeenCalledTimes(1)
  })

  it('still navigates after the hold when the refetch fails', async () => {
    const { resolveLogin, rejectRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    await resolveLogin()
    await rejectRefetch()
    await passTime(HOLD_MS)
    expect(visits).toEqual(['/login', '/dashboard'])
  })

  it('navigates as soon as the refetch settles when reduced motion is on at the time the login resolves', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    stubReducedMotion(true)
    await resolveLogin()
    expect(visits).toEqual(['/login'])
    await resolveRefetch()
    expect(visits).toEqual(['/login', '/dashboard'])
  })

  it('leaves for the API as soon as the refetch settles with reduced motion', async () => {
    stubReducedMotion(true)
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const assign = stubLocationAssign()
    setup(AUTHORIZE_LOGIN)
    await submitCredentials(user)
    await resolveLogin()
    expect(assign).not.toHaveBeenCalled()
    await resolveRefetch()
    expect(assign).toHaveBeenCalledTimes(1)
  })

  it.each([
    [
      'a 401',
      Object.assign(new Error('Unauthorized'), { isAxiosError: true, response: { status: 401 } }),
      'Incorrect email or password.',
    ],
    ['any other error', new Error('Network Error'), 'Something went wrong. Please try again.'],
  ])('keeps the lines at rest and the form usable after %s, and a retry fills them and leaves', async (_label, error, message) => {
    vi.mocked(authApi.login).mockRejectedValueOnce(error)
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    // Settles the rejection without letting any fake time pass.
    await passTime(0)
    expect(screen.getByRole('alert')).toHaveTextContent(message)
    expectReady()
    await passTime(HOLD_MS * 5)
    expectReady()
    expect(visits).toEqual(['/login'])

    const { resolveLogin, resolveRefetch } = holdRequests()
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    await resolveLogin()
    expectConnecting()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    await resolveRefetch()
    await passTime(HOLD_MS)
    expect(visits).toEqual(['/login', '/dashboard'])
  })

  it.each([
    ['the refetch has settled', true],
    ['the refetch is pending', false],
  ])('never navigates when the user leaves for /register during the hold and %s', async (_label, isRefetchSettled) => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    await resolveLogin()
    if (isRefetchSettled) await resolveRefetch()
    expectConnecting()

    await user.click(screen.getByRole('link', { name: 'Create one' }))
    expect(screen.getByText('Register page')).toBeVisible()
    expectAtRest()
    await resolveRefetch()
    await passTime(HOLD_MS * 5)
    expect(visits).toEqual(['/login', '/register'])
    expectAtRest()
  })

  it('leaves /register alone when the login resolves after the user went there', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    await user.click(screen.getByRole('link', { name: 'Create one' }))
    await resolveLogin()
    expectAtRest()
    await resolveRefetch()
    await passTime(HOLD_MS * 5)
    expect(visits).toEqual(['/login', '/register'])
    expectAtRest()
  })

  it.each([
    ['the refetch has settled', true],
    ['the refetch is pending', false],
  ])('returns to rest and drops the leave when the page is restored during the hold and %s', async (_label, isRefetchSettled) => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    await resolveLogin()
    if (isRefetchSettled) await resolveRefetch()
    expectConnecting()

    await showPage({ persisted: true })
    expectReady()
    await resolveRefetch()
    await passTime(HOLD_MS * 5)
    expect(visits).toEqual(['/login'])
    expectReady()
  })

  it('signs in again after a restore dropped the leave', async () => {
    const dropped = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup()
    await submitCredentials(user)
    await dropped.resolveLogin()
    await dropped.resolveRefetch()
    await showPage({ persisted: true })

    const { resolveLogin, resolveRefetch } = holdRequests()
    await user.click(screen.getByRole('button', { name: 'Sign in' }))
    await resolveLogin()
    await resolveRefetch()
    await passTime(HOLD_MS - 1)
    expect(visits).toEqual(['/login'])
    await passTime(1)
    expect(visits).toEqual(['/login', '/dashboard'])
  })

  it('returns to rest when the page is restored after it left for the API', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const assign = stubLocationAssign()
    setup(AUTHORIZE_LOGIN)
    await submitCredentials(user)
    await resolveLogin()
    await resolveRefetch()
    await passTime(HOLD_MS)
    expect(assign).toHaveBeenCalledTimes(1)
    expectConnecting()

    await showPage({ persisted: true })
    expectReady()
    await passTime(HOLD_MS * 5)
    expect(assign).toHaveBeenCalledTimes(1)
  })

  it('keeps holding when a pageshow event is not a restore', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const assign = stubLocationAssign()
    setup(AUTHORIZE_LOGIN)
    await submitCredentials(user)
    await resolveLogin()
    await resolveRefetch()
    await showPage({ persisted: false })
    expectConnecting()
    await passTime(HOLD_MS)
    expect(assign).toHaveBeenCalledTimes(1)

    await showPage({ persisted: false })
    expectConnecting()
  })

  it('returns to rest when the returnUrl is the login page itself', async () => {
    const { resolveLogin, resolveRefetch } = holdRequests()
    const user = setupFakeTimerUser()
    const { visits } = setup('/login?returnUrl=%2Flogin')
    await submitCredentials(user)
    await resolveLogin()
    await resolveRefetch()
    await passTime(HOLD_MS)
    expect(visits).toEqual(['/login', '/login'])
    expectReady()
  })
})
