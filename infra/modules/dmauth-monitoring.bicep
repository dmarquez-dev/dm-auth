// Application Insights for DM Auth, workspace-based on the shared Log Analytics workspace.

@description('Azure region of the Application Insights resource.')
param location string

@description('Name of the DM Auth Application Insights resource.')
param appInsightsName string

@description('Resource id of the shared Log Analytics workspace.')
param logAnalyticsWorkspaceId string

resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalyticsWorkspaceId
  }
}

output appInsightsName string = appInsights.name
