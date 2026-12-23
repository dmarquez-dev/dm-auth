import { describe, it, expect } from 'vitest'
import { screen } from '@testing-library/react'
import { Spinner } from './Spinner'
import { renderWithProviders } from '../test/renderWithProviders'

describe('Spinner', () => {
  it('announces that something is loading', () => {
    renderWithProviders(<Spinner />)
    expect(screen.getByRole('status')).toHaveTextContent(/^Loading…$/)
  })
})
