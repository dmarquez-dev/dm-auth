import { describe, it, expect, vi, beforeEach } from 'vitest'

import { consentApi } from './consentApi'
import { apiClient } from './client'

vi.mock('./client', () => ({
  apiClient: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn(),
  },
}))

describe('consentApi', () => {
  beforeEach(() => { vi.clearAllMocks() })

  it('getAntiforgeryToken() GETs /connect/consent/antiforgery', async () => {
    vi.mocked(apiClient.get).mockResolvedValueOnce({ data: {} })
    await consentApi.getAntiforgeryToken()
    expect(apiClient.get).toHaveBeenCalledWith('/connect/consent/antiforgery')
  })

  it('getConsentClient() GETs /connect/consent/client with the client_id query parameter', async () => {
    vi.mocked(apiClient.get).mockResolvedValueOnce({ data: { clientName: 'Acme Portal' } })
    await consentApi.getConsentClient('my-app')
    expect(apiClient.get).toHaveBeenCalledWith('/connect/consent/client', { params: { client_id: 'my-app' } })
  })

  it('listConsents() GETs /api/consents', async () => {
    vi.mocked(apiClient.get).mockResolvedValueOnce({ data: [] })
    await consentApi.listConsents()
    expect(apiClient.get).toHaveBeenCalledWith('/api/consents')
  })

  it('revokeConsent() DELETEs /api/consents/{consentId}', async () => {
    vi.mocked(apiClient.delete).mockResolvedValueOnce({ data: undefined })
    await consentApi.revokeConsent('consent-1')
    expect(apiClient.delete).toHaveBeenCalledWith('/api/consents/consent-1')
  })
})
