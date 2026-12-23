import { useState } from 'react'
import { Outlet } from 'react-router-dom'

import { AppVersion } from './AppVersion'
import { ConnectionLine } from './ConnectionLine'
import { permissionPath } from './connectionPaths'
import { SplitScreen } from './SplitScreen'
import type { PublicLayoutContext } from './useSignInConnection'

const LINES = [
  { path: permissionPath(0, 3), grantDelay: 'line-delay-grant-1' },
  { path: permissionPath(1, 3), grantDelay: 'line-delay-grant-2' },
  { path: permissionPath(2, 3), grantDelay: 'line-delay-grant-3' },
]

const CIRCLE = 'name flex size-16 shrink-0 items-center justify-center rounded-full wide:title wide:size-28'

interface ConnectionArtProps {
  isConnected: boolean
}

// One image, so that assistive technology reads the name once and not as two words.
const ConnectionArt = ({ isConnected }: ConnectionArtProps) => (
  <div role="img" aria-label="DM Auth" className="mx-auto flex w-full max-w-md items-center select-none">
    <div className={`${CIRCLE} bg-accent text-on-accent`}>DM</div>
    <div className="relative h-20 flex-1 wide:h-40">
      {LINES.map(({ path }) => <ConnectionLine key={path} path={path} tone="request" />)}
      {isConnected
        ? LINES.map(({ path, grantDelay }) => (
          <ConnectionLine key={path} path={path} tone="grant" className={`animate-line-connect ${grantDelay}`} />
        ))
        : null}
    </div>
    <div className={`${CIRCLE} bg-primary text-on-primary`}>Auth</div>
  </div>
)

export function PublicLayout() {
  const [isConnected, setIsConnected] = useState(false)

  return (
    <SplitScreen art={<ConnectionArt isConnected={isConnected} />} hasWordmark={false}>
      <Outlet context={{ isConnected, setIsConnected } satisfies PublicLayoutContext} />
      <div className="mt-8">
        <AppVersion />
      </div>
    </SplitScreen>
  )
}
