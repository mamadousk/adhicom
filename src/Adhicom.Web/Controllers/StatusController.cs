using Microsoft.AspNetCore.Mvc;

namespace Adhicom.Web.Controllers;

/// <summary>Page de statut publique (/statut). Vérifications légères côté serveur, cache 30 s.</summary>
public class StatusController : Controller
{
    private readonly Adhicom.Infrastructure.Persistence.AdhicomDbContext _db;
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;

    public StatusController(Adhicom.Infrastructure.Persistence.AdhicomDbContext db, IConfiguration config, IWebHostEnvironment env)
        => (_db, _config, _env) = (db, config, env);

    [HttpGet("/statut")]
    [ResponseCache(Duration = 30, Location = ResponseCacheLocation.Any)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var components = new List<(string Name, string Status, string Detail)>();

        // 1) Base de données
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
            await _db.Database.CanConnectAsync(timeoutCts.Token);
            components.Add(("Base de données", "ok", "PostgreSQL — accessible"));
        }
        catch (Exception ex)
        {
            components.Add(("Base de données", "ko", $"Injoignable : {ex.GetType().Name}"));
        }

        // 2) Stockage fichiers (wwwroot/uploads)
        try
        {
            var root = string.IsNullOrWhiteSpace(_env.WebRootPath) ? Path.Combine(AppContext.BaseDirectory, "wwwroot") : _env.WebRootPath;
            var uploads = Path.Combine(root, "uploads");
            Directory.CreateDirectory(uploads);
            var probe = Path.Combine(uploads, $".probe-{Guid.NewGuid():N}");
            await System.IO.File.WriteAllTextAsync(probe, "ok", ct);
            System.IO.File.Delete(probe);
            components.Add(("Stockage fichiers", "ok", "Écriture OK"));
        }
        catch (Exception ex)
        {
            components.Add(("Stockage fichiers", "ko", $"Écriture impossible : {ex.GetType().Name}"));
        }

        // 3) E-mail sortant
        var smtp = _config["Smtp:Host"];
        components.Add(string.IsNullOrWhiteSpace(smtp)
            ? ("E-mail transactionnel", "warn", "Mode journalisé (dev) — configurez SMTP_HOST pour l'envoi réel")
            : ("E-mail transactionnel", "ok", $"SMTP via {smtp}"));

        // 4) Anti-bot (informatif)
        components.Add(string.IsNullOrWhiteSpace(_config["Adhicom:Turnstile:SecretKey"])
            ? ("Anti-bot (Turnstile)", "warn", "Désactivé — renseigner Turnstile__SecretKey pour l'activer")
            : ("Anti-bot (Turnstile)", "ok", "Activé"));

        var overall = components.Any(c => c.Status == "ko") ? "ko" : components.Any(c => c.Status == "warn") ? "warn" : "ok";
        ViewData["Overall"] = overall;
        ViewData["CheckedAtUtc"] = DateTime.UtcNow;
        ViewData["Components"] = components;
        return View();
    }
}
