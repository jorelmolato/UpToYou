# UpToYou

UpToYou randomly picks a nearby restaurant using either your browser's location or a location you search for with Google Places. It searches up to 20 places whose primary Google Places type is restaurant (including more specific restaurant types), keeps only operational restaurants that Google reports are open now and have a returned review published in the last two years, and avoids the previous pick when another result is available. Google's current opening status reflects each restaurant's local hours, including exceptional hours when available; places with unknown opening status are excluded. Google returns only a limited selection of reviews, so eligible restaurants may be missed if none of their returned reviews are recent. Google classifications, hours, and business information can be incomplete or outdated, so check the listing before visiting.

## Requirements

- Node.js compatible with Vite 8 and .NET 11 SDK
- A Google Cloud project with billing enabled and **Places API (New)** enabled. Nearby Search incurs Google Maps Platform charges; requesting reviews uses the Enterprise + Atmosphere SKU. Each location search uses the Text Search Pro SKU.
- A server-side API key restricted to Places API (New) and, for deployment, the server's outbound IP addresses.
- An Azure Key Vault containing the key and an Azure identity with permission to get that secret. For an RBAC-enabled vault, grant the identity the Key Vault Secrets User role at an appropriate scope.

## Run locally

From `server`, configure the vault and a separate Azure CLI profile outside the source tree using .NET user secrets:

```powershell
$profile = Join-Path $env:LOCALAPPDATA "UpToYou\Azure"
dotnet user-secrets set "KeyVault:VaultUrl" "https://YOUR-VAULT.vault.azure.net/"
dotnet user-secrets set "KeyVault:SecretName" "GooglePlaces--ApiKey"
dotnet user-secrets set "KeyVault:AzureCliConfigDirectory" $profile
```

In a separate terminal, sign in to the vault's tenant using that profile. This changes `AZURE_CONFIG_DIR` only in that terminal and leaves your normal Azure CLI profile untouched:

```powershell
$env:AZURE_CONFIG_DIR = Join-Path $env:LOCALAPPDATA "UpToYou\Azure"
az login --tenant YOUR-TENANT-ID --use-device-code --allow-no-subscriptions
```

Then, from `server`, start the API:

```powershell
dotnet run
```

With `KeyVault:AzureCliConfigDirectory` set, the API uses `AzureCliCredential` with that isolated profile; otherwise it uses `DefaultAzureCredential`. The API reads the secret at startup, so restart it after rotating the key. If the vault is configured but inaccessible, startup fails rather than falling back to another key. For local development without Key Vault, omit `KeyVault:VaultUrl` and set `GooglePlaces:ApiKey` using user secrets instead.

In another terminal:

```powershell
cd client
npm install
npm run dev
```

Open the Vite URL and choose either your current location or a searched city, address, or place. Current location requires browser permission and a secure context (HTTPS or localhost); searched locations do not. The development frontend proxies `/api` to the backend at `http://localhost:5169`.

Optionally select one or more restaurant categories; Google searches for places matching any selected primary type. Leave all categories unselected to search all restaurant primary types. Categorization depends on Google and can exclude restaurants whose primary type is listed differently. The `POST /api/suggestions` endpoint accepts an optional `categories` array with these values: `fast_food_restaurant`, `fine_dining_restaurant`, `buffet_restaurant`, `family_restaurant`, `seafood_restaurant`, `vegetarian_restaurant`, `pizza_restaurant`, and `barbecue_restaurant`. Omitted, null, and empty arrays retain the default search.

Run the API tests with `dotnet test tests\UpToYou.Api.Tests` from the project root.

## Suggestion rate limit

The API allows 30 suggestion requests per IP address in any rolling hour. Further requests return HTTP 429 with an `error` message and a `Retry-After` header. Location searches are not limited. The app has no user accounts, so people sharing an IP also share the limit. Counters are held in memory per app instance and reset on restart; this is not a global spending cap or protection against distributed abuse.

The server uses the connection's client IP and ignores untrusted `X-Forwarded-For` headers. Behind a reverse proxy, configure only verified, trusted proxy addresses or networks using `ForwardedHeaders__KnownProxies__0` (an IP address) or `ForwardedHeaders__KnownNetworks__0` (CIDR); additional entries use consecutive indices. Only the rightmost forwarded address is used. Do not trust arbitrary proxies or broad networks: attackers could spoof their IP and bypass the limit. For Azure App Service, verify the actual proxy and forwarding behavior for your deployment before configuring this; otherwise the proxy IP may be shared by multiple users. Configure an upstream rate limiter or restrict access if the proxy cannot be safely identified.

