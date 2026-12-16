import { Outlet } from 'react-router-dom'

import { AppVersion } from './AppVersion'

export function PublicLayout() {
  return (
    <div className="flex min-h-screen items-center justify-center bg-gray-50 px-4">
      <div className="w-full max-w-sm">
        <div className="mb-8 text-center">
          <span className="text-2xl font-semibold tracking-tight text-indigo-600">DM Auth</span>
        </div>
        <div className="rounded-xl border border-gray-200 bg-white p-8 shadow-sm">
          <Outlet />
        </div>
        <div className="mt-6 text-center">
          <AppVersion />
        </div>
      </div>
    </div>
  )
}
