import '@testing-library/jest-dom/vitest'
import { afterEach } from 'vitest'
import { cleanup } from '@testing-library/react'
import { createMatchMedia } from './motion'

// jsdom has no matchMedia. Assigned rather than stubbed, so vi.unstubAllGlobals() restores this one.
window.matchMedia = createMatchMedia(false)

afterEach(() => {
  cleanup()
})
