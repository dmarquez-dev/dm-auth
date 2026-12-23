// Curves in a 0 0 100 100 box, where `count` lines share the height in equal rows and the
// line at `index` (0-based) meets the middle of its row.
const rowCentre = (index: number, count: number): number => ((index + 0.5) * 100) / count

/** From the middle of a card's row on the left to the circle on the right. */
export function cardToCirclePath(index: number, count: number): string {
  const y = rowCentre(index, count)
  return `M 0 ${y} C 50 ${y}, 50 50, 100 50`
}

/** From the circle on the left to the middle of a card's row on the right. */
export function circleToCardPath(index: number, count: number): string {
  const y = rowCentre(index, count)
  return `M 0 50 C 50 50, 50 ${y}, 100 ${y}`
}

/** From one circle to another, fanning out in between. */
export function permissionPath(index: number, count: number): string {
  const y = rowCentre(index, count)
  return `M 0 50 C 30 ${y}, 70 ${y}, 100 50`
}
