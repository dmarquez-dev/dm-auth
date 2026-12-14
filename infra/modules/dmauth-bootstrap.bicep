// The bootstrap-dmauth Run Command on the shared VM: configures the DM Auth app pools, sites,
// API settings, SPA web.config and database. Deployed into the shared resource group, so deleting
// rg-dmauth does not delete it. No parameter carries a secret.

@description('Azure region of the shared VM.')
param location string

@description('Name of the shared Windows VM.')
param sharedVmName string

@description('Host name of the SPA site.')
param spaHostName string

@description('Host name of the API site.')
param apiHostName string

@description('Audience the API issues and validates JWTs for.')
param jwtAudience string

@description('URI of the DM Auth Key Vault.')
param keyVaultUri string

@description('Versionless identifier of the Data Protection key.')
param dataProtectionKeyId string

resource sharedVm 'Microsoft.Compute/virtualMachines@2024-07-01' existing = {
  name: sharedVmName
}

resource bootstrapRunCommand 'Microsoft.Compute/virtualMachines/runCommands@2024-07-01' = {
  parent: sharedVm
  name: 'bootstrap-dmauth'
  location: location
  properties: {
    source: {
      script: loadTextContent('../scripts/bootstrap-dmauth.ps1')
    }
    parameters: [
      {
        name: 'ApiHostName'
        value: apiHostName
      }
      {
        name: 'SpaHostName'
        value: spaHostName
      }
      {
        name: 'KeyVaultUri'
        value: keyVaultUri
      }
      {
        name: 'DataProtectionKeyId'
        value: dataProtectionKeyId
      }
      {
        name: 'JwtAudience'
        value: jwtAudience
      }
      {
        name: 'SpaWebConfigBase64'
        value: loadFileAsBase64('../iis/dmauth-spa.web.config')
      }
    ]
    treatFailureAsDeploymentFailure: true
    asyncExecution: false
  }
}
