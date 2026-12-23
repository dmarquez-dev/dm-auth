export type ConnectionLineTone = 'client' | 'inactive' | 'app' | 'request' | 'grant'

export interface ConnectionLineProps {
  path: string
  tone: ConnectionLineTone
  isThick?: boolean
  /** Only animate-* and line-delay-* classes. */
  className?: string
}

const DOTTED = '3 7'

const TONES: Record<ConnectionLineTone, { stroke: string; dashArray?: string }> = {
  client: { stroke: 'stroke-primary' },
  inactive: { stroke: 'stroke-control', dashArray: DOTTED },
  app: { stroke: 'stroke-accent' },
  request: { stroke: 'stroke-request', dashArray: DOTTED },
  grant: { stroke: 'stroke-accent' },
}

export function ConnectionLine({ path, tone, isThick = false, className = '' }: ConnectionLineProps) {
  const { stroke, dashArray } = TONES[tone]

  return (
    <div aria-hidden="true" data-testid={`line-${tone}`} className={`absolute inset-0 ${className}`}>
      <svg viewBox="0 0 100 100" preserveAspectRatio="none" className="block size-full">
        <path
          d={path}
          vectorEffect="non-scaling-stroke"
          strokeDasharray={dashArray}
          className={`fill-none transition-[stroke-width] duration-250 ${stroke} ${isThick ? 'stroke-8' : 'stroke-3'}`}
        />
      </svg>
    </div>
  )
}
