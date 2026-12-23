import { useEffect, useRef } from 'react'
import { useLocation, useOutletContext } from 'react-router-dom'

import { prefersReducedMotion } from './prefersReducedMotion'

/** What PublicLayout shares with the pages in its outlet. */
export interface PublicLayoutContext {
  /** True while the art's lines are filled. */
  isConnected: boolean
  setIsConnected: (isConnected: boolean) => void
}

const HOLD_MS = 1000

const wait = (milliseconds: number) =>
  new Promise<void>(resolve => { window.setTimeout(resolve, milliseconds) })

/**
 * Fills the lines of the PublicLayout around the sign-in page, and says when the page may leave.
 *
 * The lines stay filled until the router shows another location or the browser restores the page
 * from its back/forward cache. Either one also drops a leave that is still pending.
 */
export function useSignInConnection() {
  const { isConnected, setIsConnected } = useOutletContext<PublicLayoutContext>()
  const { key: locationKey } = useLocation()
  const isOnPage = useRef(false)
  const dropLeave = useRef<(() => void) | undefined>(undefined)

  // The layout outlives this page, so the lines are put back to rest here. locationKey covers a
  // sign-in whose returnUrl is the login page: the router navigates and this page stays mounted.
  useEffect(() => {
    const reset = () => {
      dropLeave.current?.()
      setIsConnected(false)
    }
    const handlePageShow = (event: PageTransitionEvent) => {
      if (event.persisted) reset()
    }

    isOnPage.current = true
    window.addEventListener('pageshow', handlePageShow)
    return () => {
      isOnPage.current = false
      window.removeEventListener('pageshow', handlePageShow)
      reset()
    }
  }, [locationKey, setIsConnected])

  /**
   * Fills the lines. Resolves to true once `ready` has settled and the lines have had time to
   * fill, or to false as soon as the leave is dropped. `ready` must not reject.
   */
  const connect = async (ready: Promise<unknown>): Promise<boolean> => {
    if (!isOnPage.current) return false

    setIsConnected(true)
    const dropped = new Promise<false>(resolve => {
      dropLeave.current = () => resolve(false)
    })
    const hold = prefersReducedMotion() ? undefined : wait(HOLD_MS)
    return Promise.race([dropped, Promise.all([ready, hold]).then(() => true)])
  }

  return { isConnected, connect }
}
