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
})
