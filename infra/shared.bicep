// Shared hosting for DM Auth (contract C1): the rg-shared resource group, its Log Analytics
// workspace, network, public IP and the Windows VM that runs IIS and SQL Server Express, plus the
// bootstrap-host Run Command that configures that VM.
targetScope = 'subscription'

@description('Azure region for the resource group and every resource in it.')
param location string = 'westus2'

@description('Name of the shared hosting resource group.')
param resourceGroupName string = 'rg-shared'

@description('Name of the shared Windows VM.')
param vmName string = 'vm-shared'

@description('Size of the shared Windows VM.')
param vmSize string = 'Standard_B2s'

@description('Local administrator user name of the VM.')
param adminUsername string

@secure()
@description('Local administrator password of the VM. Supplied at deployment time, never committed.')
param adminPassword string

@description('CIDR prefix allowed to reach the VM over RDP (TCP 3389), e.g. the administrator\'s public IP as /32.')
param adminSourceAddressPrefix string

@description('DNS label of the public IP; the VM is reachable at <label>.<region>.cloudapp.azure.com.')
param publicIpDnsLabel string

@description('Name of the shared Log Analytics workspace.')
param logAnalyticsWorkspaceName string = 'log-shared'

resource sharedResourceGroup 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: resourceGroupName
  location: location
}

module monitoring 'modules/shared-monitoring.bicep' = {
  name: 'shared-monitoring'
  scope: sharedResourceGroup
  params: {
    location: location
    logAnalyticsWorkspaceName: logAnalyticsWorkspaceName
  }
}

module network 'modules/shared-network.bicep' = {
  name: 'shared-network'
  scope: sharedResourceGroup
  params: {
    location: location
    adminSourceAddressPrefix: adminSourceAddressPrefix
    publicIpDnsLabel: publicIpDnsLabel
  }
}

module host 'modules/shared-vm.bicep' = {
  name: 'shared-vm'
  scope: sharedResourceGroup
  params: {
    location: location
    vmName: vmName
    vmSize: vmSize
    adminUsername: adminUsername
    adminPassword: adminPassword
    subnetId: network.outputs.subnetId
    publicIpId: network.outputs.publicIpId
  }
}

output resourceGroupName string = sharedResourceGroup.name
output vmName string = host.outputs.vmName
output vmPrincipalId string = host.outputs.vmPrincipalId
output publicIpAddress string = network.outputs.publicIpAddress
output publicIpFqdn string = network.outputs.publicIpFqdn
output logAnalyticsWorkspaceId string = monitoring.outputs.logAnalyticsWorkspaceId
