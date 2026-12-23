// frozen: 20261222-2321-client-theme-layout, Gate 2
//
// The shared pieces of src/DMAuth.Client/src. T2 owns every file named here; consumers import
// from that file and never declare the shape again. A path below is relative to src/, and an
// import below is written as it reads from src/components/. Exports are named, never default.
// Product files carry neither this header nor the task ids.

import type { ReactElement, ReactNode } from 'react'
import type { UserEvent } from '@testing-library/user-event'
import type { OAuthClient } from '../types/client'

// components/Spinner.tsx. Consumers: App, ProtectedRoute, AppLayout (T2), ConsentPage (T6).
// One element with role="status" holding the visually hidden text "Loading…". It does not centre
// itself; the caller does. The only file under src/ that names animate-spin.
export declare function Spinner(): ReactElement

// components/SplitScreen.tsx. Consumers: PublicLayout (T2), ConsentPage (T6).
// Two halves of equal width that fill the window's height, side by side from the wide breakpoint
// up and stacked, art first, below it. The art half is a div on bg-art that starts with the
// "DM Auth" wordmark, then `art`. With hasWordmark false there is no wordmark, for art that shows
// the name itself; it defaults to true. The other half is the page's <main>, with children in a
// centred column of at most max-w-md.
export interface SplitScreenProps {
  art: ReactNode
  hasWordmark?: boolean
  children: ReactNode
}
export declare function SplitScreen(props: SplitScreenProps): ReactElement

// components/ConnectionLine.tsx. Consumers: PublicLayout (T2), ConnectionBoard (T5), ConsentArt (T6).
// A wrapper div, absolutely filling its positioned parent, around one svg with one path:
// viewBox 0 0 100 100, preserveAspectRatio none, non-scaling stroke, no fill. The wrapper has
// aria-hidden="true", data-testid `line-${tone}` and `className`, which carries only animate-*
// and line-delay-* classes.
//
//   tone       stroke class     pattern
//   client     stroke-primary   solid
//   inactive   stroke-control   dotted, dash array 3 7
//   app        stroke-accent    solid
//   request    stroke-request   dotted, dash array 3 7
//   grant      stroke-accent    solid
//
// The stroke is 3px wide, or 8px while isThick is true, and changes width over .25s.
export type ConnectionLineTone = 'client' | 'inactive' | 'app' | 'request' | 'grant'
export interface ConnectionLineProps {
  path: string
  tone: ConnectionLineTone
  isThick?: boolean
  className?: string
}
export declare function ConnectionLine(props: ConnectionLineProps): ReactElement

// components/connectionPaths.ts. Pure. index is 0-based and below count; count is at least 1.
// With y = (index + 0.5) * 100 / count, the numbers of each path in order:
//   cardToCirclePath    M 0 y    C 50 y, 50 50, 100 50    consumer: ConnectionBoard (T5)
//   circleToCardPath    M 0 50   C 50 50, 50 y, 100 y     consumer: ConnectionBoard (T5)
//   permissionPath      M 0 50   C 30 y, 70 y, 100 50     consumers: ConsentArt (T6), PublicLayout (T2)
export declare function cardToCirclePath(index: number, count: number): string
export declare function circleToCardPath(index: number, count: number): string
export declare function permissionPath(index: number, count: number): string

// components/ClientTable.tsx. Consumers: DashboardPage (T5), ClientsPage (T3).
// A panel holding a table that scrolls sideways inside itself. One row per client, in the order
// given. Columns: Name, Client ID (font-mono), Type, Status (only with showStatus), Created
// (toLocaleDateString). Status is "Active" on badge-active or "Inactive" on badge-inactive. The
// caller passes at least one client.
// The client's name is a link to /clients/{clientId}, and it is the row's only tab stop. A plain
// press anywhere else on the row opens the same address in the app. A press with a modifier key
// or another mouse button, and one that ends a text selection, does not.
// While a row is hovered, or its link has keyboard focus, the row takes the art background and a
// shadow and grows slightly, over about .2s. Growing never makes the table's box scroll and never
// cuts the row off. With reduced motion the row takes the background and does not grow.
export interface ClientTableProps {
  clients: OAuthClient[]
  showStatus?: boolean
}
export declare function ClientTable(props: ClientTableProps): ReactElement

// components/prefersReducedMotion.ts. Consumers: DashboardPage (T5), useConsentDecision (T6).
// Reads window.matchMedia('(prefers-reduced-motion: reduce)') at each call; nothing is cached.
export declare function prefersReducedMotion(): boolean

// api/errorMessage.ts. Consumers: ConnectedAppsPage (T3), ClientDetailPage (T4), DashboardPage (T5).
// The API's response.data.message for an Axios error that carries one, otherwise the fallback.
// Never throws.
export declare function apiErrorMessage(error: Error, fallback: string): string

// test/motion.ts. Consumers: the tests of T2, T5 and T6. Test code only.
// jsdom has no matchMedia, so test/setup.ts defines window.matchMedia with matches false.
//
// stubReducedMotion replaces it for one test through vi.stubGlobal.
//
// setupFakeTimerUser turns on vi fake timers and returns a user-event session driven by them. It
// also stubs a global `jest` object with advanceTimersByTime, because Testing Library looks for
// that name and, without it, every awaited click hangs until the test times out.
//
// A test that calls either ends with vi.useRealTimers() and vi.unstubAllGlobals() in afterEach.
export declare function stubReducedMotion(isReduced: boolean): void
export declare function setupFakeTimerUser(): UserEvent
