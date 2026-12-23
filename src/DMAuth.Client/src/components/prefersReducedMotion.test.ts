import { createElement, useState } from 'react'
import { describe, it, expect, vi, afterEach } from 'vitest'
import { act, screen } from '@testing-library/react'
import { prefersReducedMotion } from './prefersReducedMotion'
import { setupFakeTimerUser, stubReducedMotion } from '../test/motion'
import { renderWithProviders } from '../test/renderWithProviders'

describe('prefersReducedMotion', () => {
  afterEach(() => { vi.unstubAllGlobals() })

  it('returns true when the reduced-motion query matches', () => {
    stubReducedMotion(true)
    expect(prefersReducedMotion()).toBe(true)
  })

  it('returns false when the reduced-motion query does not match', () => {
    stubReducedMotion(false)
    expect(prefersReducedMotion()).toBe(false)
  })

  it('returns false with the default matchMedia of the test setup', () => {
    expect(prefersReducedMotion()).toBe(false)
  })

  it('reads the preference again at each call', () => {
    stubReducedMotion(true)
    prefersReducedMotion()
    stubReducedMotion(false)
    expect(prefersReducedMotion()).toBe(false)
  })
})

const DelayedMessage = () => {
  const [isShown, setIsShown] = useState(false)
  const handlePress = () => { setTimeout(() => setIsShown(true), 1000) }
  return createElement('button', { onClick: handlePress }, isShown ? 'Done' : 'Start')
}

describe('setupFakeTimerUser', () => {
  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  it('drives a button press and the timer that follows it', async () => {
    const user = setupFakeTimerUser()
    renderWithProviders(createElement(DelayedMessage))

    await user.click(screen.getByRole('button', { name: 'Start' }))
    act(() => { vi.advanceTimersByTime(999) })
    expect(screen.getByRole('button', { name: 'Start' })).toBeInTheDocument()

    act(() => { vi.advanceTimersByTime(1) })
    expect(screen.getByRole('button', { name: 'Done' })).toBeInTheDocument()
  })
})
