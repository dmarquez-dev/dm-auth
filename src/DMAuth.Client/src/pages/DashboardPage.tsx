import { useCallback, useEffect, useRef, useState } from 'react'
import { Link } from 'react-router-dom'

import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type { OAuthClient } from '../types/client'
import type { UserConsent } from '../types/consent'
import { clientApi } from '../api/clientApi'
import { consentApi } from '../api/consentApi'
import { apiErrorMessage } from '../api/errorMessage'
import { useAuth } from '../auth/useAuth'
import { ClientTable } from '../components/ClientTable'
import { ConnectionBoard } from '../components/ConnectionBoard'
import { prefersReducedMotion } from '../components/prefersReducedMotion'

/** How long animate-card-leave takes, its delay included. */
const CARD_LEAVE_MS = 750

const byActiveThenNewest = (left: OAuthClient, right: OAuthClient) =>
  Number(right.isActive) - Number(left.isActive) || Date.parse(right.createdAt) - Date.parse(left.createdAt)

const byNewestGrant = (left: UserConsent, right: UserConsent) =>
  Date.parse(right.grantedAt) - Date.parse(left.grantedAt)

export function DashboardPage() {
  const { user } = useAuth()
  const queryClient = useQueryClient()
  const appsHeadingRef = useRef<HTMLHeadingElement>(null)
  const pressedRevokeRef = useRef<HTMLButtonElement>(null)
  const withdrawalRef = useRef<{ consentId: string; timer: number } | null>(null)
  const [leavingConsentId, setLeavingConsentId] = useState<string | null>(null)

  const { data: clients, isError: hasClientsFailed } = useQuery({
    queryKey: ['clients'],
    queryFn: () => clientApi.listClients().then(response => response.data),
  })

  const { data: consents, isError: hasConsentsFailed } = useQuery({
    queryKey: ['consents'],
    queryFn: () => consentApi.listConsents().then(response => response.data),
  })

  // The app is taken out of the cached list first, so it stays away while the refresh runs or if it fails.
  const removeConsent = useCallback((consentId: string) => {
    withdrawalRef.current = null
    queryClient.setQueryData<UserConsent[]>(['consents'], current =>
      current?.filter(consent => consent.consentId !== consentId)
    )
    void queryClient.invalidateQueries({ queryKey: ['consents'] })
    setLeavingConsentId(null)
  }, [queryClient])

  useEffect(() => () => {
    const withdrawal = withdrawalRef.current
    if (withdrawal === null) return
    window.clearTimeout(withdrawal.timer)
    removeConsent(withdrawal.consentId)
  }, [removeConsent])

  const revoke = useMutation({
    mutationFn: (consentId: string) => consentApi.revokeConsent(consentId),
    onSuccess: (_, consentId) => {
      // An answer from before this revoke would take the card away in the middle of its animation.
      void queryClient.cancelQueries({ queryKey: ['consents'] })
      const heading = appsHeadingRef.current
      heading?.focus()
      // Without a heading the page has gone, and there is no card left to animate.
      if (heading === null || prefersReducedMotion()) {
        removeConsent(consentId)
        return
      }
      setLeavingConsentId(consentId)
      withdrawalRef.current = {
        consentId,
        timer: window.setTimeout(() => removeConsent(consentId), CARD_LEAVE_MS),
      }
    },
  })

  // A browser takes focus from a button that becomes disabled, and the button can take it back only
  // once the render that enables it is done. Focus on anything but the body is where the user moved it.
  const hasRevokeFailed = revoke.isError
  useEffect(() => {
    if (hasRevokeFailed && document.activeElement === document.body) pressedRevokeRef.current?.focus()
  }, [hasRevokeFailed])

  const handleRevoke = (consentId: string, button: HTMLButtonElement) => {
    pressedRevokeRef.current = button
    revoke.mutate(consentId)
  }

  const sortedClients = clients?.toSorted(byActiveThenNewest)

  return (
    <div className="flex flex-col gap-10">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div className="min-w-0">
          <h1 className="title wrap-anywhere">Welcome back, {user?.displayName}</h1>
          <p className="mt-1 text-muted">Every app that signs in through DM Auth, and every app you let in.</p>
        </div>
        <Link to="/clients/new" className="btn-primary">New client</Link>
      </div>

      <ConnectionBoard
        displayName={user?.displayName}
        username={user?.username}
        clients={sortedClients}
        hasClientsFailed={hasClientsFailed}
        consents={consents?.toSorted(byNewestGrant)}
        hasConsentsFailed={hasConsentsFailed}
        appsHeadingRef={appsHeadingRef}
        leavingConsentId={leavingConsentId}
        isRevokeDisabled={revoke.isPending || leavingConsentId !== null}
        revokeError={revoke.isError ? apiErrorMessage(revoke.error, 'Failed to revoke access.') : null}
        onRevoke={handleRevoke}
      />

      {sortedClients !== undefined && sortedClients.length > 0 ? (
        <section aria-label="Client list">
          <ClientTable clients={sortedClients} />
        </section>
      ) : null}
    </div>
  )
}
