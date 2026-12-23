import { useEffect, useRef, useState } from 'react'
import type { SubmitEvent } from 'react'

import { prefersReducedMotion } from './prefersReducedMotion'

export type ConsentDecision = 'waiting' | 'connecting' | 'returning' | 'denied'

const HOLD_MS = 1000

/**
 * What the user decided on the consent page, and when the form they chose leaves.
 *
 * Allow is held while the connection is drawn and then sent with the form's own submit(). Deny,
 * and Allow with reduced motion, are left to the browser. After a decision, any further submit
 * is cancelled.
 */
export function useConsentDecision() {
  const [decision, setDecision] = useState<ConsentDecision>('waiting')
  const holdTimer = useRef<number | undefined>(undefined)

  // The browser can restore this page from its back/forward cache as it was left: buttons
  // disabled and, during the hold, the timer still pending.
  useEffect(() => {
    const handlePageShow = (event: PageTransitionEvent) => {
      if (!event.persisted) return
      window.clearTimeout(holdTimer.current)
      setDecision('waiting')
    }

    window.addEventListener('pageshow', handlePageShow)
    return () => {
      window.removeEventListener('pageshow', handlePageShow)
      window.clearTimeout(holdTimer.current)
    }
  }, [])

  const handleApprove = (event: SubmitEvent<HTMLFormElement>) => {
    if (decision !== 'waiting') {
      event.preventDefault()
      return
    }
    if (prefersReducedMotion()) {
      setDecision('returning')
      return
    }

    event.preventDefault()
    const form = event.currentTarget
    setDecision('connecting')
    window.clearTimeout(holdTimer.current)
    holdTimer.current = window.setTimeout(() => {
      setDecision('returning')
      // submit() fires no submit event, so this does not come back through handleApprove.
      form.submit()
    }, HOLD_MS)
  }

  const handleDeny = (event: SubmitEvent<HTMLFormElement>) => {
    if (decision !== 'waiting') {
      event.preventDefault()
      return
    }
    setDecision('denied')
  }

  return { decision, handleApprove, handleDeny }
}