## Backend architecture

- `server`: ASP.NET Core controllers, HTTP contracts, error handling, and dependency registration.
- `backend/UpToYou.Application`: use cases and the places gateway interface.
- `backend/UpToYou.Domain`: place models and restaurant eligibility rules.
- `backend/UpToYou.Infrastructure`: Google Places and Azure Key Vault integrations.

The controllers expose `POST /api/locations` and `POST /api/suggestions` for web or mobile clients; the existing request and response formats are unchanged. The application and domain layers do not depend on ASP.NET Core or the external providers. For mobile clients, host the API at an HTTPS address accessible to the device; `localhost` refers to the device itself.

## Deploy to Azure App Service Free

The Windows App Service Free (F1) tier is suitable for testing, but has limited resources and no uptime SLA. Azure Key Vault and Google Places usage may still incur charges. The suggestion limit is not authentication or a global spending cap, and location searches are not limited: anyone who can reach the URL can use the API and incur Google charges. Restrict access or add protection before sharing the URL, and set Google API quotas and billing alerts.

1. In the Azure portal, create a **Web App** using the subscription and tenant that can access your existing Key Vault. Choose **Code**, **Windows**, and an App Service plan in the **Free F1** tier. Choose a .NET stack if the portal asks; the self-contained package below includes the .NET 11 runtime. Leave GitHub deployment and deployment build automation disabled for this manual deployment.
2. In the web app, enable its **system-assigned managed identity** under **Identity**. In the Key Vault, grant that identity permission to read the secret: for an RBAC vault, assign **Key Vault Secrets User** at the appropriate scope; for a vault using access policies, grant secret **Get** permission. Allow time for permissions to propagate and ensure the vault's networking permits access from the app.
3. Under the web app's **Environment variables**, add `KeyVault__VaultUrl` with your vault's HTTPS URL and, if needed, `KeyVault__SecretName` with the secret name. The default name is `GooglePlaces--ApiKey`. Do not set `KeyVault__AzureCliConfigDirectory` in Azure: it is only for local CLI authentication. Set the app's platform to **32 Bit** to match the package below, and enable **HTTPS Only**. Save the settings.
4. On your PC, from the repository root, install frontend dependencies and publish a fresh package:

   ```powershell
   Set-Location client
   npm ci
   if ($LASTEXITCODE -ne 0) { throw "Frontend dependency installation failed." }
   Set-Location ..
   $publishDir = Join-Path $env:TEMP ("UpToYou-publish-" + [guid]::NewGuid().ToString("N"))
   dotnet publish server\UpToYou.Api.csproj -c Release -r win-x86 --self-contained true -o $publishDir
   if ($LASTEXITCODE -ne 0) { throw "Publish failed." }
   $archive = "$publishDir.zip"
   Compress-Archive -Path "$publishDir\*" -DestinationPath $archive
   Write-Output "Deployment package: $archive"
   ```

   Publish builds the React app and places it in `wwwroot` alongside the API. The ZIP must contain the published files at its root, not an enclosing directory. It does not contain local user secrets. Repeat these commands to create a fresh package for each deployment.
5. In the web app, open **Development Tools > Advanced Tools > Go**. In Kudu, choose **Tools > Zip Push Deploy**, upload the ZIP, and wait for deployment to succeed. Alternatively, use the [Azure CLI ZIP deployment instructions](https://learn.microsoft.com/en-us/azure/app-service/deploy-zip). If using Azure CLI locally, use your isolated UpToYou profile rather than changing your normal work profile.
6. Open the web app's default HTTPS URL from its **Overview** page and test a location and a restaurant search. The React app and `/api` use the same origin; the Vite development proxy is not involved. If startup fails, check **Log stream**, Key Vault permissions and network access. The key is loaded at startup, so restart the app after rotating it.

Restrict the Google key to Places API (New) and the App Service's outbound IP addresses; Azure's **Properties** page lists possible outbound addresses, which can change. Do not expose the key to the browser.

### Install on your phone

Visit the deployed HTTPS URL and test a search first. On Android, use Chrome's menu and select **Install app** or **Add to Home screen**. On iPhone, open the URL in Safari, tap **Share**, then **Add to Home Screen** (and select **Open as Web App** if offered). Browser and OS versions may differ. The app launches as a standalone web app; it requires internet access to load and search. No offline service worker or offline restaurant searches are provided.

Results and location are not persisted by the app. Google Maps Platform usage, attribution, privacy policy, and terms requirements apply; review the [Places API policies](https://developers.google.com/maps/documentation/places/web-service/policies) before deployment.
