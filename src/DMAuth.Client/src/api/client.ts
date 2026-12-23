import axios from 'axios'

// The one place the API base URL is read from the environment. Unset means same origin
// (the Vite dev proxy). Read on every call so tests can stub it per case.
const getApiBaseUrl = (): string => import.meta.env.VITE_API_BASE_URL || '/'

/**
 * Builds a URL for an API path the browser navigates to directly (a native form post, a
 * resumed authorization), joined the same way axios joins `baseURL` and a request path.
 */
export function apiUrl(path: string): string {
  return `${getApiBaseUrl().replace(/\/+$/, '')}/${path.replace(/^\/+/, '')}`
}

// U+0000 to U+001F, or U+007F. A URL parser drops some of them (a tab, a line break), so a
// URL holding one can resolve to something other than what its text shows.
const hasControlCharacter = (url: string): boolean =>
  Array.from(url).some(character => character <= '\u001F' || character === '\u007F')

/**
 * True when `url` starts with a single slash and holds no control character. `//host` and
 * `/\host` are rejected: both are protocol-relative to a browser.
 */
export function isAppRelativePath(url: string): boolean {
  return /^\/(?![/\\])/.test(url) && !hasControlCharacter(url)
}

/**
 * True when `url` points at the API's `/connect/authorize`, that exact path, and holds no
 * control character. It is either app-relative, or absolute on the API's origin (the base
 * URL resolved against the SPA's origin).
 */
export function isApiAuthorizeUrl(url: string): boolean {
  if (hasControlCharacter(url)) return false
  const apiBase = new URL(getApiBaseUrl(), window.location.origin)
  let target: URL
  try {
    // Only an app-relative URL gets a base: any other URL that is not absolute throws.
    target = isAppRelativePath(url) ? new URL(url, apiBase) : new URL(url)
  } catch {
    return false
  }
  return target.origin === apiBase.origin && target.pathname === '/connect/authorize'
}

export const apiClient = axios.create({
  baseURL: getApiBaseUrl(),
  withCredentials: true,
  headers: {
    'Content-Type': 'application/json',
  },
})

// Requests where 401 carries business meaning (not "session expired"). The method counts:
// a 401 from PUT /api/users/me is an expired session.
const SESSIONLESS_ENDPOINTS = [
  { method: 'get', url: '/api/users/me' },
  { method: 'post', url: '/api/users/me/change-password' },
]

apiClient.interceptors.response.use(
  response => response,
  error => {
    const requestMethod = error.config?.method?.toLowerCase()
    const isSessionlessEndpoint = SESSIONLESS_ENDPOINTS.some(
      ({ method, url }) => method === requestMethod && url === error.config?.url
    )
    const alreadyOnLogin = window.location.pathname === '/login'
    if (error.response?.status === 401 && !isSessionlessEndpoint && !alreadyOnLogin) {
      const returnUrl = encodeURIComponent(window.location.pathname + window.location.search)
      window.location.href = `/login?returnUrl=${returnUrl}`
    }
    return Promise.reject(error)
  }
)
