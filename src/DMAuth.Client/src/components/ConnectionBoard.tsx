import { useId, useState } from 'react'
import type { ReactNode, Ref } from 'react'
import { Link } from 'react-router-dom'

import type { OAuthClient } from '../types/client'
import type { UserConsent } from '../types/consent'
import { ConnectionLine } from './ConnectionLine'
import { cardToCirclePath, circleToCardPath } from './connectionPaths'

const DRAWN_CARDS = 4

// Written out in full, because Tailwind cannot see built class names.
const CLIENT_DELAYS = ['line-delay-client-1', 'line-delay-client-2', 'line-delay-client-3', 'line-delay-client-4']
const APP_DELAYS = ['line-delay-app-1', 'line-delay-app-2', 'line-delay-app-3', 'line-delay-app-4']

// Equal rows that fill the height the lines share, so that each line meets the middle of its card.
// The space between cards is padding inside a row: a grid gap would move the cards off their lines.
const CARD_LIST_CLASS = 'grid auto-rows-fr grid-cols-1'
const CARD_ROW_CLASS = 'flex items-center py-2'
const CARD_CLASS = 'panel flex w-full min-w-0 items-center justify-between gap-4 px-5 py-4'

// Not display: none, which would draw the lines again each time the window grows past the breakpoint.
const LINES_CLASS = 'invisible absolute wide:visible wide:relative wide:row-start-2'

interface BoardSideProps {
  heading: string
  headingRef?: Ref<HTMLHeadingElement>
  banner?: ReactNode
  className: string
  children: ReactNode
  viewAll: ReactNode
}

// Its three rows are the board's own, which keeps the cards level with the lines and the circle.
const BoardSide = ({ heading, headingRef, banner, className, children, viewAll }: BoardSideProps) => {
  const headingId = useId()

  return (
    <section
      aria-labelledby={headingId}
      className={`wide:row-span-3 wide:row-start-1 wide:grid wide:grid-cols-1 wide:grid-rows-subgrid ${className}`}
    >
      <div className="pb-2">
        <h2 id={headingId} ref={headingRef} tabIndex={headingRef ? -1 : undefined} className={`heading ${headingRef ? 'outline-none' : ''}`}>
          {heading}
        </h2>
        {banner}
      </div>
      {children}
      <div>{viewAll}</div>
    </section>
  )
}

const LoadingCards = ({ label }: { label: string }) => (
  <div role="status" aria-label={label} className={CARD_LIST_CLASS}>
    {[0, 1].map(index => (
      <div key={index} className={CARD_ROW_CLASS}>
        <div className="skeleton h-20 w-full" />
      </div>
    ))}
  </div>
)

const LoadError = ({ children }: { children: ReactNode }) => (
  <p role="alert" className="banner-danger my-2 self-center">{children}</p>
)

const EmptySide = ({ children }: { children: ReactNode }) => (
  <div className="my-2 self-center rounded-panel border border-dashed border-control p-6 text-center text-muted">
    {children}
  </div>
)

const ViewAllLink = ({ to, children }: { to: string; children: ReactNode }) => (
  <Link to={to} className="link mt-2 inline-flex min-h-11 items-center">{children}</Link>
)

const ClientCard = ({ client }: { client: OAuthClient }) => {
  const nameId = useId()

  return (
    <article aria-labelledby={nameId} className={CARD_CLASS}>
      <div className="min-w-0">
        <h3 id={nameId} className="name wrap-anywhere">{client.clientName}</h3>
        <p className="text-small text-muted">{client.clientType}</p>
      </div>
      <span className={`shrink-0 ${client.isActive ? 'badge-active' : 'badge-inactive'}`}>
        {client.isActive ? 'Active' : 'Inactive'}
      </span>
    </article>
  )
}

interface AppCardProps {
  consent: UserConsent
  isLeaving: boolean
  isRevokeDisabled: boolean
  onRevoke: () => void
  onHoverChange: (isHovered: boolean) => void
  onFocusChange: (isFocused: boolean) => void
}

const AppCard = ({ consent, isLeaving, isRevokeDisabled, onRevoke, onHoverChange, onFocusChange }: AppCardProps) => {
  const nameId = useId()

  const handleRevoke = () => {
    // Disabling the pressed button drops its focus without a blur event.
    onFocusChange(false)
    onRevoke()
  }

  return (
    <article
      aria-labelledby={nameId}
      onPointerEnter={() => onHoverChange(true)}
      onPointerLeave={() => onHoverChange(false)}
      onFocus={() => onFocusChange(true)}
      onBlur={() => onFocusChange(false)}
      className={`${CARD_CLASS} ${isLeaving ? 'animate-card-leave' : ''}`}
    >
      <div className="min-w-0">
        <h3 id={nameId} className="name wrap-anywhere">{consent.clientName}</h3>
        <p className="text-small text-muted">{`Granted ${new Date(consent.grantedAt).toLocaleDateString()}`}</p>
      </div>
      <button
        type="button"
        onClick={handleRevoke}
        disabled={isRevokeDisabled}
        aria-label={`Revoke ${consent.clientName}`}
        className="btn-danger shrink-0"
      >
        Revoke
      </button>
    </article>
  )
}

