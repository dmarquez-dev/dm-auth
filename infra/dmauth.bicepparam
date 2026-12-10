// Parameters for dmauth.bicep (contract C2.2). Holds no secret: every value is a literal or is
// omitted to take the template default. The host names are RFC 2606 placeholders that the
// runbook (docs/deployment.md) replaces with the real ones before the first deployment.
using 'dmauth.bicep'

param spaHostName = 'auth.example.com'
param apiHostName = 'api.auth.example.com'
