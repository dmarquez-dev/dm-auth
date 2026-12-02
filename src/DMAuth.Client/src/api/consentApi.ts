import type { ConsentAntiforgeryToken, ConsentClient } from '../types/oauth'
import { apiClient } from './client'

export const consentApi = {
  getAntiforgeryToken: () =>
    apiClient.get<ConsentAntiforgeryToken>('/connect/consent/antiforgery'),

  getConsentClient: (clientId: string) =>
    apiClient.get<ConsentClient>('/connect/consent/client', { params: { client_id: clientId } }),
}
