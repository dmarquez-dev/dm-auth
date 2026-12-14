// The shared Windows VM (contract C1.3) and the bootstrap-host managed Run Command that installs
// IIS, URL Rewrite, the ASP.NET Core Hosting Bundle and SQL Server 2025 Express on it (C1.4, C1.5).

@description('Azure region of the VM and its network interface.')
param location string

@description('Name of the shared Windows VM.')
param vmName string

@description('Size of the shared Windows VM.')
param vmSize string

@description('Local administrator user name of the VM.')
param adminUsername string

@secure()
@description('Local administrator password of the VM.')
param adminPassword string

@description('Resource id of the snet-hosting subnet.')
param subnetId string

@description('Resource id of the pip-shared public IP.')
param publicIpId string

resource nic 'Microsoft.Network/networkInterfaces@2024-05-01' = {
  name: 'nic-${vmName}'
  location: location
  properties: {
    ipConfigurations: [
      {
        name: 'ipconfig1'
        properties: {
          privateIPAllocationMethod: 'Dynamic'
          subnet: {
            id: subnetId
          }
          publicIPAddress: {
            id: publicIpId
          }
        }
      }
    ]
  }
}

resource vm 'Microsoft.Compute/virtualMachines@2024-07-01' = {
  name: vmName
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    hardwareProfile: {
      vmSize: vmSize
    }
    osProfile: {
      computerName: take(vmName, 15)
      adminUsername: adminUsername
      adminPassword: adminPassword
      windowsConfiguration: {
        provisionVMAgent: true
        enableAutomaticUpdates: true
        patchSettings: {
          patchMode: 'AutomaticByOS'
        }
      }
    }
    storageProfile: {
      imageReference: {
        publisher: 'MicrosoftWindowsServer'
        offer: 'WindowsServer'
        sku: '2022-datacenter-azure-edition'
        version: 'latest'
      }
      osDisk: {
        name: 'osdisk-${vmName}'
        createOption: 'FromImage'
        deleteOption: 'Delete'
        managedDisk: {
          storageAccountType: 'StandardSSD_LRS'
        }
      }
    }
    securityProfile: {
      securityType: 'TrustedLaunch'
      uefiSettings: {
        secureBootEnabled: true
        vTpmEnabled: true
      }
    }
    networkProfile: {
      networkInterfaces: [
        {
          id: nic.id
        }
      ]
    }
    diagnosticsProfile: {
      bootDiagnostics: {
        enabled: true
      }
    }
  }
}

// The script is inlined at compile time and takes no parameters: it runs with its defaults under
// Windows PowerShell 5.1 as LocalSystem. A non-zero exit fails the deployment.
resource bootstrapHost 'Microsoft.Compute/virtualMachines/runCommands@2024-07-01' = {
  parent: vm
  name: 'bootstrap-host'
  location: location
  properties: {
    source: {
      script: loadTextContent('../scripts/bootstrap-host.ps1')
    }
    asyncExecution: false
    treatFailureAsDeploymentFailure: true
    timeoutInSeconds: 5400
  }
}

output vmName string = vm.name
output vmPrincipalId string = vm.identity.principalId
