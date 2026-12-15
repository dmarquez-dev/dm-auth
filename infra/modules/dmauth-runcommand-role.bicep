// The custom role that lets the GitHub OIDC identity create and read managed Run Commands on the
// shared VM, and its assignment scoped to that VM (G3). Deployed into the shared resource group.
// The role is custom because the built-in role Microsoft Learn names for running a managed Run
// Command, Virtual Machine Contributor, carries Microsoft.Compute/virtualMachines/*
// (https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#limiting-access-to-run-command).
// Of the three virtualMachines/runCommands operations (read, write, delete), delete is not granted.

@description('Name of the shared Windows VM the deploy workflows run commands on.')
param sharedVmName string

@description('Principal id of the GitHub OIDC identity that runs the deploy commands.')
param githubPrincipalId string

var runCommandOperatorRoleName = 'DM Auth VM Run Command Operator'

resource sharedVm 'Microsoft.Compute/virtualMachines@2024-07-01' existing = {
  name: sharedVmName
}

resource runCommandOperatorRole 'Microsoft.Authorization/roleDefinitions@2022-04-01' = {
  name: guid(resourceGroup().id, runCommandOperatorRoleName)
  properties: {
    roleName: runCommandOperatorRoleName
    description: 'Reads the VM and creates, updates and reads its managed Run Commands. Cannot delete them.'
    type: 'CustomRole'
    assignableScopes: [
      resourceGroup().id
    ]
    permissions: [
      {
        actions: [
          'Microsoft.Compute/virtualMachines/read'
          'Microsoft.Compute/virtualMachines/runCommands/read'
          'Microsoft.Compute/virtualMachines/runCommands/write'
        ]
        notActions: []
        dataActions: []
        notDataActions: []
      }
    ]
  }
}

// The role definition id is written in subscription form, as the built-in role ids are, rather than
// the resource-group-scoped id that runCommandOperatorRole.id gives in this module.
var runCommandOperatorRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', runCommandOperatorRole.name)

// G3: the GitHub OIDC identity runs deploy commands on the shared VM, and on nothing else.
resource githubRunCommandOperatorRole 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(sharedVm.id, githubPrincipalId, runCommandOperatorRoleId)
  scope: sharedVm
  properties: {
    roleDefinitionId: runCommandOperatorRoleId
    principalId: githubPrincipalId
    principalType: 'ServicePrincipal'
  }
}

output runCommandOperatorRoleId string = runCommandOperatorRoleId
