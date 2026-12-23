import { describe, it, expect, vi, afterEach } from 'vitest'
import { apiClient, apiUrl, isApiAuthorizeUrl, isAppRelativePath } from './client'

// Reach into the interceptor manager to get the registered error handler.
// Axios stores handlers in an array; our interceptor is the first (index 0).
type InterceptorHandlers = Array<{
  fulfilled: ((r: unknown) => unknown) | null
  rejected: ((e: unknown) => unknown) | null
}>

const getHandlers = () =>
  (apiClient.interceptors.response as unknown as { handlers: InterceptorHandlers }).handlers

const getErrorHandler = () => getHandlers()[0].rejected!

const stubLocation = (pathname: string, search = '') => {
  let href = ''
  vi.stubGlobal('location', {
    pathname,
    search,
    get href() { return href },
    set href(v: string) { href = v },
  })
  return () => href
}

describe('apiClient — response interceptor', () => {
  afterEach(() => { vi.unstubAllGlobals() })

  it('passes successful responses through unchanged', () => {
    const response = { data: { ok: true }, status: 200 }
    expect(getHandlers()[0].fulfilled!(response)).toBe(response)
  })

  it('redirects to /login with returnUrl on a 401 from a standard API endpoint', async () => {
    const getHref = stubLocation('/dashboard', '')
    const error = { config: { url: '/api/clients' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('/login?returnUrl=%2Fdashboard')
  })

  it('includes the query string in the returnUrl', async () => {
    const getHref = stubLocation('/clients', '?page=2')
    const error = { config: { url: '/api/clients' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('/login?returnUrl=%2Fclients%3Fpage%3D2')
  })

  it('does NOT redirect when the 401 is from /api/users/me (auth check)', async () => {
    const getHref = stubLocation('/dashboard')
    const error = { config: { method: 'get', url: '/api/users/me' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('')
  })

  it('does NOT redirect when the auth check that answers 401 has its method in upper case', async () => {
    const getHref = stubLocation('/dashboard')
    const error = { config: { method: 'GET', url: '/api/users/me' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('')
  })

  it('does NOT redirect when the 401 is from /api/users/me/change-password (wrong password)', async () => {
    const getHref = stubLocation('/profile')
    const error = { config: { method: 'post', url: '/api/users/me/change-password' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('')
  })

  it.each(['put', 'PUT'])('redirects when a profile save sent as %s to /api/users/me answers 401', async method => {
    const getHref = stubLocation('/profile', '?tab=details')
    const error = { config: { method, url: '/api/users/me' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('/login?returnUrl=%2Fprofile%3Ftab%3Ddetails')
  })

  it.each(['/api/users/me', '/api/users/me/change-password'])(
    'redirects on a 401 from %s when the request config has no method',
    async url => {
      const getHref = stubLocation('/profile')
      const error = { config: { url }, response: { status: 401 } }

      await expect(getErrorHandler()(error)).rejects.toBe(error)
      expect(getHref()).toBe('/login?returnUrl=%2Fprofile')
    }
  )

  it('does NOT redirect when already on /login', async () => {
    const getHref = stubLocation('/login')
    const error = { config: { url: '/api/clients' }, response: { status: 401 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('')
  })

  it('does NOT redirect for non-401 errors', async () => {
    const getHref = stubLocation('/dashboard')
    const error = { config: { url: '/api/clients' }, response: { status: 500 } }

    await expect(getErrorHandler()(error)).rejects.toBe(error)
    expect(getHref()).toBe('')
  })
})

describe('apiUrl', () => {
  afterEach(() => { vi.unstubAllEnvs() })

  it.each([
    [undefined, '/connect/consent'],
    ['https://api.example.test/', 'https://api.example.test/connect/consent'],
    ['https://api.example.test', 'https://api.example.test/connect/consent'],
  ])('joins /connect/consent onto VITE_API_BASE_URL %s as %s', (apiBaseUrl, expected) => {
    vi.stubEnv('VITE_API_BASE_URL', apiBaseUrl)
    expect(apiUrl('/connect/consent')).toBe(expected)
  })
})

describe('isAppRelativePath', () => {
  it.each([
    ['a path and query', '/clients?page=2', true],
    ['a path holding a space, the character after U+001F', '/clients\u0020', true],
    ['a protocol-relative URL', '//example.org', false],
    ['a slash and a backslash', '/\\example.org', false],
    ['an absolute URL', 'https://example.org/clients', false],
    ['a path without a leading slash', 'clients', false],
    ['a path holding U+0000', '/clients\u0000', false],
    ['a path holding U+001F', '/clients\u001F', false],
    ['a path holding U+007F', '/clients\u007F', false],
  ])('classifies %s', (_label, url, expected) => {
    expect(isAppRelativePath(url)).toBe(expected)
  })
})

describe('isApiAuthorizeUrl', () => {
  afterEach(() => { vi.unstubAllEnvs() })

  it.each([
    ['https://api.example.test/connect/authorize?client_id=x', true],
    ['https://api.example.test/connect/authorize/extra', false],
    ['https://api.example.test/api/users/me', false],
    ['https://evil.example/connect/authorize', false],
    ['//api.example.test/connect/authorize', false],
    ['/connect/authorize', true],
    ['/connect/authorize?client_id=x', true],
    ['/connect/authorizex', false],
    ['/connect/authorize/extra', false],
    ['not a url', false],
  ])('classifies %s as %s when the API is https://api.example.test/', (url, expected) => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test/')
    expect(isApiAuthorizeUrl(url)).toBe(expected)
  })

  it.each([
    ['relative', '/connect/authorize?state=\u0009'],
    ['absolute', 'https://api.example.test/connect/authorize?state=\u0009'],
  ])('rejects the %s form when it holds a control character', (_label, url) => {
    vi.stubEnv('VITE_API_BASE_URL', 'https://api.example.test/')
    expect(isApiAuthorizeUrl(url)).toBe(false)
  })

  it('accepts an app-relative /connect/authorize URL when VITE_API_BASE_URL is unset', () => {
    vi.stubEnv('VITE_API_BASE_URL', undefined)
    expect(isApiAuthorizeUrl('/connect/authorize?client_id=x')).toBe(true)
  })

  it('accepts an absolute /connect/authorize URL on the SPA origin when VITE_API_BASE_URL is unset', () => {
    vi.stubEnv('VITE_API_BASE_URL', undefined)
    expect(isApiAuthorizeUrl(`${window.location.origin}/connect/authorize?client_id=x`)).toBe(true)
  })
})
