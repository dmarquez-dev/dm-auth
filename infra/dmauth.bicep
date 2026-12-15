// DM Auth's own Azure resources (contract C2): the rg-dmauth resource group with its Key Vault,
// Data Protection key, connection-string secrets, Application Insights and GitHub OIDC identity,
// the shared VM identity's two Key Vault roles, and the bootstrap-dmauth Run Command that
// configures the DM Auth sites and database on the shared VM in rg-shared. The deploy pipeline's
// resources live here too: the private staging storage account for deploy packages, the GitHub
// identity's write grant and the VM identity's read grant on its container, and the custom
// Run Command role the GitHub identity holds on the shared VM.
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

@description('Subject of the GitHub OIDC federated credential: only a job in the production environment can sign in.')
param githubFederatedSubject string = 'repo:dmarquez-dev/dm-auth:environment:production'

@description('Name of the private storage account the deploy workflows stage packages in.')
param deployStorageAccountName string = 'stdmauthdeploy'

@description('Name of the blob container that holds the deploy packages.')
param deployContainerName string = 'deploy-packages'

@description('Host name of the SPA site, e.g. auth.dmauth.dev.')
param spaHostName string

@description('Host name of the API site, e.g. api.auth.dmauth.dev.')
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

// Staging storage for deploy packages, with the GitHub identity's write grant (G1) and the shared
// VM identity's read grant (G2), both scoped to the container.
module deployStorage 'modules/dmauth-deploy-storage.bicep' = {
  name: 'dmauth-deploy-storage'
  scope: dmauthResourceGroup
  params: {
    location: location
    storageAccountName: deployStorageAccountName
    containerName: deployContainerName
    githubPrincipalId: githubIdentity.outputs.githubIdentityPrincipalId
    vmPrincipalId: sharedVm.identity!.principalId!
  }
}

// The custom Run Command role and the GitHub identity's grant of it on the shared VM (G3). Both
// live in rg-shared, the role's only assignable scope.
module runCommandRole 'modules/dmauth-runcommand-role.bicep' = {
  name: 'dmauth-runcommand-role'
  scope: resourceGroup(sharedResourceGroupName)
  params: {
    sharedVmName: sharedVmName
    githubPrincipalId: githubIdentity.outputs.githubIdentityPrincipalId
  }
}

// The Run Command is a child of the shared VM, so it lives in rg-shared and outlives rg-dmauth.
// It takes the VM's region, read here from the VM and passed as sharedVmLocation.
module bootstrap 'modules/dmauth-bootstrap.bicep' = {
  name: 'dmauth-bootstrap'
  scope: resourceGroup(sharedResourceGroupName)
  params: {
    sharedVmLocation: sharedVm.location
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
output deployStorageAccountName string = deployStorage.outputs.storageAccountName
output deployContainerName string = deployStorage.outputs.containerName
