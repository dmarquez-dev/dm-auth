import { useId, useRef } from 'react'

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'

import type { UserConsent } from '../types/consent'
import { consentApi } from '../api/consentApi'

const REVOKE_FALLBACK_MESSAGE = 'Failed to revoke access.'

function revokeErrorMessage(error: Error): string {
  return isAxiosError<{ message?: string }>(error)
    ? (error.response?.data?.message ?? REVOKE_FALLBACK_MESSAGE)
    : REVOKE_FALLBACK_MESSAGE
}

interface ConsentCardProps {
  consent: UserConsent
  onRevoke: (consentId: string) => void
  isRevoking: boolean
}

const ConsentCard = ({ consent, onRevoke, isRevoking }: ConsentCardProps) => {
  const headingId = useId()

  return (
    <article aria-labelledby={headingId} className="rounded-xl border border-gray-200 bg-white p-6">
      <div className="flex items-start justify-between gap-4">
        <div>
          <h2 id={headingId} className="text-base font-semibold text-gray-900">{consent.clientName}</h2>
          <p className="mt-1 text-xs text-gray-500">
            {`Granted ${new Date(consent.grantedAt).toLocaleDateString()}`}
          </p>
        </div>
        <button
          type="button"
          onClick={() => onRevoke(consent.consentId)}
          disabled={isRevoking}
          aria-label={`Revoke ${consent.clientName}`}
          className="shrink-0 rounded-md border border-red-300 px-3 py-1.5 text-sm font-medium text-red-700 hover:bg-red-50 focus:outline-none focus:ring-2 focus:ring-red-500 disabled:opacity-60 transition-colors"
        >
          Revoke
        </button>
      </div>
      <ul className="mt-4 flex flex-wrap gap-2">
        {consent.grantedScopes.map(scope => (
          <li key={scope} className="rounded-full bg-gray-100 px-2 py-0.5 font-mono text-xs text-gray-700">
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
    <div className="max-w-2xl">
      <h1 ref={headingRef} tabIndex={-1} className="mb-6 text-2xl font-semibold text-gray-900 focus:outline-none">
        Connected apps
      </h1>

      {revoke.isError ? (
        <p role="alert" className="mb-4 rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
          {revokeErrorMessage(revoke.error)}
        </p>
      ) : null}

      {isLoading ? (
        <div role="status" aria-label="Loading connected apps" className="flex flex-col gap-4">
          {[...Array(3)].map((_, index) => (
            <div key={index} className="h-28 animate-pulse rounded-xl bg-gray-100" />
          ))}
        </div>
      ) : isError ? (
        <p role="alert" className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
          Could not load your connected apps.
        </p>
      ) : sortedConsents.length === 0 ? (
        <div className="rounded-xl border border-dashed border-gray-300 px-6 py-12 text-center">
          <p className="text-sm text-gray-500">You have not connected any apps.</p>
        </div>
      ) : (
        <div className="flex flex-col gap-4">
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
