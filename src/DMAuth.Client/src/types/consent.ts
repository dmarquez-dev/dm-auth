/** One element of the 200 body of GET /api/consents (contract: UserConsent). */
export interface UserConsent {
  consentId: string
  clientName: string
  grantedScopes: string[]
  grantedAt: string
}
