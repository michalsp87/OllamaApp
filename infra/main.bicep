// OllamaApp – Azure infrastructure (subscription scope).
//
// Creates the resource group and everything inside it:
//   - Log Analytics workspace (Container Apps logs, capped daily ingestion)
//   - Container Apps Environment (Consumption)
//   - Container App "ollama" (internal only, model baked into the image, 0–1 replicas)
//   - Container App "api"    (public HTTPS, .NET backend, 0–1 replicas)
//   - Static Web App (Free) for the React frontend
//
// Deployed by .github/workflows/deploy.yml:
//   az deployment sub create --location westeurope --template-file infra/main.bicep --parameters ...

targetScope = 'subscription'

@description('Azure region for all resources.')
param location string = 'westeurope'

@description('Name of the resource group that holds the whole app (deleted by the destroy workflow).')
param resourceGroupName string = 'rg-ollamaapp-prod'

@description('Short prefix used in resource names.')
@minLength(3)
@maxLength(12)
param namePrefix string = 'ollamaapp'

@description('Full image reference of the .NET API, e.g. ghcr.io/owner/ollamaapp-api:<sha>.')
param apiImage string

@description('Full image reference of Ollama with the model inside, e.g. ghcr.io/owner/ollamaapp-ollama:<sha>.')
param ollamaImage string

@description('Model baked into the Ollama image (must match the image build arg).')
param ollamaModel string = 'qwen2.5:0.5b'

@description('Google OAuth Client ID (Web application). Empty = login disabled in the API.')
param googleClientId string = ''

@description('Google account allowed to use the chat. Empty = nobody is on the allow list.')
param allowedEmail string = ''

@description('Container registry server of the images.')
param registryServer string = 'ghcr.io'

@description('Registry user for private GHCR packages. Leave empty when the packages are public.')
param registryUsername string = ''

@secure()
@description('Registry password / PAT (read:packages) for private GHCR packages. Leave empty when the packages are public.')
param registryPassword string = ''

@description('Region of the Static Web App (Free tier is available only in some regions).')
@allowed([
  'westeurope'
  'centralus'
  'eastus2'
  'westus2'
  'eastasia'
])
param staticWebAppLocation string = 'westeurope'

param tags object = {
  app: 'ollamaapp'
  managedBy: 'bicep'
}

resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: resourceGroupName
  location: location
  tags: tags
}

module app 'modules/app.bicep' = {
  name: 'ollamaapp-resources'
  scope: rg
  params: {
    location: location
    namePrefix: namePrefix
    apiImage: apiImage
    ollamaImage: ollamaImage
    ollamaModel: ollamaModel
    googleClientId: googleClientId
    allowedEmail: allowedEmail
    registryServer: registryServer
    registryUsername: registryUsername
    registryPassword: registryPassword
    staticWebAppLocation: staticWebAppLocation
    tags: tags
  }
}

output resourceGroupName string = rg.name
output apiUrl string = app.outputs.apiUrl
output frontendUrl string = app.outputs.frontendUrl
output staticWebAppName string = app.outputs.staticWebAppName
