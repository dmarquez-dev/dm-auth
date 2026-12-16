import { describe, it, expect, vi, afterEach } from 'vitest'
import { screen } from '@testing-library/react'
import { AppVersion } from './AppVersion'
import { renderWithProviders } from '../test/renderWithProviders'

describe('AppVersion', () => {
  afterEach(() => { vi.unstubAllEnvs() })

  it.each([
    { label: 'the empty string', value: '', expected: 'Version 1.0.0-dev' },
    { label: 'undefined', value: undefined, expected: 'Version 1.0.0-dev' },
    { label: '1.0.57+4902a3a', value: '1.0.57+4902a3a', expected: 'Version 1.0.57+4902a3a' },
  ])('shows $expected when VITE_APP_VERSION is $label', ({ value, expected }) => {
    vi.stubEnv('VITE_APP_VERSION', value)
    renderWithProviders(<AppVersion />)
    expect(screen.getByText(expected)).toBeInTheDocument()
  })
})
