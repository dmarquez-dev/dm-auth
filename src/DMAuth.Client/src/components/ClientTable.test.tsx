import { describe, it, expect } from 'vitest'
import { screen, within } from '@testing-library/react'
import { ClientTable } from './ClientTable'
import { renderWithProviders } from '../test/renderWithProviders'
import type { OAuthClient } from '../types/client'

const activeClient: OAuthClient = {
  clientId: 'c1',
  oAuthClientId: 'oauth-one',
  clientName: 'First App',
  clientType: 'Public',
  isActive: true,
  redirectUris: ['https://first.example.com/callback'],
  allowedScopes: ['openid'],
  createdAt: '2026-01-15T12:00:00Z',
  updatedAt: null,
}

const inactiveClient: OAuthClient = {
  ...activeClient,
  clientId: 'c2',
  oAuthClientId: 'oauth-two',
  clientName: 'Second App',
  clientType: 'Confidential',
  isActive: false,
  createdAt: '2026-03-20T12:00:00Z',
}

const clients = [activeClient, inactiveClient]

const getClientRow = (client: OAuthClient) =>
  within(screen.getByRole('row', { name: new RegExp(client.clientName) }))

describe('ClientTable', () => {
  it('names its columns, without Status by default', () => {
    renderWithProviders(<ClientTable clients={clients} />)
    expect(screen.getAllByRole('columnheader').map(header => header.textContent))
      .toEqual(['Name', 'Client ID', 'Type', 'Created', 'Open'])
  })

  it('gives each client its name, client ID, type, created date and a View link', () => {
    renderWithProviders(<ClientTable clients={clients} />)
    for (const client of clients) {
      const row = getClientRow(client)
      expect(row.getAllByRole('cell').map(cell => cell.textContent)).toEqual([
        client.clientName,
        client.oAuthClientId,
        client.clientType,
        new Date(client.createdAt).toLocaleDateString(),
        'View',
      ])
      expect(row.getByRole('link', { name: 'View' })).toHaveAttribute('href', `/clients/${client.clientId}`)
    }
  })

  it('keeps the clients in the order given', () => {
    renderWithProviders(<ClientTable clients={[inactiveClient, activeClient]} />)
    const [, firstRow, secondRow] = screen.getAllByRole('row')
    expect(firstRow).toHaveTextContent('Second App')
    expect(secondRow).toHaveTextContent('First App')
  })

  it('shows Active and Inactive in a Status column when showStatus is set', () => {
    renderWithProviders(<ClientTable clients={clients} showStatus />)
    expect(screen.getAllByRole('columnheader').map(header => header.textContent))
      .toEqual(['Name', 'Client ID', 'Type', 'Status', 'Created', 'Open'])
    expect(getClientRow(activeClient).getAllByRole('cell')[3]).toHaveTextContent(/^Active$/)
    expect(getClientRow(inactiveClient).getAllByRole('cell')[3]).toHaveTextContent(/^Inactive$/)
  })

  it('shows no status when showStatus is not set', () => {
    renderWithProviders(<ClientTable clients={clients} />)
    expect(screen.queryByRole('columnheader', { name: 'Status' })).not.toBeInTheDocument()
    expect(screen.queryByText('Active')).not.toBeInTheDocument()
    expect(screen.queryByText('Inactive')).not.toBeInTheDocument()
  })
})
