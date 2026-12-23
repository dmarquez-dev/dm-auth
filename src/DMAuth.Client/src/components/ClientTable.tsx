import { Link } from 'react-router-dom'

import type { OAuthClient } from '../types/client'

export interface ClientTableProps {
  clients: OAuthClient[]
  showStatus?: boolean
}

export function ClientTable({ clients, showStatus = false }: ClientTableProps) {
  return (
    <div className="panel">
      {/* relative keeps the visually hidden header inside the scrolling box. */}
      <div className="relative overflow-x-auto">
        <table className="w-full text-left whitespace-nowrap">
          <thead className="text-small text-muted">
            <tr>
              <th scope="col" className="pr-6 pb-3 font-semibold">Name</th>
              <th scope="col" className="pr-6 pb-3 font-semibold">Client ID</th>
              <th scope="col" className="pr-6 pb-3 font-semibold">Type</th>
              {showStatus && <th scope="col" className="pr-6 pb-3 font-semibold">Status</th>}
              <th scope="col" className="pr-6 pb-3 font-semibold">Created</th>
              <th scope="col" className="pb-3"><span className="sr-only">Open</span></th>
            </tr>
          </thead>
          <tbody>
            {clients.map(client => (
              <tr key={client.clientId} className="border-t border-line">
                <td className="name py-3 pr-6">{client.clientName}</td>
                <td className="py-3 pr-6 font-mono text-small text-muted">{client.oAuthClientId}</td>
                <td className="py-3 pr-6">{client.clientType}</td>
                {showStatus && (
                  <td className="py-3 pr-6">
                    <span className={client.isActive ? 'badge-active' : 'badge-inactive'}>
                      {client.isActive ? 'Active' : 'Inactive'}
                    </span>
                  </td>
                )}
                <td className="py-3 pr-6 text-muted">{new Date(client.createdAt).toLocaleDateString()}</td>
                <td className="py-3 pr-1 text-right">
                  <Link to={`/clients/${client.clientId}`} className="link inline-flex min-h-11 items-center px-2">
                    View
                  </Link>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
