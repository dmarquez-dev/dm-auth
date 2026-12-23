import { describe, it, expect, vi, beforeEach } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { ClientsPage } from './ClientsPage'
import { renderWithProviders } from '../test/renderWithProviders'
import { clientApi } from '../api/clientApi'
import type { User } from '../types/auth'
import type { OAuthClient } from '../types/client'

vi.mock('../api/clientApi', () => ({
  clientApi: {
    listClients: vi.fn(),
    getClient: vi.fn(),
    createClient: vi.fn(),
    updateClient: vi.fn(),
    deleteClient: vi.fn(),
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

const makeClient = (overrides: Partial<OAuthClient> = {}): OAuthClient => ({
  clientId: 'c1',
  clientName: 'My App',
  oAuthClientId: 'oauth-c1',
  clientType: 'Public',
  isActive: true,
  redirectUris: ['http://localhost/cb'],
  allowedScopes: ['openid'],
  createdAt: '2024-01-01T00:00:00Z',
  updatedAt: null,
  ...overrides,
})

const setup = () =>
  renderWithProviders(<ClientsPage />, { user: testUser })

describe('ClientsPage', () => {
  beforeEach(() => { vi.resetAllMocks() })

  it('shows loading skeletons while the client list is being fetched', () => {
    vi.mocked(clientApi.listClients).mockReturnValue(new Promise(() => {}) as never)
    setup()
    const loadingList = screen.getByRole('status', { name: 'Loading clients' })
    expect(within(loadingList).getAllByTestId('client-placeholder')).toHaveLength(3)
  })

  it('shows an empty-state message when there are no clients', async () => {
    vi.mocked(clientApi.listClients).mockResolvedValueOnce({ data: [] } as never)
    setup()
    expect(await screen.findByText('No clients yet.')).toBeVisible()
  })

  it('shows the load-failure alert and no empty state when the client list cannot be fetched', async () => {
    vi.mocked(clientApi.listClients).mockRejectedValueOnce(new Error('Network failure'))
    setup()
    expect(await screen.findByRole('alert')).toHaveTextContent(/^Could not load your clients\.$/)
    expect(screen.queryByText('No clients yet.')).not.toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('fetches the client list again and moves focus to the heading when "Try again" is pressed', async () => {
    const user = userEvent.setup()
    vi.mocked(clientApi.listClients)
      .mockRejectedValueOnce(new Error('Network failure'))
      .mockResolvedValueOnce({ data: [makeClient({ clientName: 'App One' })] } as never)
    setup()

    await user.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('cell', { name: 'App One' })).toBeVisible()
    expect(clientApi.listClients).toHaveBeenCalledTimes(2)
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1, name: 'Clients' })).toHaveFocus()
  })

  it('shows whether each client is active', async () => {
    const clients = [
      makeClient({ clientId: 'c1', clientName: 'App One', isActive: true }),
      makeClient({ clientId: 'c2', clientName: 'App Two', isActive: false }),
    ]
    vi.mocked(clientApi.listClients).mockResolvedValueOnce({ data: clients } as never)
    setup()
    expect(await screen.findByRole('cell', { name: 'Active' })).toBeVisible()
    expect(screen.getByRole('cell', { name: 'Inactive' })).toBeVisible()
  })

  it('renders a row for each client', async () => {
    const clients = [
      makeClient({ clientId: 'c1', clientName: 'App One', oAuthClientId: 'id-1' }),
      makeClient({ clientId: 'c2', clientName: 'App Two', oAuthClientId: 'id-2' }),
    ]
    vi.mocked(clientApi.listClients).mockResolvedValueOnce({ data: clients } as never)
    setup()
    expect(await screen.findByText('App One')).toBeVisible()
    expect(screen.getByText('App Two')).toBeVisible()
  })

  it('renders a "New client" link', async () => {
    vi.mocked(clientApi.listClients).mockResolvedValueOnce({ data: [] } as never)
    setup()
    expect(await screen.findByRole('link', { name: /new client/i })).toBeInTheDocument()
  })

  it('links the name of each client to its own page', async () => {
    const clients = [makeClient()]
    vi.mocked(clientApi.listClients).mockResolvedValueOnce({ data: clients } as never)
    setup()
    expect(await screen.findByRole('link', { name: 'My App' })).toHaveAttribute('href', '/clients/c1')
  })
})
