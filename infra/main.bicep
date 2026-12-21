// Gjum's Azure resources: the API as one Container App. Applied by CI on every merge to master.
// What's deliberately not here, because it would cost money (docs/specs/2026-12-21-azure-deploy-design.md):
// - Log Analytics: the environment has no log destination; the portal's live log stream still works.
// - Azure Container Registry: the image comes from ghcr.io, public, so no pull credentials.
// - Azure Database for PostgreSQL: the database is Neon's free plan, reached by connection string.

@description('API image, e.g. ghcr.io/leartmekolli/gjum-api:<commit sha>.')
param image string

@description('Npgsql connection string for the Neon database.')
@secure()
param neonConnectionString string

@description('Browser origin of the web build, allowed by the API\'s CORS policy.')
param webOrigin string

param location string = resourceGroup().location

resource containerEnv 'Microsoft.App/managedEnvironments@2025-07-01' = {
  name: 'gjum-env'
  location: location
  // No appLogsConfiguration: leaving it out is how Azure means "no log destination".
  // (The string 'none' is rejected.)
  properties: {}
}

resource api 'Microsoft.App/containerApps@2025-07-01' = {
  name: 'gjum-api'
  location: location
  properties: {
    managedEnvironmentId: containerEnv.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080 // the .NET container image's default HTTP port
        allowInsecure: false
      }
      secrets: [
        {
          name: 'db-connection'
          value: neonConnectionString
        }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: image
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            {
              name: 'ConnectionStrings__gjum'
              secretRef: 'db-connection'
            }
            {
              name: 'Cors__AllowedOrigins__0'
              value: webOrigin
            }
          ]
        }
      ]
      // Scale to zero keeps idle cost at zero; one replica caps the worst case inside the free grant.
      scale: {
        minReplicas: 0
        maxReplicas: 1
      }
    }
  }
}

output apiUrl string = 'https://${api.properties.configuration.ingress.fqdn}'
