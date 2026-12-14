// DM Auth's own Azure resources (contract C2): the rg-dmauth resource group with its Key Vault,
// Data Protection key, connection-string secrets, Application Insights and GitHub OIDC identity,
// the shared VM identity's two Key Vault roles, and the bootstrap-dmauth Run Command that
// configures the DM Auth sites and database on the shared VM in rg-shared.
targetScope = 'subscription'

@description('Azure region for the resource group and every resource in it.')
param location string = 'westus2'

@description('Name of the DM Auth resource group.')
param resourceGroupName string = 'rg-dmauth'

@description('Name of the shared hosting resource group that holds the VM and the Log Analytics workspace.')
param sharedResourceGroupName string = 'rg-shared'

@description('Name of the shared Windows VM that hosts the DM Auth sites and SQL Server Express.')
param sharedVmName string = 'vm-shared'

@description('Name of the shared Log Analytics workspace that backs Application Insights.')
param sharedLogAnalyticsWorkspaceName string = 'log-shared'

@description('Name of the DM Auth Key Vault.')
param keyVaultName string = 'kv-dmauth'

@description('Name of the DM Auth Application Insights resource.')
param appInsightsName string = 'appi-dmauth'

@description('Name of the user-assigned identity GitHub Actions signs in with through OIDC.')
param githubIdentityName string = 'id-dmauth-api-github'

@description('Subject of the GitHub OIDC federated credential.')
param githubFederatedSubject string = 'repo:dmarquez-dev/dm-auth:ref:refs/heads/main'

@description('Host name of the SPA site, e.g. auth.example.com.')
param spaHostName string

@description('Host name of the API site, e.g. api.auth.example.com.')
param apiHostName string

@description('Audience the API issues and validates JWTs for.')
param jwtAudience string = 'https://${apiHostName}'

resource dmauthResourceGroup 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: resourceGroupName
  location: location
}

// The shared VM and workspace are deployed by shared.bicep and read here by name.
resource sharedVm 'Microsoft.Compute/virtualMachines@2024-07-01' existing = {
  name: sharedVmName
  scope: resourceGroup(sharedResourceGroupName)
}

resource sharedLogAnalyticsWorkspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' existing = {
  name: sharedLogAnalyticsWorkspaceName
  scope: resourceGroup(sharedResourceGroupName)
}

module monitoring 'modules/dmauth-monitoring.bicep' = {
  name: 'dmauth-monitoring'
  scope: dmauthResourceGroup
  params: {
    location: location
    appInsightsName: appInsightsName
    logAnalyticsWorkspaceId: sharedLogAnalyticsWorkspace.id
  }
}

module vault 'modules/dmauth-keyvault.bicep' = {
  name: 'dmauth-keyvault'
  scope: dmauthResourceGroup
  params: {
    location: location
    keyVaultName: keyVaultName
    appInsightsName: monitoring.outputs.appInsightsName
    vmPrincipalId: sharedVm.identity!.principalId!
  }
}

module githubIdentity 'modules/dmauth-github-identity.bicep' = {
  name: 'dmauth-github-identity'
  scope: dmauthResourceGroup
  params: {
    location: location
    githubIdentityName: githubIdentityName
    githubFederatedSubject: githubFederatedSubject
  }
}

// The Run Command is a child of the shared VM, so it lives in rg-shared and outlives rg-dmauth.
module bootstrap 'modules/dmauth-bootstrap.bicep' = {
  name: 'dmauth-bootstrap'
  scope: resourceGroup(sharedResourceGroupName)
  params: {
    location: location
    sharedVmName: sharedVmName
    spaHostName: spaHostName
    apiHostName: apiHostName
    jwtAudience: jwtAudience
    keyVaultUri: vault.outputs.keyVaultUri
    dataProtectionKeyId: vault.outputs.dataProtectionKeyId
  }
}

output resourceGroupName string = dmauthResourceGroup.name
output keyVaultName string = vault.outputs.keyVaultName
output keyVaultUri string = vault.outputs.keyVaultUri
output dataProtectionKeyId string = vault.outputs.dataProtectionKeyId
output githubIdentityClientId string = githubIdentity.outputs.githubIdentityClientId
