import { describe, it, expect, vi, beforeEach } from 'vitest'
import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'

import type { User } from '../types/auth'
import type { UserConsent } from '../types/consent'
import { consentApi } from '../api/consentApi'
import { ConnectedAppsPage } from './ConnectedAppsPage'

import { renderWithProviders } from '../test/renderWithProviders'

vi.mock('../api/consentApi', () => ({
  consentApi: {
    getAntiforgeryToken: vi.fn(),
    getConsentClient: vi.fn(),
    listConsents: vi.fn(),
    revokeConsent: vi.fn(),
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

const makeConsent = (overrides: Partial<UserConsent> = {}): UserConsent => ({
  consentId: 'consent-1',
  clientName: 'Acme Portal',
  grantedScopes: ['openid'],
  grantedAt: '2026-03-15T12:00:00Z',
  ...overrides,
})

const apiError = (message?: string) =>
  Object.assign(new Error('Request failed with status code 404'), {
    isAxiosError: true,
    response: { status: 404, data: message === undefined ? {} : { message } },
  })

const setup = () =>
  renderWithProviders(<ConnectedAppsPage />, { user: testUser })

describe('ConnectedAppsPage', () => {
  beforeEach(() => { vi.resetAllMocks() })

  it('shows a loading indicator while the consent list is being fetched', () => {
    vi.mocked(consentApi.listConsents).mockResolvedValueOnce(new Promise(() => {}) as never)
    setup()
    expect(screen.getByRole('heading', { level: 1, name: 'Connected apps' })).toBeVisible()
    expect(screen.getByRole('status', { name: 'Loading connected apps' })).toBeInTheDocument()
  })

  it('renders one card per consent with its client name, each scope and the granted date', async () => {
    const consent = makeConsent({
      consentId: 'consent-1',
      clientName: 'Acme Portal',
      grantedScopes: ['openid', 'profile', 'email'],
      grantedAt: '2026-03-15T12:00:00Z',
    })
    vi.mocked(consentApi.listConsents).mockResolvedValueOnce({ data: [consent] } as never)
    setup()

    const card = await screen.findByRole('article', { name: 'Acme Portal' })
    expect(screen.getAllByRole('article')).toHaveLength(1)
    expect(within(card).getByRole('heading', { name: 'Acme Portal' })).toBeVisible()
    expect(within(card).getAllByRole('listitem').map(item => item.textContent)).toEqual(['openid', 'profile', 'email'])
    expect(within(card).getByText(`Granted ${new Date('2026-03-15T12:00:00Z').toLocaleDateString()}`)).toBeVisible()
    expect(within(card).getByRole('button', { name: 'Revoke Acme Portal' })).toBeEnabled()
  })

  it('orders the cards newest granted first', async () => {
    const consents = [
      makeConsent({ consentId: 'consent-old', clientName: 'Oldest App', grantedAt: '2025-01-10T12:00:00Z' }),
      makeConsent({ consentId: 'consent-mid', clientName: 'Middle App', grantedAt: '2025-06-10T12:00:00Z' }),
      makeConsent({ consentId: 'consent-new', clientName: 'Newest App', grantedAt: '2026-02-10T12:00:00Z' }),
    ]
    vi.mocked(consentApi.listConsents).mockResolvedValueOnce({ data: consents } as never)
    setup()

    const headings = await screen.findAllByRole('heading', { level: 2 })
    expect(headings.map(heading => heading.textContent)).toEqual(['Newest App', 'Middle App', 'Oldest App'])
  })

  it('shows the empty-state text when the user has no consents', async () => {
    vi.mocked(consentApi.listConsents).mockResolvedValueOnce({ data: [] } as never)
    setup()
    expect(await screen.findByText('You have not connected any apps.')).toBeVisible()
    expect(screen.queryByRole('article')).toBeNull()
  })

  it('shows the load-failure alert when the consent list cannot be fetched', async () => {
    vi.mocked(consentApi.listConsents).mockRejectedValueOnce(new Error('Network failure'))
    setup()
    expect(await screen.findByRole('alert')).toHaveTextContent(/^Could not load your connected apps\.$/)
  })

  it('revokes the consent and removes its card after a successful revoke', async () => {
    const user = userEvent.setup()
    const first = makeConsent({ consentId: 'consent-1', clientName: 'Acme Portal', grantedAt: '2026-03-15T12:00:00Z' })
    const second = makeConsent({ consentId: 'consent-2', clientName: 'Beta Tool', grantedAt: '2026-01-15T12:00:00Z' })
    vi.mocked(consentApi.listConsents)
      .mockResolvedValueOnce({ data: [first, second] } as never)
      .mockResolvedValueOnce({ data: [second] } as never)
    vi.mocked(consentApi.revokeConsent).mockResolvedValueOnce({ data: undefined } as never)
    setup()

    await user.click(await screen.findByRole('button', { name: 'Revoke Acme Portal' }))

    expect(consentApi.revokeConsent).toHaveBeenCalledWith('consent-1')
    await waitFor(() => expect(screen.queryByRole('article', { name: 'Acme Portal' })).toBeNull())
    expect(screen.getByRole('article', { name: 'Beta Tool' })).toBeVisible()
  })

  it.each([
    ['the API message', apiError('Consent not found.'), 'Consent not found.'],
    ['a fallback message', apiError(), 'Failed to revoke access.'],
  ])('shows %s in an alert and keeps the card when a revoke fails', async (_label, rejection, expectedMessage) => {
    const user = userEvent.setup()
    vi.mocked(consentApi.listConsents).mockResolvedValueOnce({ data: [makeConsent()] } as never)
    vi.mocked(consentApi.revokeConsent).mockRejectedValueOnce(rejection)
    setup()

    await user.click(await screen.findByRole('button', { name: 'Revoke Acme Portal' }))

    expect((await screen.findByRole('alert')).textContent).toBe(expectedMessage)
    expect(consentApi.revokeConsent).toHaveBeenCalledWith('consent-1')
    expect(screen.getByRole('article', { name: 'Acme Portal' })).toBeVisible()
  })
})
