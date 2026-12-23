/** Read at each call, so a preference changed while the page is open counts from then on. */
export function prefersReducedMotion(): boolean {
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches
}
