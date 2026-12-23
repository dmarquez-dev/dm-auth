import { isAxiosError } from 'axios'

/** The message the API sent with a failed request, or `fallback` when the error carries none. */
export function apiErrorMessage(error: Error, fallback: string): string {
  if (!isAxiosError<{ message?: unknown } | null>(error)) return fallback
  const message = error.response?.data?.message
  return typeof message === 'string' && message !== '' ? message : fallback
}