const UserCircle = ({ displayName, username }: { displayName?: string; username?: string }) => (
  <div className="mx-auto flex size-62.5 animate-ring-late flex-col items-center justify-center rounded-full bg-primary p-8 text-center text-on-primary wide:col-start-3 wide:row-start-2 wide:self-center">
    <p className="heading line-clamp-3 max-w-full wrap-anywhere">{displayName}</p>
    <p className="line-clamp-2 max-w-full wrap-anywhere">{username}</p>
    <Link
      to="/profile"
      className="mt-3 inline-flex min-h-11 items-center px-3 font-semibold underline focus-visible:ring-8 focus-visible:ring-on-primary"
    >
      Edit profile
    </Link>
  </div>
)

export interface ConnectionBoardProps {
  displayName?: string
  username?: string
  /** In the order to draw them; undefined until they have loaded. */
  clients?: OAuthClient[]
  hasClientsFailed: boolean
  /** In the order to draw them; undefined until they have loaded. */
  consents?: UserConsent[]
  hasConsentsFailed: boolean
  appsHeadingRef: Ref<HTMLHeadingElement>
  /** The app whose card and line are on their way out. */
  leavingConsentId: string | null
  isRevokeDisabled: boolean
  revokeError: string | null
  onRevoke: (consentId: string) => void
}

export function ConnectionBoard({
  displayName,
  username,
  clients,
  hasClientsFailed,
  consents,
  hasConsentsFailed,
  appsHeadingRef,
  leavingConsentId,
  isRevokeDisabled,
  revokeError,
  onRevoke,
}: ConnectionBoardProps) {
  const [hoveredConsentId, setHoveredConsentId] = useState<string | null>(null)
  const [focusedConsentId, setFocusedConsentId] = useState<string | null>(null)

  const drawnClients = clients?.slice(0, DRAWN_CARDS) ?? []
  const drawnConsents = consents?.slice(0, DRAWN_CARDS) ?? []

  return (
    <div className="flex flex-col gap-8 wide:grid wide:grid-cols-[minmax(260px,1fr)_minmax(60px,.45fr)_250px_minmax(60px,.45fr)_minmax(260px,1fr)] wide:grid-rows-[auto_1fr_auto] wide:justify-center wide:gap-0">
      <BoardSide
        heading="Clients you registered"
        className="wide:col-start-1"
        viewAll={clients && clients.length > DRAWN_CARDS ? (
          <ViewAllLink to="/clients">{`View all ${clients.length} clients`}</ViewAllLink>
        ) : null}
      >
        {clients === undefined ? (
          hasClientsFailed
            ? <LoadError>Could not load your clients.</LoadError>
            : <LoadingCards label="Loading clients" />
        ) : clients.length === 0 ? (
          <EmptySide>
            <p>No clients yet.</p>
            <Link to="/clients/new" className="link inline-flex min-h-11 items-center">Register your first client</Link>
          </EmptySide>
        ) : (
          <ul className={CARD_LIST_CLASS}>
            {drawnClients.map(client => (
              <li key={client.clientId} className={CARD_ROW_CLASS}>
                <ClientCard client={client} />
              </li>
            ))}
          </ul>
        )}
      </BoardSide>

      <div className={`${LINES_CLASS} wide:col-start-2`}>
        {drawnClients.map((client, index) => (
          <ConnectionLine
            key={client.clientId}
            path={cardToCirclePath(index, drawnClients.length)}
            tone={client.isActive ? 'client' : 'inactive'}
            className={`animate-line-draw ${CLIENT_DELAYS[index]}`}
          />
        ))}
      </div>

      <UserCircle displayName={displayName} username={username} />

      <div className={`${LINES_CLASS} wide:col-start-4`}>
        {drawnConsents.map(({ consentId }, index) => (
          <ConnectionLine
            key={consentId}
            path={circleToCardPath(index, drawnConsents.length)}
            tone="app"
            isThick={consentId === hoveredConsentId || consentId === focusedConsentId}
            className={consentId === leavingConsentId ? 'animate-line-withdraw' : `animate-line-draw ${APP_DELAYS[index]}`}
          />
        ))}
      </div>

      <BoardSide
        heading="Apps with access to you"
        headingRef={appsHeadingRef}
        banner={revokeError === null ? null : (
          <p role="alert" className="banner-danger mt-2">{revokeError}</p>
        )}
        className="wide:col-start-5"
        viewAll={consents && consents.length > DRAWN_CARDS ? (
          <ViewAllLink to="/connected-apps">{`View all ${consents.length} connected apps`}</ViewAllLink>
        ) : null}
      >
        {consents === undefined ? (
          hasConsentsFailed
            ? <LoadError>Could not load your connected apps.</LoadError>
            : <LoadingCards label="Loading connected apps" />
        ) : consents.length === 0 ? (
          <EmptySide><p>You have not connected any apps.</p></EmptySide>
        ) : (
          <ul className={CARD_LIST_CLASS}>
            {drawnConsents.map(consent => (
              <li key={consent.consentId} className={CARD_ROW_CLASS}>
                <AppCard
                  consent={consent}
                  isLeaving={consent.consentId === leavingConsentId}
                  isRevokeDisabled={isRevokeDisabled}
                  onRevoke={() => onRevoke(consent.consentId)}
                  onHoverChange={isHovered => setHoveredConsentId(isHovered ? consent.consentId : null)}
                  onFocusChange={isFocused => setFocusedConsentId(isFocused ? consent.consentId : null)}
                />
              </li>
            ))}
          </ul>
        )}
      </BoardSide>
    </div>
  )
}
