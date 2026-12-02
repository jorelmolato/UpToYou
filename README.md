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

## Backend architecture

- `server`: ASP.NET Core controllers, HTTP contracts, error handling, and dependency registration.
- `backend/UpToYou.Application`: use cases and the places gateway interface.
- `backend/UpToYou.Domain`: place models and restaurant eligibility rules.
- `backend/UpToYou.Infrastructure`: Google Places and Azure Key Vault integrations.

The controllers expose `POST /api/locations` and `POST /api/suggestions` for web or mobile clients; the existing request and response formats are unchanged. The application and domain layers do not depend on ASP.NET Core or the external providers. For mobile clients, host the API at an HTTPS address accessible to the device; `localhost` refers to the device itself.

For deployment, configure `KeyVault__VaultUrl` and, if needed, `KeyVault__SecretName` as server environment variables. Enable a managed identity with permission to get the secret. Serve the built frontend over HTTPS and route `/api` requests to the .NET application. Do not expose the API key to the browser. Restrict access and add rate limiting as appropriate before exposing the API publicly, since requests can incur charges.

Results and location are not persisted by the app. Google Maps Platform usage, attribution, privacy policy, and terms requirements apply; review the [Places API policies](https://developers.google.com/maps/documentation/places/web-service/policies) before deployment.
