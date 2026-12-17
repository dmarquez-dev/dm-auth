import type { UserConsent } from '../types/consent'
import type { ConsentAntiforgeryToken, ConsentClient } from '../types/oauth'
import { apiClient } from './client'

export const consentApi = {
  getAntiforgeryToken: () =>
    apiClient.get<ConsentAntiforgeryToken>('/connect/consent/antiforgery'),

  getConsentClient: (clientId: string) =>
    apiClient.get<ConsentClient>('/connect/consent/client', { params: { client_id: clientId } }),

  listConsents: () =>
    apiClient.get<UserConsent[]>('/api/consents'),

  revokeConsent: (consentId: string) =>
    apiClient.delete<void>(`/api/consents/${consentId}`),
}
