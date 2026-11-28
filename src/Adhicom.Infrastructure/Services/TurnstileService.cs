using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Adhicom.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Adhicom.Infrastructure.Services;

/// <summary>
/// Cloudflare Turnstile (anti-bot) pour le formulaire Contact et le tunnel de commande.
/// Activé uniquement si Adhicom:Turnstile:SecretKey est renseigné (variables d'environnement).
/// Aucun secret en base ni dans le dépôt ; les logs ne contiennent jamais la clef.
/// </summary>
public sealed class TurnstileService : ITurnstileService
{
    private const string VerifyUrl = "https://challenges.cloudflare.com/turnstile/v0/siteverify";
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpFactory;
    private readonly ILogger<TurnstileService> _logger;

    public TurnstileService(IConfiguration config, IHttpClientFactory httpFactory, ILogger<TurnstileService> logger)
        => (_config, _httpFactory, _logger) = (config, httpFactory, logger);

    public bool IsEnabled => !string.IsNullOrWhiteSpace(_config["Adhicom:Turnstile:SecretKey"]);
    public string? SiteKey => _config["Adhicom:Turnstile:SiteKey"];

    public async Task<bool> ValidateAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default)
    {
        var secret = _config["Adhicom:Turnstile:SecretKey"];
        if (string.IsNullOrWhiteSpace(secret)) return true; // désactivé : no-op
        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogWarning("Turnstile : token manquant");
            return false;
        }

        try
        {
            var client = _httpFactory.CreateClient("turnstile");
            using var response = await client.PostAsync(VerifyUrl, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = secret,
                ["response"] = token,
                ["remoteip"] = remoteIp ?? string.Empty
            }), cancellationToken);
            var payload = await response.Content.ReadFromJsonAsync<TurnstileVerifyResponse>(cancellationToken: cancellationToken);
            if (payload?.Success == true) return true;
            _logger.LogWarning("Turnstile : vérification échouée ({Errors})", payload?.ErrorCodes is { } e ? string.Join(',', e) : "aucune erreur détaillée");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Turnstile : erreur réseau lors de la vérification");
            // Fail-open contrôlé ? Non : fail-closed pour l'anti-bot, mais on journalise pour permettre un bypass manuel.
            return false;
        }
    }

    private sealed class TurnstileVerifyResponse
    {
        [JsonPropertyName("success")] public bool Success { get; set; }
        [JsonPropertyName("error-codes")] public List<string>? ErrorCodes { get; set; }
    }
}
