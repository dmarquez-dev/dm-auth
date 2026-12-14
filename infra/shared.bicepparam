// Parameters for infra/shared.bicep (contract C1.2). The VM administrator's password and the
// administrator's RDP source prefix are read from the environment variables
// SHARED_VM_ADMIN_PASSWORD and SHARED_ADMIN_SOURCE_PREFIX at compile time, so neither value is ever
// in the repository; compiling this file without them set fails.
using 'shared.bicep'

param adminUsername = 'dmhostadmin'
param publicIpDnsLabel = 'dm-shared'
param adminPassword = readEnvironmentVariable('SHARED_VM_ADMIN_PASSWORD')
param adminSourceAddressPrefix = readEnvironmentVariable('SHARED_ADMIN_SOURCE_PREFIX')
