// Shown when the build is given no VITE_APP_VERSION, or an empty one.
const FALLBACK_VERSION = '1.0.0-dev'

export function AppVersion() {
  // Read at render time, not module load, so a test can stub it per case.
  const buildVersion: unknown = import.meta.env.VITE_APP_VERSION
  const version = typeof buildVersion === 'string' && buildVersion !== '' ? buildVersion : FALLBACK_VERSION

  return <p className="text-small text-muted">{`Version ${version}`}</p>
}
