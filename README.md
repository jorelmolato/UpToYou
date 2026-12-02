# UpToYou

UpToYou randomly picks a nearby restaurant using your browser's location and Google Places Nearby Search (New). It searches up to 20 results and avoids the previous pick when another result is available.

## Requirements

- Node.js compatible with Vite 8 and .NET 11 SDK
- A Google Cloud project with billing enabled and **Places API (New)** enabled. Nearby Search incurs Google Maps Platform charges; the requested rating fields use the Enterprise SKU.
- A server-side API key restricted to Places API (New) and, for deployment, the server's outbound IP addresses.

## Run locally

From `server`, keep the key outside the source tree using .NET user secrets:

```powershell
dotnet user-secrets init
dotnet user-secrets set "GooglePlaces:ApiKey" "YOUR_API_KEY"
dotnet run
```

In another terminal:

```powershell
cd client
npm install
npm run dev
```

Open the Vite URL and allow location access when prompted. Browsers require a secure context for geolocation (HTTPS or localhost). The development frontend proxies `/api` to the backend at `http://localhost:5169`.

For deployment, set `GooglePlaces__ApiKey` as a server environment variable, serve the built frontend over HTTPS, and route `/api` requests to the .NET application. Do not expose the API key to the browser. Restrict access and add rate limiting as appropriate before exposing the API publicly, since requests can incur charges.

Results and location are not persisted by the app. Google Maps Platform usage, attribution, privacy policy, and terms requirements apply; review the [Places API policies](https://developers.google.com/maps/documentation/places/web-service/policies) before deployment.
