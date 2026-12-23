import { useId, useState } from 'react'
import type { MouseEvent, ReactNode, Ref } from 'react'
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
const CARD_CLASS = 'panel relative flex items-center justify-between gap-4 px-5 py-4 duration-200'
const RAISED_CLASS = 'bg-art shadow-lg/40 motion-safe:-translate-y-0.5'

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

interface CardProps {
  labelledBy: string
  isRaised: boolean
  isLeaving?: boolean
  onHoverChange: (isHovered: boolean) => void
  onFocusChange: (isFocused: boolean) => void
  children: ReactNode
}

// The outer element stays still and takes the pointer, or a pointer at the card's lower edge would lift
// the card off itself, drop it back, and so on. Whatever a card holds counts as its hover area too, so
// nothing in it may reach past the card at rest and then move away with it.
const Card = ({ labelledBy, isRaised, isLeaving = false, onHoverChange, onFocusChange, children }: CardProps) => (
  <div
    onPointerEnter={() => onHoverChange(true)}
    onPointerLeave={() => onHoverChange(false)}
    onFocus={() => onFocusChange(true)}
    onBlur={() => onFocusChange(false)}
    className="w-full min-w-0"
  >
    <article
      aria-labelledby={labelledBy}
      className={`${CARD_CLASS} ${isLeaving ? 'animate-card-leave transition-[background-color,box-shadow]' : 'transition-[translate,background-color,box-shadow]'} ${isRaised && !isLeaving ? RAISED_CLASS : ''}`}
    >
      {children}
    </article>
  </div>
)

interface ClientCardProps extends Pick<CardProps, 'isRaised' | 'onHoverChange' | 'onFocusChange'> {
  client: OAuthClient
}

// The link's ::after makes the whole card pressable, its 1px border included. On a lifted card it reaches
// 2px further down, which keeps its lower edge, and so the hover area, where it was.
const CARD_LINK_CLASS = 'after:absolute after:-inset-px hover:underline'
const RAISED_CARD_LINK_CLASS = 'motion-safe:after:-bottom-0.75'

const ClientCard = ({ client, ...cardProps }: ClientCardProps) => {
  const nameId = useId()

  return (
    <Card labelledBy={nameId} {...cardProps}>
      <div className="min-w-0">
        <h3 id={nameId} className="name wrap-anywhere">
          <Link
            to={`/clients/${client.clientId}`}
            className={`${CARD_LINK_CLASS} ${cardProps.isRaised ? RAISED_CARD_LINK_CLASS : ''}`}
          >
            {client.clientName}
          </Link>
        </h3>
        <p className="text-small text-muted">{client.clientType}</p>
      </div>
      <span className={`shrink-0 ${client.isActive ? 'badge-active' : 'badge-inactive'}`}>
        {client.isActive ? 'Active' : 'Inactive'}
      </span>
    </Card>
  )
}

interface AppCardProps extends Pick<CardProps, 'isRaised' | 'isLeaving' | 'onHoverChange' | 'onFocusChange'> {
  consent: UserConsent
  isRevokeDisabled: boolean
  onRevoke: (button: HTMLButtonElement) => void
}

const AppCard = ({ consent, isRevokeDisabled, onRevoke, onFocusChange, ...cardProps }: AppCardProps) => {
  const nameId = useId()

  const handleRevoke = (event: MouseEvent<HTMLButtonElement>) => {
    // Disabling the pressed button drops its focus without a blur event.
    onFocusChange(false)
    onRevoke(event.currentTarget)
  }

  return (
    <Card labelledBy={nameId} onFocusChange={onFocusChange} {...cardProps}>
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
    </Card>
  )
}

// Growing from the centre never moves the circle's edge off a still pointer. z-1 keeps the lines on both
// sides under the grown circle.
const CIRCLE_CLASS = 'relative z-1 mx-auto flex size-62.5 animate-ring-late flex-col items-center justify-center '
  + 'rounded-full bg-primary p-8 text-center text-on-primary transition-[scale] duration-200 '
  + 'motion-safe:hover:scale-104 motion-safe:has-focus-visible:scale-104 '
  + 'wide:col-start-3 wide:row-start-2 wide:self-center'

