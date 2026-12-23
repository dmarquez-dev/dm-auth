import { describe, it, expect } from 'vitest'
import { AxiosError, AxiosHeaders } from 'axios'
import { apiErrorMessage } from './errorMessage'

const FALLBACK = 'Something failed.'

const axiosErrorWith = (data: unknown): AxiosError =>
  new AxiosError('Request failed', 'ERR_BAD_REQUEST', undefined, undefined, {
    data,
    status: 400,
    statusText: 'Bad Request',
    headers: {},
    config: { headers: new AxiosHeaders() },
  })

describe('apiErrorMessage', () => {
  it('returns the message the API sent with an Axios error', () => {
    expect(apiErrorMessage(axiosErrorWith({ message: 'Client not found.' }), FALLBACK)).toBe('Client not found.')
  })

  it.each([
    { label: 'has no response', error: new AxiosError('Network Error') },
    { label: 'has a null body', error: axiosErrorWith(null) },
    { label: 'has a body without a message', error: axiosErrorWith({ title: 'Bad Request' }) },
    { label: 'has an empty message', error: axiosErrorWith({ message: '' }) },
    { label: 'has a message that is not text', error: axiosErrorWith({ message: { code: 1 } }) },
    { label: 'has an HTML body', error: axiosErrorWith('<html></html>') },
  ])('returns the fallback for an Axios error that $label', ({ error }) => {
    expect(apiErrorMessage(error, FALLBACK)).toBe(FALLBACK)
  })

  it('returns the fallback for an error that is not from Axios', () => {
    expect(apiErrorMessage(new Error('Internal detail'), FALLBACK)).toBe(FALLBACK)
  })

  it('returns the fallback for a non-Axios error that carries a response message', () => {
    const error = Object.assign(new Error('Internal detail'), { response: { data: { message: 'Not from Axios' } } })
    expect(apiErrorMessage(error, FALLBACK)).toBe(FALLBACK)
  })
})
