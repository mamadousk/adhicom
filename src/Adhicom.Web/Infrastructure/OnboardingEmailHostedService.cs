using Adhicom.Application.Common;
using Adhicom.Application.Notifications;
using Adhicom.Domain.Notifications;
using Adhicom.Domain.Common;
using Adhicom.Infrastructure.Identity;
using Adhicom.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Infrastructure;

/// <summary>
/// E-mails d'onboarding J2 et J7 : relance les commerçants inscrits sans avoir finalisé leur configuration.
/// J0 (bienvenue) est envoyé à l'inscription. Chaque message est envoyé une seule fois (marquage via notifications in-app).
/// Les e-mails transitent par le canal configuré (journalisé par défaut ; SMTP si Smtp:Host est renseigné).
/// </summary>
public sealed class OnboardingEmailHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OnboardingEmailHostedService> _logger;

    public OnboardingEmailHostedService(IServiceScopeFactory scopeFactory, ILogger<OnboardingEmailHostedService> logger)
        => (_scopeFactory, _logger) = (scopeFactory, logger);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await RunPassAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans le service d'e-mails d'onboarding");
            }
            await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
        }
    }

    private async Task RunPassAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<AdhicomDbContext>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var email = sp.GetRequiredService<IEmailSender>();
        var notifications = sp.GetRequiredService<INotificationService>();
        var now = DateTime.UtcNow;

        var merchants = await userManager.GetUsersInRoleAsync(AppRoles.Merchant);
        foreach (var user in merchants)
        {
            if (!user.IsActive || string.IsNullOrWhiteSpace(user.Email)) continue;
            var ageHours = (now - user.CreatedAtUtc).TotalHours;
            if (ageHours < 0) continue;

            if (ageHours is >= 48 and < 96 && await SendOnceAsync(db, user, "onboarding_j2",
                "Votre boutique vous attend 🛒",
                $"Bonjour {user.FirstName},\n\nVotre compte Adhicom est prêt. Il ne vous reste plus qu'à créer votre boutique (5 minutes) :\nhttps://adhicom.com/app/stores/create\n\nAstuce : ajoutez 3 produits avec photos — les boutiques avec photos reçoivent 3× plus de commandes.\n\n— L'équipe Adhicom", ct))
            {
                _logger.LogInformation("Onboarding J2 envoyé pour {Email}", user.Email);
            }

            if (ageHours is >= 168 and < 240 && await SendOnceAsync(db, user, "onboarding_j7",
                "Besoin d'un coup de main pour votre boutique ?",
                $"Bonjour {user.FirstName},\n\nCela fait une semaine depuis votre inscription. Besoin d'aide pour : créer votre boutique, ajouter vos moyens de paiement (Mobile Money, paiement à la livraison) ou partager votre lien ?\n\nRépondez simplement à cet e-mail, on vous guide. Support : support@adhicom.com\n\n— L'équipe Adhicom", ct))
            {
                _logger.LogInformation("Onboarding J7 envoyé pour {Email}", user.Email);
            }
        }

        static async Task<bool> SendOnceAsync(AdhicomDbContext db, ApplicationUser user, string tag, string subject, string body, CancellationToken ct)
        {
            var uid = Guid.TryParse(user.Id, out var g) ? g : (Guid?)null;
            if (uid is null) return false;
            var already = await db.Notifications.AnyAsync(n => n.UserId == uid && n.Type == tag, ct);
            if (already) return false;

            await email.SendAsync(user.Email!, subject, body, ct);
            db.Notifications.Add(new Notification { UserId = uid, Title = subject, Body = body, Type = tag, Link = "/app" });
            await db.SaveChangesAsync(ct);
            return true;
        }
    }
}
