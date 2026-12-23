import { vi } from 'vitest'
import { userEvent } from '@testing-library/user-event'
import type { UserEvent } from '@testing-library/user-event'

const REDUCED_MOTION_QUERY = '(prefers-reduced-motion: reduce)'

/** A `window.matchMedia` that answers the reduced-motion query with `isReduced` and any other with false. */
export function createMatchMedia(isReduced: boolean): typeof window.matchMedia {
  return query => ({
    matches: isReduced && query === REDUCED_MOTION_QUERY,
    media: query,
    onchange: null,
    addEventListener: () => {},
    removeEventListener: () => {},
    addListener: () => {},
    removeListener: () => {},
    dispatchEvent: () => false,
  })
}

/** Sets the reduced-motion preference for one test. End it with `vi.unstubAllGlobals()` in `afterEach`. */
export function stubReducedMotion(isReduced: boolean): void {
  vi.stubGlobal('matchMedia', createMatchMedia(isReduced))
}

/**
 * Turns on fake timers and returns a user-event session driven by them. End the test with
 * `vi.useRealTimers()` and `vi.unstubAllGlobals()` in `afterEach`.
 *
 * Testing Library advances fake timers itself only through a global named `jest`. Without one,
 * every awaited click hangs until the test times out.
 */
export function setupFakeTimerUser(): UserEvent {
  vi.useFakeTimers()
  const advanceTimersByTime = (milliseconds: number) => { vi.advanceTimersByTime(milliseconds) }
  vi.stubGlobal('jest', { advanceTimersByTime })
  return userEvent.setup({ advanceTimers: advanceTimersByTime })
}
