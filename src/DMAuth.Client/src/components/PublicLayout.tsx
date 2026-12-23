import { Outlet } from 'react-router-dom'

import { AppVersion } from './AppVersion'
import { ConnectionLine } from './ConnectionLine'
import { permissionPath } from './connectionPaths'
import { SplitScreen } from './SplitScreen'

const LINE_PATHS = [permissionPath(0, 3), permissionPath(1, 3), permissionPath(2, 3)]

const CIRCLE = 'name flex size-16 shrink-0 items-center justify-center rounded-full wide:title wide:size-28'

// One image, so that assistive technology reads the name once and not as two words.
const ConnectionArt = (
  <div role="img" aria-label="DM Auth" className="mx-auto flex w-full max-w-md items-center select-none">
    <div className={`${CIRCLE} bg-accent text-on-accent`}>DM</div>
    <div className="relative h-20 flex-1 wide:h-40">
      {LINE_PATHS.map(path => <ConnectionLine key={path} path={path} tone="app" />)}
    </div>
    <div className={`${CIRCLE} bg-primary text-on-primary`}>Auth</div>
  </div>
)

export function PublicLayout() {
  return (
    <SplitScreen art={ConnectionArt} hasWordmark={false}>
      <Outlet />
      <div className="mt-8">
        <AppVersion />
      </div>
    </SplitScreen>
  )
}
