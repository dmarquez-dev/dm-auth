import { useRef } from 'react'
import { Link } from 'react-router-dom'

import { useQuery } from '@tanstack/react-query'

import { clientApi } from '../api/clientApi'
import { ClientTable } from '../components/ClientTable'

export function ClientsPage() {
  const headingRef = useRef<HTMLHeadingElement>(null)

  const { data: clients = [], isLoading, isError, refetch } = useQuery({
    queryKey: ['clients'],
    queryFn: () => clientApi.listClients().then(response => response.data),
  })

  const handleRetry = () => {
    // The button leaves the page while the list loads, so focus moves to the heading.
    headingRef.current?.focus()
    void refetch()
  }

  return (
    <div>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-4">
        <h1 ref={headingRef} tabIndex={-1} className="title outline-none">Clients</h1>
        <Link to="/clients/new" className="btn-primary">
          <svg aria-hidden="true" className="size-4" fill="none" viewBox="0 0 24 24" strokeWidth={2} stroke="currentColor">
            <path strokeLinecap="round" strokeLinejoin="round" d="M12 4.5v15m7.5-7.5h-15" />
          </svg>
          New client
        </Link>
      </div>

      {isLoading ? (
        <div role="status" aria-label="Loading clients" className="flex flex-col gap-3">
          {[...Array(3)].map((_, index) => (
            <div key={index} data-testid="client-placeholder" className="skeleton h-16" />
          ))}
        </div>
      ) : isError ? (
        <div className="flex flex-col items-start gap-4">
          <p role="alert" className="banner-danger w-full">
            Could not load your clients.
          </p>
          <button type="button" onClick={handleRetry} className="btn-quiet">
            Try again
          </button>
        </div>
      ) : clients.length === 0 ? (
        <div className="rounded-panel border border-dashed border-control px-6 py-12 text-center">
          <p className="text-muted">No clients yet.</p>
          <Link to="/clients/new" className="link mt-3 inline-block">
            Register your first client
          </Link>
        </div>
      ) : (
        <ClientTable clients={clients} showStatus />
      )}
    </div>
  )
}
