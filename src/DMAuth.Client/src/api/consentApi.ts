import type { ConsentAntiforgeryToken } from '../types/oauth'
import { apiClient } from './client'

export const consentApi = {
  getAntiforgeryToken: () =>
    apiClient.get<ConsentAntiforgeryToken>('/connect/consent/antiforgery'),
}
