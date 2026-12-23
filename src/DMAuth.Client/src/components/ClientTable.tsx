import type { MouseEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'

import type { OAuthClient } from '../types/client'

export interface ClientTableProps {
  clients: OAuthClient[]
  showStatus?: boolean
}

// One look for a hovered row and for keyboard focus on its link. It grows only where motion is welcome.
// The inset ring fills the row, because a scaled row shows thin gaps between its cells' backgrounds.
const ROW_CLASS = 'cursor-pointer border-t border-line transition duration-200 '
  + 'hover:bg-art hover:inset-ring-32 hover:inset-ring-art hover:shadow-lg hover:shadow-page motion-safe:hover:scale-101 '
  + 'has-focus-visible:bg-art has-focus-visible:inset-ring-32 has-focus-visible:inset-ring-art has-focus-visible:shadow-lg has-focus-visible:shadow-page motion-safe:has-focus-visible:scale-101'

const clientPath = (client: OAuthClient) => `/clients/${client.clientId}`

export function ClientTable({ clients, showStatus = false }: ClientTableProps) {
  const navigate = useNavigate()

  // A click event comes from the primary button only.
  const handleRowClick = (event: MouseEvent, client: OAuthClient) => {
    // The name link has already opened the client.
    if (event.defaultPrevented) return
    if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
    // The press ended a text selection, such as a client ID to copy.
    if (window.getSelection()?.toString()) return
    void navigate(clientPath(client))
  }

  return (
    <div className="panel">
      {/* The scrolling box covers the panel's padding, which leaves room for a row to grow and cast its shadow. */}
      <div className="-m-6 overflow-x-auto p-6">
        <table className="w-full text-left whitespace-nowrap">
          <thead className="text-small text-muted">
            <tr>
              <th scope="col" className="pr-6 pb-3 pl-3 font-semibold">Name</th>
              <th scope="col" className="pr-6 pb-3 font-semibold">Client ID</th>
              <th scope="col" className="pr-6 pb-3 font-semibold">Type</th>
              {showStatus && <th scope="col" className="pr-6 pb-3 font-semibold">Status</th>}
              <th scope="col" className="pr-3 pb-3 font-semibold">Created</th>
            </tr>
          </thead>
          <tbody>
            {clients.map(client => (
              <tr key={client.clientId} onClick={event => handleRowClick(event, client)} className={ROW_CLASS}>
                <td className="name py-3 pr-6 pl-3">
                  <Link to={clientPath(client)} className="text-primary hover:underline">{client.clientName}</Link>
                </td>
                <td className="py-3 pr-6 font-mono text-small text-muted">{client.oAuthClientId}</td>
                <td className="py-3 pr-6">{client.clientType}</td>
                {showStatus && (
                  <td className="py-3 pr-6">
                    <span className={client.isActive ? 'badge-active' : 'badge-inactive'}>
                      {client.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                )}
                <td className="py-3 pr-3 text-muted">{new Date(client.createdAt).toLocaleDateString()}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
