import { useId, useRef } from 'react'

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type { UserConsent } from '../types/consent'
import { consentApi } from '../api/consentApi'
import { apiErrorMessage } from '../api/errorMessage'

const REVOKE_FALLBACK_MESSAGE = 'Failed to revoke access.'

interface ConsentCardProps {
  consent: UserConsent
  onRevoke: (consentId: string) => void
  isRevoking: boolean
}

const ConsentCard = ({ consent, onRevoke, isRevoking }: ConsentCardProps) => {
  const headingId = useId()

  return (
    <article aria-labelledby={headingId} className="panel">
      <div className="flex items-start justify-between gap-4">
        <div className="min-w-0">
          <h2 id={headingId} className="name wrap-anywhere">{consent.clientName}</h2>
          <p className="mt-1 text-small text-muted">
            {`Granted ${new Date(consent.grantedAt).toLocaleDateString()}`}
          </p>
        </div>
        <button
          type="button"
          onClick={() => onRevoke(consent.consentId)}
          disabled={isRevoking}
          aria-label={`Revoke ${consent.clientName}`}
          className="btn-danger shrink-0"
        >
          Revoke
        </button>
      </div>
      <ul className="mt-4 flex flex-wrap gap-2">
        {consent.grantedScopes.map(scope => (
          <li key={scope} className="badge bg-art font-mono">
            {scope}
          </li>
        ))}
      </ul>
    </article>
  )
}

export function ConnectedAppsPage() {
  const queryClient = useQueryClient()
  const headingRef = useRef<HTMLHeadingElement>(null)

  const { data: consents = [], isLoading, isError } = useQuery({
    queryKey: ['consents'],
    queryFn: () => consentApi.listConsents().then(response => response.data),
  })

  const revoke = useMutation({
    mutationFn: (consentId: string) => consentApi.revokeConsent(consentId),
    onSuccess: () => {
      headingRef.current?.focus()
      queryClient.invalidateQueries({ queryKey: ['consents'] })
    },
  })

  const sortedConsents = consents.toSorted(
    (left, right) => Date.parse(right.grantedAt) - Date.parse(left.grantedAt)
  )

  return (
    <div>
      <h1 ref={headingRef} tabIndex={-1} className="title mb-6 outline-none">
        Connected apps
      </h1>

      {revoke.isError ? (
        <p role="alert" className="banner-danger mb-4">
          {apiErrorMessage(revoke.error, REVOKE_FALLBACK_MESSAGE)}
        </p>
      ) : null}

      {isLoading ? (
        <div role="status" aria-label="Loading connected apps" className="grid gap-4 wide:grid-cols-3">
          {[...Array(3)].map((_, index) => (
            <div key={index} className="skeleton h-36" />
          ))}
        </div>
      ) : isError ? (
        <p role="alert" className="banner-danger">
          Could not load your connected apps.
        </p>
      ) : sortedConsents.length === 0 ? (
        <div className="rounded-panel border border-dashed border-control px-6 py-12 text-center">
          <p className="text-muted">You have not connected any apps.</p>
        </div>
      ) : (
        <div className="grid gap-4 wide:grid-cols-3">
          {sortedConsents.map(consent => (
            <ConsentCard
              key={consent.consentId}
              consent={consent}
              onRevoke={consentId => revoke.mutate(consentId)}
              isRevoking={revoke.isPending}
            />
          ))}
        </div>
      )}
    </div>
  )
}
