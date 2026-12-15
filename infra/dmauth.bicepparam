// Parameters for dmauth.bicep. Holds no secret: every value is a literal or is omitted to take the
// template default. The two host names are the production ones and are committed here; the Deploy
// SPA workflow checks its API origin against the apiHostName line, so keep it on one line in the
// form param apiHostName = '<host>'.
using 'dmauth.bicep'

param spaHostName = 'auth.dmauth.dev'
param apiHostName = 'api.auth.dmauth.dev'
