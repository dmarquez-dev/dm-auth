// Log Analytics workspace shared by the applications hosted on the shared VM (contract C1.3).

@description('Azure region of the workspace.')
param location string

@description('Name of the shared Log Analytics workspace.')
param logAnalyticsWorkspaceName string

resource workspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsWorkspaceName
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

output logAnalyticsWorkspaceId string = workspace.id
