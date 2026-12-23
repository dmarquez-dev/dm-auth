import { describe, it, expect } from 'vitest'
import { cardToCirclePath, circleToCardPath, permissionPath } from './connectionPaths'

describe('connectionPaths', () => {
  it.each([
    {
      index: 0, count: 1,
      cardToCircle: 'M 0 50 C 50 50, 50 50, 100 50',
      circleToCard: 'M 0 50 C 50 50, 50 50, 100 50',
      permission: 'M 0 50 C 30 50, 70 50, 100 50',
    },
    {
      index: 0, count: 3,
      cardToCircle: 'M 0 16.666666666666668 C 50 16.666666666666668, 50 50, 100 50',
      circleToCard: 'M 0 50 C 50 50, 50 16.666666666666668, 100 16.666666666666668',
      permission: 'M 0 50 C 30 16.666666666666668, 70 16.666666666666668, 100 50',
    },
    {
      index: 2, count: 3,
      cardToCircle: 'M 0 83.33333333333333 C 50 83.33333333333333, 50 50, 100 50',
      circleToCard: 'M 0 50 C 50 50, 50 83.33333333333333, 100 83.33333333333333',
      permission: 'M 0 50 C 30 83.33333333333333, 70 83.33333333333333, 100 50',
    },
    {
      index: 0, count: 4,
      cardToCircle: 'M 0 12.5 C 50 12.5, 50 50, 100 50',
      circleToCard: 'M 0 50 C 50 50, 50 12.5, 100 12.5',
      permission: 'M 0 50 C 30 12.5, 70 12.5, 100 50',
    },
    {
      index: 3, count: 4,
      cardToCircle: 'M 0 87.5 C 50 87.5, 50 50, 100 50',
      circleToCard: 'M 0 50 C 50 50, 50 87.5, 100 87.5',
      permission: 'M 0 50 C 30 87.5, 70 87.5, 100 50',
    },
  ])('gives the three paths for index $index of $count', ({ index, count, cardToCircle, circleToCard, permission }) => {
    expect.soft(cardToCirclePath(index, count)).toBe(cardToCircle)
    expect.soft(circleToCardPath(index, count)).toBe(circleToCard)
    expect.soft(permissionPath(index, count)).toBe(permission)
  })
})
