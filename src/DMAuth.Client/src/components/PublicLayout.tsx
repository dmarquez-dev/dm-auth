import { Outlet } from 'react-router-dom'

import { AppVersion } from './AppVersion'
import { ConnectionLine } from './ConnectionLine'
import { permissionPath } from './connectionPaths'
import { SplitScreen } from './SplitScreen'

const LINE_PATHS = [permissionPath(0, 3), permissionPath(1, 3), permissionPath(2, 3)]

const ConnectionArt = (
  <div aria-hidden="true" className="mx-auto flex w-full max-w-md items-center">
    <div className="size-16 shrink-0 rounded-full bg-accent wide:size-28" />
    <div className="relative h-20 flex-1 wide:h-40">
      {LINE_PATHS.map(path => <ConnectionLine key={path} path={path} tone="app" />)}
    </div>
    <div className="size-16 shrink-0 rounded-full bg-primary wide:size-28" />
  </div>
)

export function PublicLayout() {
  return (
    <SplitScreen art={ConnectionArt}>
      <Outlet />
      <div className="mt-8">
        <AppVersion />
      </div>
    </SplitScreen>
  )
}
