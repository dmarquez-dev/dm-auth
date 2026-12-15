// Parameters for infra/shared.bicep. The VM administrator's password is read from the secret
// vm-admin-password in the shared Key Vault kv-dm-shared (rg-shared, deployed by
// infra/shared-vault.bicep) when the deployment runs, so it is never in the repository, on a
// command line or in an environment variable. The vault's subscription id and the administrator's
// RDP source prefix are read from the environment variables SHARED_SUBSCRIPTION_ID and
// SHARED_ADMIN_SOURCE_PREFIX at compile time; compiling this file without them set fails.
using 'shared.bicep'

param adminUsername = 'dmhostadmin'
param publicIpDnsLabel = 'dm-shared'
param adminPassword = az.getSecret(readEnvironmentVariable('SHARED_SUBSCRIPTION_ID'), 'rg-shared', 'kv-dm-shared', 'vm-admin-password')
param adminSourceAddressPrefix = readEnvironmentVariable('SHARED_ADMIN_SOURCE_PREFIX')