// The link's ::after makes the whole circle pressable, and only the circle. It also casts the shadow,
// because the circle's own box-shadow belongs to its ring animation.
const CIRCLE_LINK_CLASS = 'mt-3 inline-flex min-h-11 items-center px-3 font-semibold underline '
  + 'focus-visible:ring-8 focus-visible:ring-on-primary '
  + 'after:absolute after:inset-0 after:rounded-full after:transition-shadow after:duration-200 '
  + 'hover:after:shadow-xl/60 focus-visible:after:shadow-xl/60'

const UserCircle = ({ displayName, username }: { displayName?: string; username?: string }) => (
  <div className={CIRCLE_CLASS}>
    <p className="heading line-clamp-3 max-w-full wrap-anywhere">{displayName}</p>
    <p className="line-clamp-2 max-w-full wrap-anywhere">{username}</p>
    <Link to="/profile" className={CIRCLE_LINK_CLASS}>Edit profile</Link>
  </div>
)

export interface ConnectionBoardProps {
  displayName?: string
  username?: string
  /** In the order to draw them; undefined until they have loaded. */
  clients?: OAuthClient[]
  /** The last load failed. A list from an earlier one may still be there. */
  hasClientsFailed: boolean
  /** In the order to draw them; undefined until they have loaded. */
  consents?: UserConsent[]
  /** The last load failed. A list from an earlier one may still be there. */
  hasConsentsFailed: boolean
  appsHeadingRef: Ref<HTMLHeadingElement>
  /** The app whose card and line are on their way out. */
  leavingConsentId: string | null
  isRevokeDisabled: boolean
  revokeError: string | null
  onRevoke: (consentId: string, button: HTMLButtonElement) => void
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
  // A client id or a consent id: one card at a time is hovered, and one has focus.
  const [hoveredId, setHoveredId] = useState<string | null>(null)
  const [focusedId, setFocusedId] = useState<string | null>(null)

  const isRaised = (id: string) => id === hoveredId || id === focusedId
  const raisedProps = (id: string) => ({
    isRaised: isRaised(id),
    onHoverChange: (isHovered: boolean) => setHoveredId(isHovered ? id : null),
    onFocusChange: (isFocused: boolean) => setFocusedId(isFocused ? id : null),
  })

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
        {drawnClients.length > 0 ? (
          <ul className={CARD_LIST_CLASS}>
            {drawnClients.map(client => (
              <li key={client.clientId} className={CARD_ROW_CLASS}>
                <ClientCard client={client} {...raisedProps(client.clientId)} />
              </li>
            ))}
          </ul>
        ) : hasClientsFailed ? (
          <LoadError>Could not load your clients.</LoadError>
        ) : clients === undefined ? (
          <LoadingCards label="Loading clients" />
        ) : (
          <EmptySide>
            <p>No clients yet.</p>
            <Link to="/clients/new" className="link inline-flex min-h-11 items-center">Register your first client</Link>
          </EmptySide>
        )}
      </BoardSide>

      <div className={`${LINES_CLASS} wide:col-start-2`}>
        {drawnClients.map((client, index) => (
          <ConnectionLine
            key={client.clientId}
            path={cardToCirclePath(index, drawnClients.length)}
            tone={client.isActive ? 'client' : 'inactive'}
            isThick={isRaised(client.clientId)}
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
            isThick={isRaised(consentId)}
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
        {drawnConsents.length > 0 ? (
          <ul className={CARD_LIST_CLASS}>
            {drawnConsents.map(consent => (
              <li key={consent.consentId} className={CARD_ROW_CLASS}>
                <AppCard
                  consent={consent}
                  isLeaving={consent.consentId === leavingConsentId}
                  isRevokeDisabled={isRevokeDisabled}
                  onRevoke={button => onRevoke(consent.consentId, button)}
                  {...raisedProps(consent.consentId)}
                />
              </li>
            ))}
          </ul>
        ) : hasConsentsFailed ? (
          <LoadError>Could not load your connected apps.</LoadError>
        ) : consents === undefined ? (
          <LoadingCards label="Loading connected apps" />
        ) : (
          <EmptySide><p>You have not connected any apps.</p></EmptySide>
        )}
      </BoardSide>
    </div>
  )
}
