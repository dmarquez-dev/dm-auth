// The shared Key Vault, deployed on its own before the shared deployment: infra/shared.bicepparam
// reads the VM administrator password from it when the dm-shared deployment runs, so the vault must
// exist first, including on a new subscription. Every parameter has a default; no parameter file.
//
//   az deployment sub create --name dm-shared-vault --location westus2 --template-file infra/shared-vault.bicep
targetScope = 'subscription'

@description('Azure region for the resource group and the Key Vault.')
param location string = 'westus2'

@description('Name of the shared hosting resource group; the same group infra/shared.bicep declares.')
param resourceGroupName string = 'rg-shared'

@description('Name of the shared Key Vault.')
param keyVaultName string = 'kv-dm-shared'

resource sharedResourceGroup 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: resourceGroupName
  location: location
}

module vault 'modules/shared-keyvault.bicep' = {
  name: 'shared-keyvault'
  scope: sharedResourceGroup
  params: {
    location: location
    keyVaultName: keyVaultName
  }
}

output keyVaultName string = vault.outputs.keyVaultName
