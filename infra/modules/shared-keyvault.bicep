// The shared Key Vault that holds the VM administrator password (vm-admin-password) for the
// shared deployment's parameter file to read through az.getSecret. The vault authorizes through
// Azure RBAC and lets Resource Manager read secrets during a template deployment. The template
// creates no secret and grants no role: the operator seeds the password once and holds the roles.

@description('Azure region of the Key Vault.')
param location string

@description('Name of the shared Key Vault.')
param keyVaultName string

resource keyVault 'Microsoft.KeyVault/vaults@2024-11-01' = {
  name: keyVaultName
  location: location
  properties: {
    tenantId: tenant().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enabledForTemplateDeployment: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
  }
}

output keyVaultName string = keyVault.name
