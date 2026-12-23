import { StrictMode } from 'react'
import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { act, screen, within } from '@testing-library/react'
import { userEvent } from '@testing-library/user-event'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { AxiosError } from 'axios'
import type { AxiosResponse } from 'axios'
import { DashboardPage } from './DashboardPage'
import { renderWithProviders } from '../test/renderWithProviders'
import { setupFakeTimerUser, stubReducedMotion } from '../test/motion'
import { clientApi } from '../api/clientApi'
import { consentApi } from '../api/consentApi'
import type { User } from '../types/auth'
import type { OAuthClient } from '../types/client'
import type { UserConsent } from '../types/consent'

vi.mock('../api/clientApi', () => ({
  clientApi: { listClients: vi.fn() },
}))

vi.mock('../api/consentApi', () => ({
  consentApi: { listConsents: vi.fn(), revokeConsent: vi.fn() },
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
  displayName: 'Alice Doe',
  emailVerified: true,
}

/** Client `day` is created on that day of January, so a higher number is newer. */
const makeClient = (day: number, overrides: Partial<OAuthClient> = {}): OAuthClient => ({
  clientId: `client-${day}`,
  clientName: `Client ${day}`,
  oAuthClientId: `oauth-${day}`,
  clientType: 'Public',
  isActive: true,
  redirectUris: ['http://localhost/cb'],
  allowedScopes: ['openid'],
  createdAt: `2026-01-0${day}T12:00:00Z`,
  updatedAt: null,
  ...overrides,
})

/** App `day` is granted on that day of February, so a higher number is newer. */
const makeConsent = (day: number): UserConsent => ({
  consentId: `consent-${day}`,
  clientName: `App ${day}`,
  grantedScopes: ['openid'],
  grantedAt: `2026-02-0${day}T12:00:00Z`,
})

const reply = <T,>(data: T) => ({ data }) as AxiosResponse<T>
const never = () => new Promise<never>(() => {})
const days = (count: number) => Array.from({ length: count }, (_, index) => index + 1)

const mockLists = (clients: OAuthClient[], consents: UserConsent[]) => {
  vi.mocked(clientApi.listClients).mockResolvedValue(reply(clients))
  vi.mocked(consentApi.listConsents).mockResolvedValue(reply(consents))
}

const setup = () => renderWithProviders(<DashboardPage />, { user: testUser })

const clientsSide = () => screen.getByRole('region', { name: 'Clients you registered' })
const appsSide = () => screen.getByRole('region', { name: 'Apps with access to you' })
const cardNames = (side: HTMLElement) =>
  within(side).getAllByRole('article').map(card => within(card).getByRole('heading').textContent)

const appCard = (name: string) => screen.queryByRole('article', { name })
const revokeButton = (name: string) => screen.findByRole('button', { name: `Revoke ${name}` })

/** Advances the fake clock, letting promises and renders settle on the way. */
const advance = (milliseconds: number) => act(() => vi.advanceTimersByTimeAsync(milliseconds))

/** A revoke call the test settles itself, without moving the clock. */
const mockPendingRevoke = () => {
  let resolve: (response: AxiosResponse<void>) => void
  let reject: (error: Error) => void
  vi.mocked(consentApi.revokeConsent).mockReturnValueOnce(new Promise((onResolve, onReject) => {
    resolve = onResolve
    reject = onReject
  }))
  return {
    succeed: () => act(async () => { resolve(reply(undefined)) }),
    fail: (error: Error) => act(async () => { reject(error) }),
  }
}

/** Reads the same query as the dashboard and outlives it. */
const AppsProbe = () => {
  const { data = [] } = useQuery({
    queryKey: ['consents'],
    queryFn: () => consentApi.listConsents().then(response => response.data),
  })
  return <p>{`Probe: ${data.map(consent => consent.clientName).join(', ')}`}</p>
}

const setupBesideProbe = () => {
  const view = renderWithProviders(
    <StrictMode><AppsProbe /><DashboardPage /></StrictMode>,
    { user: testUser }
  )
  return { leaveDashboard: () => view.rerender(<StrictMode><AppsProbe />{null}</StrictMode>) }
}

/** Fetches one of the lists again, as a return to the dashboard does. */
const RefreshButton = ({ list }: { list: 'clients' | 'consents' }) => {
  const queryClient = useQueryClient()
  return <button type="button" onClick={() => { void queryClient.invalidateQueries({ queryKey: [list] }) }}>Refresh</button>
}

const setupWithRefresh = (list: 'clients' | 'consents', user = userEvent.setup()) => {
  renderWithProviders(<><RefreshButton list={list} /><DashboardPage /></>, { user: testUser })
  return { refresh: () => user.click(screen.getByRole('button', { name: 'Refresh' })) }
}

describe('DashboardPage', () => {
  beforeEach(() => { vi.resetAllMocks() })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  it('welcomes the user and links to a new client', () => {
    mockLists([], [])
    setup()
    expect(screen.getByRole('heading', { level: 1, name: 'Welcome back, Alice Doe' })).toBeInTheDocument()
    expect(screen.getByText('Every app that signs in through DM Auth, and every app you let in.')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'New client' })).toHaveAttribute('href', '/clients/new')
  })

  it('shows the username and links to the profile', () => {
    mockLists([], [])
    setup()
    expect(screen.getByText('alice')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Edit profile' })).toHaveAttribute('href', '/profile')
  })

  describe('sides', () => {
    it('shows the clients loading while the apps are listed', async () => {
      mockLists([], [makeConsent(1)])
      vi.mocked(clientApi.listClients).mockImplementation(never)
      setup()
      expect(await screen.findByRole('article', { name: 'App 1' })).toBeInTheDocument()
      expect(within(clientsSide()).getByRole('status', { name: 'Loading clients' })).toBeInTheDocument()
      expect(screen.queryByRole('status', { name: 'Loading connected apps' })).not.toBeInTheDocument()
      expect(screen.queryByRole('region', { name: 'Client list' })).not.toBeInTheDocument()
    })

    it('shows the apps loading while the clients are listed', async () => {
      mockLists([makeClient(1)], [])
      vi.mocked(consentApi.listConsents).mockImplementation(never)
      setup()
      expect(await screen.findByRole('article', { name: 'Client 1' })).toBeInTheDocument()
      expect(within(appsSide()).getByRole('status', { name: 'Loading connected apps' })).toBeInTheDocument()
      expect(screen.queryByRole('status', { name: 'Loading clients' })).not.toBeInTheDocument()
    })

    it('invites the user to register a first client when there is none', async () => {
      mockLists([], [makeConsent(1)])
      setup()
      expect(await screen.findByText('No clients yet.')).toBeInTheDocument()
      expect(screen.getByRole('link', { name: 'Register your first client' })).toHaveAttribute('href', '/clients/new')
      expect(screen.queryByRole('region', { name: 'Client list' })).not.toBeInTheDocument()
    })

    it('says that no app is connected when there is none', async () => {
      mockLists([makeClient(1)], [])
      setup()
      expect(await screen.findByText('You have not connected any apps.')).toBeInTheDocument()
    })

    it('reports a failed client list and still lists the apps', async () => {
      mockLists([], [makeConsent(1)])
      vi.mocked(clientApi.listClients).mockRejectedValue(new Error('down'))
      setup()
      expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your clients.')
      expect(await screen.findByRole('article', { name: 'App 1' })).toBeInTheDocument()
      expect(screen.queryByText('No clients yet.')).not.toBeInTheDocument()
      expect(screen.queryByRole('region', { name: 'Client list' })).not.toBeInTheDocument()
    })

    it('reports a failed app list and still lists the clients', async () => {
      mockLists([makeClient(1)], [])
      vi.mocked(consentApi.listConsents).mockRejectedValue(new Error('down'))
      setup()
      expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your connected apps.')
      expect(await screen.findByRole('article', { name: 'Client 1' })).toBeInTheDocument()
      expect(screen.queryByText('You have not connected any apps.')).not.toBeInTheDocument()
    })

    it('reports a failed refresh of an empty client list instead of calling it empty', async () => {
      mockLists([], [makeConsent(1)])
      const { refresh } = setupWithRefresh('clients')
      expect(await screen.findByText('No clients yet.')).toBeInTheDocument()
      vi.mocked(clientApi.listClients).mockRejectedValue(new Error('down'))
      await refresh()
      expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your clients.')
      expect(screen.queryByText('No clients yet.')).not.toBeInTheDocument()
      expect(screen.getByRole('article', { name: 'App 1' })).toBeInTheDocument()
    })

    it('reports a failed refresh of an empty app list instead of calling it empty', async () => {
      mockLists([makeClient(1)], [])
      const { refresh } = setupWithRefresh('consents')
      expect(await screen.findByText('You have not connected any apps.')).toBeInTheDocument()
      vi.mocked(consentApi.listConsents).mockRejectedValue(new Error('down'))
      await refresh()
      expect(await screen.findByRole('alert')).toHaveTextContent('Could not load your connected apps.')
      expect(screen.queryByText('You have not connected any apps.')).not.toBeInTheDocument()
      expect(screen.getByRole('article', { name: 'Client 1' })).toBeInTheDocument()
    })

    it('keeps the listed clients when their refresh fails', async () => {
      mockLists([makeClient(1)], [])
      const { refresh } = setupWithRefresh('clients', setupFakeTimerUser())
      expect(await screen.findByRole('article', { name: 'Client 1' })).toBeInTheDocument()
      vi.mocked(clientApi.listClients).mockRejectedValue(new Error('down'))
      await refresh()
      await advance(5000)
      expect(clientApi.listClients).toHaveBeenCalledTimes(2)
      expect(screen.getByRole('article', { name: 'Client 1' })).toBeInTheDocument()
      expect(screen.getByRole('region', { name: 'Client list' })).toBeInTheDocument()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })
  })

  describe('cards and lines', () => {
    it('orders the clients active first, then newest', async () => {
      mockLists([makeClient(1), makeClient(3, { isActive: false }), makeClient(2)], [])
      setup()
      await screen.findByRole('article', { name: 'Client 1' })
      expect(cardNames(clientsSide())).toEqual(['Client 2', 'Client 1', 'Client 3'])
      const rows = within(screen.getByRole('region', { name: 'Client list' })).getAllByRole('row').slice(1)
      expect(rows.map(row => within(row).getAllByRole('cell')[0].textContent)).toEqual(['Client 2', 'Client 1', 'Client 3'])
    })

    it('orders the apps by newest grant', async () => {
      mockLists([], [makeConsent(2), makeConsent(3), makeConsent(1)])
      setup()
      await screen.findByRole('article', { name: 'App 1' })
      expect(cardNames(appsSide())).toEqual(['App 3', 'App 2', 'App 1'])
    })

    it('shows what each card says about its client or app', async () => {
      mockLists([makeClient(1, { clientType: 'Confidential' }), makeClient(2, { isActive: false })], [makeConsent(1)])
      setup()
      const active = await screen.findByRole('article', { name: 'Client 1' })
      expect(within(active).getByText('Confidential')).toBeInTheDocument()
      expect(within(active).getByText('Active')).toBeInTheDocument()
      expect(within(screen.getByRole('article', { name: 'Client 2' })).getByText('Inactive')).toBeInTheDocument()
      const granted = `Granted ${new Date(makeConsent(1).grantedAt).toLocaleDateString()}`
      expect(within(await screen.findByRole('article', { name: 'App 1' })).getByText(granted)).toBeInTheDocument()
    })

    it("links each client card's name to that client", async () => {
      mockLists([makeClient(1), makeClient(2, { isActive: false })], [])
      setup()
      await screen.findByRole('article', { name: 'Client 1' })
      const links = within(clientsSide()).getAllByRole('article').map(card => within(card).getByRole('link'))
      expect(links.map(link => [link.textContent, link.getAttribute('href')])).toEqual([
        ['Client 1', '/clients/client-1'],
        ['Client 2', '/clients/client-2'],
      ])
    })

    it('draws four of six clients, links to all of them and lists all six in the table', async () => {
      mockLists(days(6).map(day => makeClient(day)), [])
      setup()
      expect(await screen.findByRole('link', { name: 'View all 6 clients' })).toHaveAttribute('href', '/clients')
      expect(within(clientsSide()).getAllByRole('article')).toHaveLength(4)
      const table = screen.getByRole('region', { name: 'Client list' })
      expect(within(table).getAllByRole('link', { name: /^Client \d$/ })).toHaveLength(6)
      expect(within(table).getAllByRole('row')).toHaveLength(7)
      expect(within(table).queryByRole('columnheader', { name: 'Status' })).not.toBeInTheDocument()
    })

    it('draws four of six apps and links to all of them', async () => {
      mockLists([], days(6).map(makeConsent))
      setup()
      expect(await screen.findByRole('link', { name: 'View all 6 connected apps' })).toHaveAttribute('href', '/connected-apps')
      expect(within(appsSide()).getAllByRole('article')).toHaveLength(4)
    })

    it('has no link to the full lists when every card is drawn', async () => {
      mockLists(days(4).map(day => makeClient(day)), days(4).map(makeConsent))
      setup()
      await screen.findByRole('article', { name: 'Client 1' })
      await screen.findByRole('article', { name: 'App 1' })
      expect(screen.queryByRole('link', { name: /view all/i })).not.toBeInTheDocument()
    })

    it('draws one line per card', async () => {
      mockLists([makeClient(1), makeClient(2), makeClient(3, { isActive: false })], [makeConsent(1), makeConsent(2)])
      setup()
      expect(await screen.findAllByTestId('line-client')).toHaveLength(2)
      expect(screen.getAllByTestId('line-inactive')).toHaveLength(1)
      expect(await screen.findAllByTestId('line-app')).toHaveLength(2)
    })
  })

  describe('revoke', () => {
    beforeEach(() => { mockLists([], [makeConsent(1), makeConsent(2)]) })

    it('revokes the pressed app and disables every Revoke button while the call is pending', async () => {
      vi.mocked(consentApi.revokeConsent).mockImplementation(never)
      const user = userEvent.setup()
      setup()
      await user.click(await revokeButton('App 1'))
      expect(consentApi.revokeConsent).toHaveBeenCalledExactlyOnceWith('consent-1')
      expect(await revokeButton('App 1')).toBeDisabled()
      expect(await revokeButton('App 2')).toBeDisabled()
    })

    it('keeps the card while the call is pending and for 749ms after it succeeds', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      await advance(5000)
      expect(appCard('App 1')).toBeInTheDocument()
      await call.succeed()
      await advance(749)
      expect(appCard('App 1')).toBeInTheDocument()
      expect(await revokeButton('App 2')).toBeDisabled()
    })

    it('removes the card and fetches the list again 750ms after the revoke succeeds', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      await call.succeed()
      await advance(749)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(1)
      vi.mocked(consentApi.listConsents).mockResolvedValue(reply([makeConsent(2)]))
      await advance(1)
      expect(appCard('App 1')).not.toBeInTheDocument()
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      expect(await revokeButton('App 2')).toBeEnabled()
    })

    it.each([
      { refresh: 'never settles', listConsents: never },
      { refresh: 'fails', listConsents: () => Promise.reject(new Error('down')) },
    ])('keeps the revoked card away when the refresh $refresh', async ({ listConsents }) => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      vi.mocked(consentApi.listConsents).mockImplementation(listConsents)
      await call.succeed()
      await advance(750)
      await advance(5000)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      expect(appCard('App 1')).not.toBeInTheDocument()
      expect(appCard('App 2')).toBeInTheDocument()
    })

    it('keeps the leaving card for its 750ms when an earlier refresh answers meanwhile', async () => {
      const user = setupFakeTimerUser()
      const firstCall = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      let answerRefresh: (response: AxiosResponse<UserConsent[]>) => void = () => {}
      vi.mocked(consentApi.listConsents).mockReturnValueOnce(new Promise(resolve => { answerRefresh = resolve }))
      await firstCall.succeed()
      await advance(750)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)

      const secondCall = mockPendingRevoke()
      await user.click(await revokeButton('App 2'))
      await secondCall.succeed()
      await advance(300)
      await act(async () => { answerRefresh(reply([])) })
      await advance(449)
      expect(appCard('App 2')).toBeInTheDocument()
      expect(appCard('App 1')).not.toBeInTheDocument()
      vi.mocked(consentApi.listConsents).mockResolvedValue(reply([]))
      await advance(1)
      expect(appCard('App 2')).not.toBeInTheDocument()
      expect(consentApi.listConsents).toHaveBeenCalledTimes(3)
    })

    it('moves focus to the heading of the apps once the revoke succeeds', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      const heading = screen.getByRole('heading', { name: 'Apps with access to you' })
      expect(heading).not.toHaveFocus()
      await call.succeed()
      expect(heading).toHaveFocus()
    })

    it.each([
      {
        reason: "the API's message",
        error: new AxiosError('failed', undefined, undefined, undefined, {
          status: 409,
          data: { message: 'This app was already revoked.' },
        } as AxiosResponse),
        message: 'This app was already revoked.',
      },
      { reason: 'a fallback', error: new Error('Network Error'), message: 'Failed to revoke access.' },
    ])('keeps the card and shows $reason when the revoke fails', async ({ error, message }) => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      expect(await revokeButton('App 1')).toBeDisabled()
      await call.fail(error)
      expect(await screen.findByRole('alert')).toHaveTextContent(message)
      await advance(750)
      expect(appCard('App 1')).toBeInTheDocument()
      expect(await revokeButton('App 1')).toBeEnabled()
      expect(await revokeButton('App 2')).toBeEnabled()

      vi.mocked(consentApi.revokeConsent).mockImplementation(never)
      await user.click(await revokeButton('App 1'))
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('returns focus to the pressed Revoke button when the revoke fails', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      const button = await revokeButton('App 1')
      await user.click(button)
      expect(button).toBeDisabled()
      // A browser takes focus from a button that becomes disabled. jsdom leaves it there and ignores
      // blur() on it, so focus reaches the body through a link.
      const link = screen.getByRole('link', { name: 'Edit profile' })
      act(() => {
        link.focus()
        link.blur()
      })
      expect(document.body).toHaveFocus()
      await call.fail(new Error('Network Error'))
      expect(await screen.findByRole('alert')).toBeInTheDocument()
      expect(button).toBeEnabled()
      expect(button).toHaveFocus()
    })

    it('leaves focus where the user moved it while the revoke was failing', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      setup()
      await user.click(await revokeButton('App 1'))
      await user.tab({ shift: true })
      const link = screen.getByRole('link', { name: 'Edit profile' })
      expect(link).toHaveFocus()
      await call.fail(new Error('Network Error'))
      expect(await screen.findByRole('alert')).toBeInTheDocument()
      expect(link).toHaveFocus()
    })

    it('removes the card and fetches the list again at once with reduced motion', async () => {
      stubReducedMotion(true)
      const user = setupFakeTimerUser()
      vi.mocked(consentApi.revokeConsent).mockResolvedValueOnce(reply(undefined))
      setup()
      const button = await revokeButton('App 1')
      vi.mocked(consentApi.listConsents).mockImplementation(never)
      const pressedAt = Date.now()
      await user.click(button)
      expect(appCard('App 1')).not.toBeInTheDocument()
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      expect(Date.now()).toBe(pressedAt)
    })

    it('fetches the list again at once, and only once, when it unmounts before the card has left', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      const { leaveDashboard } = setupBesideProbe()
      await user.click(await revokeButton('App 1'))
      await call.succeed()
      await advance(300)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(1)
      vi.mocked(consentApi.listConsents).mockImplementation(never)
      leaveDashboard()
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      await advance(5000)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      expect(screen.getByText('Probe: App 2')).toBeInTheDocument()
    })

    it('fetches the list again once when the revoke succeeds after it unmounted', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      const { leaveDashboard } = setupBesideProbe()
      await user.click(await revokeButton('App 1'))
      leaveDashboard()
      expect(consentApi.listConsents).toHaveBeenCalledTimes(1)
      await call.succeed()
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      await advance(5000)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
    })

    it('does not fetch the list again when it unmounts with no revoke under way', async () => {
      const user = setupFakeTimerUser()
      const call = mockPendingRevoke()
      const { leaveDashboard } = setupBesideProbe()
      await user.click(await revokeButton('App 1'))
      await call.succeed()
      await advance(750)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
      leaveDashboard()
      await advance(5000)
      expect(consentApi.listConsents).toHaveBeenCalledTimes(2)
    })
  })
})
