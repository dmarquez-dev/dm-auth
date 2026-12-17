// frozen: 20261216-1651-user-self-service, Gate 2
//
// SPA module boundary between T6 (defines) and T9 (imports).
// Source home: src/DMAuth.Client/src/pages/ConnectedAppsPage.tsx, owned by T6.
// T9 imports it lazily in src/DMAuth.Client/src/App.tsx exactly as the other pages are
// (App.tsx:7-14 at 4902a3a: lazy(() => import('./pages/X').then(m => ({ default: m.X })))),
// and routes it at path '/connected-apps' inside the ProtectedRoute + AppLayout block
// (App.tsx:34-47). T9 owns that path and every link to it; T6's page never navigates to it.
//
// Declarations only.

import type { JSX } from 'react'

/**
 * The Connected apps page: a named export (typescript-style, Exports), a function declaration,
 * taking no props. It reads and revokes consents only through consentApi (self-service.openapi.yaml
 * operations listConsents and revokeConsent), assumes it renders inside AppLayout's <main>, and
 * renders its own <h1> whose text is exactly "Connected apps".
 */
export declare function ConnectedAppsPage(): JSX.Element
