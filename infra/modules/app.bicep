// All OllamaApp resources inside the resource group (called from ../main.bicep).

param location string
param namePrefix string
param apiImage string
param ollamaImage string
param ollamaModel string
param googleClientId string
param allowedEmail string
param registryServer string
param registryUsername string
@secure()
param registryPassword string
param staticWebAppLocation string
param tags object

var suffix = uniqueString(resourceGroup().id)
var logAnalyticsName = 'log-${namePrefix}-${suffix}'
var environmentName = 'cae-${namePrefix}'
var ollamaAppName = '${namePrefix}-ollama'
var apiAppName = '${namePrefix}-api'
var staticWebAppName = 'swa-${namePrefix}-${suffix}'

var usePrivateRegistry = !empty(registryUsername) && !empty(registryPassword)
var registrySecrets = usePrivateRegistry
  ? [
      {
        name: 'registry-password'
        value: registryPassword
      }
    ]
  : []
var registries = usePrivateRegistry
  ? [
      {
        server: registryServer
        username: registryUsername
        passwordSecretRef: 'registry-password'
      }
    ]
  : []

// ---------- Logs (small daily cap so logs never eat the budget) ----------
resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  tags: tags
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
    workspaceCapping: {
      dailyQuotaGb: json('0.1')
    }
  }
}

// ---------- Container Apps Environment (Consumption only) ----------
resource environment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: environmentName
  location: location
  tags: tags
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logs.properties.customerId
        sharedKey: logs.listKeys().primarySharedKey
      }
    }
    zoneRedundant: false
  }
}

// ---------- Static Web App (Free) – React frontend ----------
// Created before the API so its URL can go into the API's CORS settings.
resource staticWebApp 'Microsoft.Web/staticSites@2023-12-01' = {
  name: staticWebAppName
  location: staticWebAppLocation
  tags: tags
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {
    // Content is uploaded by the deploy workflow (deployment token), not linked to the repo.
    allowConfigFileUpdates: true
    stagingEnvironmentPolicy: 'Disabled'
  }
}

var frontendUrl = 'https://${staticWebApp.properties.defaultHostname}'

// ---------- Ollama: internal only, model inside the image, scales to zero ----------
resource ollamaApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: ollamaAppName
  location: location
  tags: tags
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: false // reachable only from apps in this environment
        targetPort: 11434
        transport: 'http'
        allowInsecure: true // the API calls it over plain http inside the environment
      }
      secrets: registrySecrets
      registries: registries
    }
    template: {
      containers: [
        {
          name: 'ollama'
          image: ollamaImage
          resources: {
            cpu: json('2.0')
            memory: '4Gi'
          }
          env: [
            {
              name: 'OLLAMA_KEEP_ALIVE'
              value: '-1'
            }
          ]
          probes: [
            {
              type: 'Startup'
              tcpSocket: {
                port: 11434
              }
              initialDelaySeconds: 2
              periodSeconds: 3
              failureThreshold: 40
            }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 1
        rules: [
          {
            name: 'http'
            http: {
              metadata: {
                concurrentRequests: '10'
              }
            }
          }
        ]
      }
    }
  }
}

// ---------- API: public HTTPS, .NET backend, scales to zero ----------
var authEnv = concat(
  empty(googleClientId)
    ? []
    : [
        {
          name: 'Auth__GoogleClientId'
          value: googleClientId
        }
      ],
  empty(allowedEmail)
    ? []
    : [
        {
          name: 'Auth__AllowedEmails__0'
          value: allowedEmail
        }
      ]
)

resource apiApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: apiAppName
  location: location
  tags: tags
  properties: {
    managedEnvironmentId: environment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
      }
      secrets: registrySecrets
      registries: registries
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: concat(
            [
              {
                // appsettings.json sets "urls" to localhost:5080; a plain env var overrides it.
                name: 'urls'
                value: 'http://+:8080'
              }
              {
                name: 'Ollama__BaseUrl'
                value: 'http://${ollamaApp.name}'
              }
              {
                name: 'Ollama__Model'
                value: ollamaModel
              }
              {
                name: 'Cors__Origins__0'
                value: frontendUrl
              }
            ],
            authEnv
          )
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 1
        rules: [
          {
            name: 'http'
            http: {
              metadata: {
                concurrentRequests: '20'
              }
            }
          }
        ]
      }
    }
  }
}

output apiUrl string = 'https://${apiApp.properties.configuration.ingress.fqdn}'
output frontendUrl string = frontendUrl
output staticWebAppName string = staticWebApp.name
