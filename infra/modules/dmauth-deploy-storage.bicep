// The private staging storage the deploy workflows upload packages to, and the two container-scoped
// role grants: the GitHub OIDC identity writes packages (Storage Blob Data Contributor) and the
// shared VM's system-assigned identity reads them (Storage Blob Data Reader). The account accepts no
// shared key and no anonymous access, so a Microsoft Entra token is the only way in.

@description('Azure region of the storage account.')
param location string

@description('Name of the staging storage account.')
param storageAccountName string

@description('Name of the blob container that holds the deploy packages.')
param containerName string

@description('Principal id of the GitHub OIDC identity that uploads packages.')
param githubPrincipalId string

@description('Principal id of the shared VM\'s system-assigned identity that downloads packages.')
param vmPrincipalId string

var storageBlobDataContributorRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'ba92f5b4-2d11-453d-a403-e96b0029c9fe')
var storageBlobDataReaderRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '2a2b9908-6ea1-4ae2-8e65-a410df84e7d1')

resource storageAccount 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  name: storageAccountName
  location: location
  kind: 'StorageV2'
  sku: {
    name: 'Standard_LRS'
  }
  properties: {
    accessTier: 'Hot'
    allowBlobPublicAccess: false
    allowSharedKeyAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storageAccount
  name: 'default'
}

resource packageContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: containerName
  properties: {
    publicAccess: 'None'
  }
}

// Every deploy uploads a uniquely named package, so a package is deleted seven days after it was written.
resource lifecyclePolicy 'Microsoft.Storage/storageAccounts/managementPolicies@2023-05-01' = {
  parent: storageAccount
  name: 'default'
  properties: {
    policy: {
      rules: [
        {
          name: 'delete-old-deploy-packages'
          enabled: true
          type: 'Lifecycle'
          definition: {
            filters: {
              blobTypes: [
                'blockBlob'
              ]
              prefixMatch: [
                '${containerName}/'
              ]
            }
            actions: {
              baseBlob: {
                delete: {
                  daysAfterModificationGreaterThan: 7
                }
              }
            }
          }
        }
      ]
    }
  }
}

// G1: the GitHub OIDC identity uploads packages into the container, and nowhere else.
resource githubBlobContributorRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(packageContainer.id, githubPrincipalId, storageBlobDataContributorRoleId)
  scope: packageContainer
  properties: {
    roleDefinitionId: storageBlobDataContributorRoleId
    principalId: githubPrincipalId
    principalType: 'ServicePrincipal'
  }
}

// G2: the shared VM's identity reads packages from the container, and nowhere else.
resource vmBlobReaderRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(packageContainer.id, vmPrincipalId, storageBlobDataReaderRoleId)
  scope: packageContainer
  properties: {
    roleDefinitionId: storageBlobDataReaderRoleId
    principalId: vmPrincipalId
    principalType: 'ServicePrincipal'
  }
}

output storageAccountName string = storageAccount.name
output containerName string = packageContainer.name
