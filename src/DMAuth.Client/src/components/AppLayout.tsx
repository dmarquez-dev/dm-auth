import { Suspense, useState } from 'react'
import { NavLink, Outlet } from 'react-router-dom'

import { useAuth } from '../auth/useAuth'
import { AppVersion } from './AppVersion'
import { Spinner } from './Spinner'

const NAV_LINKS = [
  { to: '/dashboard', label: 'Dashboard' },
  { to: '/clients', label: 'Clients' },
  { to: '/connected-apps', label: 'Connected apps' },
  { to: '/profile', label: 'Profile' },
]

const navLinkClassName = ({ isActive }: { isActive: boolean }) =>
  `inline-flex min-h-11 items-center rounded-full px-4 font-semibold transition-colors ${
    isActive ? 'bg-art text-ink' : 'text-muted hover:bg-art hover:text-ink'
  }`

const ContentFallback = (
  <div className="flex justify-center py-16">
    <Spinner />
  </div>
)

export function AppLayout() {
  const { user, logout } = useAuth()
  const [signOutFailed, setSignOutFailed] = useState(false)

  const handleSignOut = async () => {
    setSignOutFailed(false)
    try {
      await logout()
    } catch {
      setSignOutFailed(true)
    }
  }

  return (
    <div className="flex min-h-screen flex-col">
      <header className="border-b border-line px-4 py-3 wide:px-10">
        <nav aria-label="Main" className="flex flex-wrap items-center gap-x-6 gap-y-2">
          <span className="font-display text-heading font-extrabold">DM Auth</span>
          <ul className="flex flex-wrap gap-1">
            {NAV_LINKS.map(({ to, label }) => (
              <li key={to}>
                <NavLink to={to} className={navLinkClassName}>{label}</NavLink>
              </li>
            ))}
          </ul>
          <div className="flex min-w-0 flex-wrap items-center gap-x-4 gap-y-2 wide:ml-auto">
            <span className="min-w-0 wrap-anywhere text-muted">{user?.email}</span>
            <button type="button" onClick={handleSignOut} className="btn-quiet">Sign out</button>
          </div>
        </nav>
        {signOutFailed && (
          <p role="alert" className="banner-danger mt-3">Could not sign you out. Try again.</p>
        )}
      </header>
      <main className="flex-1 px-4 py-8 wide:px-10">
        <Suspense fallback={ContentFallback}>
          <Outlet />
        </Suspense>
      </main>
      <footer className="px-4 py-6 wide:px-10">
        <AppVersion />
      </footer>
    </div>
  )
}
