import { useSearchParams, Navigate } from 'react-router-dom'

import { useQuery } from '@tanstack/react-query'

import { apiUrl } from '../api/client'
import { consentApi } from '../api/consentApi'
import { useAuth } from '../auth/useAuth'
import { ConsentArt } from '../components/ConsentArt'
import { Spinner } from '../components/Spinner'
import { SplitScreen } from '../components/SplitScreen'
import { useConsentDecision } from '../components/useConsentDecision'

const SCOPE_DESCRIPTIONS: Record<string, { label: string; description: string }> = {
  openid: {
    label: 'OpenID',
    description: 'Verify your identity',
  },
  profile: {
    label: 'Profile',
    description: 'Read your display name and username',
  },
  email: {
    label: 'Email',
    description: 'Read your email address',
  },
  'offline_access': {
    label: 'Offline access',
    description: 'Stay signed in after you close your browser',
  },
}

export function ConsentPage() {
  const { isAuthenticated, isLoading, user } = useAuth()
  const [searchParams] = useSearchParams()
  const { decision, handleApprove, handleDeny } = useConsentDecision()

  const clientId = searchParams.get('client_id') ?? ''
  const redirectUri = searchParams.get('redirect_uri') ?? ''
  const scope = searchParams.get('scope') ?? ''
  const state = searchParams.get('state') ?? ''
  const codeChallenge = searchParams.get('code_challenge') ?? ''
  const codeChallengeMethod = searchParams.get('code_challenge_method') ?? ''
  const nonce = searchParams.get('nonce') ?? ''

  const requestedScopes = scope.split(' ').filter(Boolean)

  const { data: antiforgery, isError: antiforgeryFailed } = useQuery({
    queryKey: ['consent', 'antiforgery'],
    queryFn: () => consentApi.getAntiforgeryToken().then(response => response.data),
    enabled: isAuthenticated,
    // Without a token neither button works, so a failure is shown at once instead of after retries.
    retry: false,
  })
  const canDecide = antiforgery !== undefined && decision === 'waiting'

  // The name is cosmetic: while it loads, or if it cannot be fetched, the requester is
  // labelled "An application", never with the client_id, and consent is never blocked on the name.
  const { data: consentClient } = useQuery({
    queryKey: ['consentClient', clientId],
    queryFn: () => consentApi.getConsentClient(clientId).then(response => response.data),
    enabled: isAuthenticated && clientId !== '',
    staleTime: Infinity,
  })
  const clientName = consentClient?.clientName

  if (isLoading) {
    return (
      <div className="flex min-h-screen items-center justify-center">
        <Spinner />
      </div>
    )
  }

  if (!isAuthenticated) {
    const returnUrl = encodeURIComponent(window.location.pathname + window.location.search)
    return <Navigate to={`/login?returnUrl=${returnUrl}`} replace />
  }

  if (!clientId || !redirectUri || !scope || !state || !codeChallenge || !codeChallengeMethod) {
    return (
      <div className="flex min-h-screen items-center justify-center px-4">
        <p className="text-center text-danger">Invalid authorization request — missing required parameters.</p>
      </div>
    )
  }

  const appName = clientName || 'An application'
  const userName = user?.displayName ?? user?.email ?? ''

  return (
    <SplitScreen
      art={
        <ConsentArt
          appName={appName}
          appNameInSentence={clientName || 'an application'}
          userName={userName}
          permissionCount={requestedScopes.length}
          decision={decision}
        />
      }
    >
      <div className="flex flex-col gap-6 text-base">
        <div>
          <h1 className="title">Authorize access</h1>
          <p className="mt-2 wrap-break-word text-muted">
            <span className="font-semibold text-ink">{appName}</span>
            {' '}is requesting access to your account
          </p>
        </div>

        <div>
          <h2 className="heading">Requested permissions</h2>
          <ul className="mt-2 divide-y divide-line">
            {requestedScopes.map(scopeValue => {
              const info = SCOPE_DESCRIPTIONS[scopeValue]
              return (
                <li key={scopeValue} className="py-3">
                  <p className="font-semibold wrap-break-word">{info?.label ?? scopeValue}</p>
                  {info?.description && <p className="text-muted">{info.description}</p>}
                </li>
              )
            })}
          </ul>
        </div>

        {antiforgeryFailed ? (
          <p role="alert" className="banner-danger">
            Could not prepare the consent request. Reload the page to try again.
          </p>
        ) : null}

        <div className="flex flex-col gap-3">
          {/* Approve — native form POST so the browser follows the 302 redirect */}
          <form method="post" action={apiUrl('/connect/consent')} aria-label="Approve access" onSubmit={handleApprove}>
            <input type="hidden" name="client_id" value={clientId} />
            {requestedScopes.map(s => (
              <input key={s} type="hidden" name="scope" value={s} />
            ))}
            <input type="hidden" name="redirect_uri" value={redirectUri} />
            <input type="hidden" name="state" value={state} />
            <input type="hidden" name="code_challenge" value={codeChallenge} />
            <input type="hidden" name="code_challenge_method" value={codeChallengeMethod} />
            {nonce && <input type="hidden" name="nonce" value={nonce} />}
            {antiforgery ? (
              <input type="hidden" name={antiforgery.fieldName} value={antiforgery.token} />
            ) : null}

            <button type="submit" disabled={!canDecide} className="btn-primary w-full">
              Allow access
            </button>
          </form>

          {/* Deny — native form POST; the server validates redirect_uri and redirects with access_denied */}
          <form method="post" action={apiUrl('/connect/consent/deny')} aria-label="Deny access" onSubmit={handleDeny}>
            <input type="hidden" name="client_id" value={clientId} />
            <input type="hidden" name="redirect_uri" value={redirectUri} />
            <input type="hidden" name="state" value={state} />
            {antiforgery ? (
              <input type="hidden" name={antiforgery.fieldName} value={antiforgery.token} />
            ) : null}

            <button type="submit" disabled={!canDecide} className="btn-quiet w-full">
              Deny
            </button>
          </form>
        </div>

        <p className="wrap-break-word text-muted">
          Authorizing as{' '}
          <span className="font-semibold text-ink">{userName}</span>
        </p>
      </div>
    </SplitScreen>
  )
}
