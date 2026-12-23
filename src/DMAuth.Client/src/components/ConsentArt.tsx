import { ConnectionLine } from './ConnectionLine'
import { permissionPath } from './connectionPaths'
import type { ConsentDecision } from './useConsentDecision'

interface ConsentArtProps {
  /** The app's name as it reads alone or at the start of a sentence. */
  appName: string
  /** The app's name as it reads inside a sentence. */
  appNameInSentence: string
  userName: string
  permissionCount: number
  decision: ConsentDecision
}

// Every line after the fourth starts with the fourth.
const GRANT_DELAYS = ['line-delay-grant-1', 'line-delay-grant-2', 'line-delay-grant-3', 'line-delay-grant-4']

const CIRCLE =
  'flex size-32 shrink-0 items-center justify-center rounded-full px-2 text-center wide:size-40 wide:px-3'

const APP_CIRCLE: Record<ConsentDecision, string> = {
  waiting: 'bg-panel text-ink',
  connecting: 'bg-panel text-ink',
  returning: 'bg-accent text-on-accent',
  denied: 'bg-panel text-ink opacity-60',
}

export function ConsentArt({ appName, appNameInSentence, userName, permissionCount, decision }: ConsentArtProps) {
  const statusText: Record<ConsentDecision, string> = {
    waiting: `${appName} is waiting for your decision`,
    connecting: `Connecting ${appNameInSentence}`,
    returning: `Returning to ${appNameInSentence}`,
    denied: `Returning to ${appNameInSentence} without access`,
  }
  const paths = Array.from({ length: permissionCount }, (_, index) => permissionPath(index, permissionCount))
  const isGranted = decision === 'connecting' || decision === 'returning'

  return (
    <>
      <div className="mx-auto flex w-full max-w-xl items-center">
        <div className={`${CIRCLE} transition-[background-color,color,opacity] duration-400 ${APP_CIRCLE[decision]}`}>
          <span className="name line-clamp-3 w-full wrap-break-word">{appName}</span>
        </div>
        <div className="relative h-32 flex-1 wide:h-56">
          {paths.map(path => (
            <ConnectionLine
              key={path}
              path={path}
              tone="request"
              className={decision === 'denied' ? 'animate-line-recede' : ''}
            />
          ))}
          {isGranted
            ? paths.map((path, index) => (
              <ConnectionLine
                key={path}
                path={path}
                tone="grant"
                className={`animate-line-connect ${GRANT_DELAYS[Math.min(index, GRANT_DELAYS.length - 1)]}`}
              />
            ))
            : null}
        </div>
        <div className={`${CIRCLE} bg-primary text-on-primary ${decision === 'returning' ? 'animate-ring' : ''}`}>
          <span className="name line-clamp-3 w-full wrap-break-word">{userName}</span>
        </div>
      </div>
      <p role="status" className="mt-8 text-center text-base wrap-break-word">{statusText[decision]}</p>
    </>
  )
}
