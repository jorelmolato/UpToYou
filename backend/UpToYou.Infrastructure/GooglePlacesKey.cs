using Azure.Core;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;

namespace UpToYou.Infrastructure;

public record GooglePlacesKey(string? Value);

public static class GooglePlacesKeyLoader
{
    public static async Task<GooglePlacesKey> LoadAsync(
        string? configuredApiKey, string? vaultUrl, string? secretName, string? cliConfigDirectory)
    {
        if (string.IsNullOrWhiteSpace(vaultUrl)) return new GooglePlacesKey(configuredApiKey);
        if (!Uri.TryCreate(vaultUrl, UriKind.Absolute, out var vaultUri) || vaultUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("KeyVault:VaultUrl must be an absolute HTTPS URL.");

        TokenCredential credential;
        if (!string.IsNullOrWhiteSpace(cliConfigDirectory))
        {
            if (!Path.IsPathFullyQualified(cliConfigDirectory))
                throw new InvalidOperationException("KeyVault:AzureCliConfigDirectory must be an absolute path.");
            Environment.SetEnvironmentVariable("AZURE_CONFIG_DIR", cliConfigDirectory);
            credential = new AzureCliCredential();
        }
        else
        {
            credential = new DefaultAzureCredential();
        }

        var client = new SecretClient(vaultUri, credential);
        var secret = await client.GetSecretAsync(secretName ?? "GooglePlaces--ApiKey");
        if (string.IsNullOrWhiteSpace(secret.Value.Value))
            throw new InvalidOperationException("The configured Key Vault secret is empty.");
        return new GooglePlacesKey(secret.Value.Value);
    }
}
