import { useLocation, useNavigate } from 'react-router-dom'

import { describe, it, expect } from 'vitest'
import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'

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

// Shows the current address, with a button that goes back one history entry.
function AddressProbe() {
  const { pathname } = useLocation()
  const navigate = useNavigate()
  return (
    <>
      <p role="status">{pathname}</p>
      <button type="button" onClick={() => navigate(-1)}>Back</button>
    </>
  )
}

const renderOnClientsPage = () =>
  renderWithProviders(
    <>
      <ClientTable clients={clients} />
      <AddressProbe />
    </>,
    { initialEntries: ['/clients'] },
  )

const getClientRow = (client: OAuthClient) =>
  within(screen.getByRole('row', { name: new RegExp(client.clientName) }))

describe('ClientTable', () => {
  it('names its columns, without Status by default', () => {
    renderWithProviders(<ClientTable clients={clients} />)
    expect(screen.getAllByRole('columnheader').map(header => header.textContent))
      .toEqual(['Name', 'Client ID', 'Type', 'Created'])
  })

  it('gives each client its name as a link, its client ID, type and created date', () => {
    renderWithProviders(<ClientTable clients={clients} />)
    for (const client of clients) {
      const row = getClientRow(client)
      expect(row.getAllByRole('cell').map(cell => cell.textContent)).toEqual([
        client.clientName,
        client.oAuthClientId,
        client.clientType,
        new Date(client.createdAt).toLocaleDateString(),
      ])
      expect(row.getByRole('link', { name: client.clientName }))
        .toHaveAttribute('href', `/clients/${client.clientId}`)
      expect(row.queryByRole('link', { name: 'View' })).not.toBeInTheDocument()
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
      .toEqual(['Name', 'Client ID', 'Type', 'Status', 'Created'])
    expect(getClientRow(activeClient).getAllByRole('cell')[3]).toHaveTextContent(/^Active$/)
    expect(getClientRow(inactiveClient).getAllByRole('cell')[3]).toHaveTextContent(/^Inactive$/)
  })

  it('shows no status when showStatus is not set', () => {
    renderWithProviders(<ClientTable clients={clients} />)
    expect(screen.queryByRole('columnheader', { name: 'Status' })).not.toBeInTheDocument()
    expect(screen.queryByText('Active')).not.toBeInTheDocument()
    expect(screen.queryByText('Inactive')).not.toBeInTheDocument()
  })

  it('opens the client when its row is pressed outside the name link', async () => {
    const user = userEvent.setup()
    renderOnClientsPage()
    await user.click(screen.getByRole('cell', { name: 'Confidential' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^\/clients\/c2$/)
  })

  it.each(['Control', 'Meta', 'Shift', 'Alt'])('stays on the page when a row is pressed with %s held', async key => {
    const user = userEvent.setup()
    renderOnClientsPage()
    await user.keyboard(`{${key}>}`)
    await user.click(screen.getByRole('cell', { name: 'Confidential' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^\/clients$/)
  })

  it.each(['MouseRight', 'MouseMiddle'])('stays on the page when a row is pressed with %s', async button => {
    const user = userEvent.setup()
    renderOnClientsPage()
    await user.pointer({ target: screen.getByRole('cell', { name: 'Confidential' }), keys: `[${button}]` })
    expect(screen.getByRole('status')).toHaveTextContent(/^\/clients$/)
  })

  it('stays on the page when the press ends a selection of the client ID', async () => {
    const user = userEvent.setup()
    renderOnClientsPage()
    const clientIdCell = screen.getByRole('cell', { name: 'oauth-two' })
    await user.pointer([
      { target: clientIdCell, offset: 0, keys: '[MouseLeft>]' },
      { target: clientIdCell, offset: 'oauth-two'.length },
      { keys: '[/MouseLeft]' },
    ])
    expect(window.getSelection()?.toString()).toBe('oauth-two')
    expect(screen.getByRole('status')).toHaveTextContent(/^\/clients$/)
  })

  it('opens the client once when its name link is pressed, so one step back returns', async () => {
    const user = userEvent.setup()
    renderOnClientsPage()
    await user.click(screen.getByRole('link', { name: 'Second App' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^\/clients\/c2$/)
    await user.click(screen.getByRole('button', { name: 'Back' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^\/clients$/)
  })

  it('has one tab stop per row, on the name link', async () => {
    const user = userEvent.setup()
    renderOnClientsPage()
    await user.tab()
    expect(screen.getByRole('link', { name: 'First App' })).toHaveFocus()
    await user.tab()
    expect(screen.getByRole('link', { name: 'Second App' })).toHaveFocus()
    await user.tab()
    expect(screen.getByRole('button', { name: 'Back' })).toHaveFocus()
  })
})
