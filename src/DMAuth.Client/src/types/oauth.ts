export interface AuthorizationRequest {
  clientId: string
  redirectUri: string
  scope: string
  state: string
  codeChallenge: string
  codeChallengeMethod: string
  responseType: string
}

export interface ConsentRequest {
  clientId: string
  redirectUri: string
  scope: string
  state: string
  codeChallenge: string
  codeChallengeMethod: string
}

/** The 200 body of GET /connect/consent/antiforgery (contract: ConsentAntiforgeryToken). */
export interface ConsentAntiforgeryToken {
  fieldName: string
  token: string
}

/** The 200 body of GET /connect/consent/client (contract: ConsentClient). */
export interface ConsentClient {
  clientName: string
}
