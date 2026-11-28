using System.Net;
using System.Text.RegularExpressions;
using Adhicom.Application.Notifications;
using Adhicom.Application.Stores;
using Adhicom.Application.Subscriptions;
using Adhicom.Application.Common;
using Adhicom.Domain.Stores;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Areas.App.Controllers;

/// <summary>Domaines personnalisés (plan Business) : ajout, instructions CNAME, vérification DNS, suppression.</summary>
public class DomainsController : MerchantControllerBase
{
    private static readonly Regex DomainPattern = new(@"^(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$", RegexOptions.Compiled);
    private readonly Adhicom.Infrastructure.Persistence.AdhicomDbContext _db;
    private readonly string _baseDomain;

    public DomainsController(Adhicom.Infrastructure.Persistence.AdhicomDbContext db,
        IStoreService storeService, ITenantContext tenant, ICurrentUser currentUser, INotificationService notifications, ISubscriptionLimitService limits,
        IConfiguration config)
        : base(storeService, tenant, currentUser, notifications, limits)
        => (_db, _baseDomain) = (db, (config["Adhicom:BaseDomain"] ?? "adhicom.com").ToLowerInvariant());

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var plan = await Limits.GetEffectivePlanAsync(CurrentStore.OwnerId, ct);
        ViewData["PlanLocked"] = !plan.AllowCustomDomain;
        ViewData["PlanName"] = plan.Name;
        ViewData["BaseDomain"] = _baseDomain;
        var domains = await _db.StoreDomains.Where(d => d.StoreId == CurrentStore.Id).OrderByDescending(d => d.IsPrimary).ThenBy(d => d.Domain).ToListAsync(ct);
        return View(domains);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(string domain, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanAccessCustomDomainAsync(CurrentStore.OwnerId, ct))
        {
            TempData["Toast"] = "Les domaines personnalisés sont réservés au plan Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/domains");
        }

        var normalized = NormalizeDomain(domain);
        if (normalized is null)
        {
            TempData["Toast"] = "Domaine invalide. Exemples : www.maboutique.cd, boutique.example.com (pas d'URL complète, pas de port).";
            TempData["ToastType"] = "error";
            return Redirect("/app/domains");
        }
        if (normalized == _baseDomain || normalized.EndsWith("." + _baseDomain, StringComparison.Ordinal))
        {
            TempData["Toast"] = "Les sous-domaines adhicom.com sont gérés automatiquement (votre-boutique.adhicom.com).";
            TempData["ToastType"] = "error";
            return Redirect("/app/domains");
        }
        if (await _db.StoreDomains.AnyAsync(d => d.Domain == normalized, ct))
        {
            TempData["Toast"] = "Ce domaine est déjà rattaché (à cette boutique ou une autre).";
            TempData["ToastType"] = "error";
            return Redirect("/app/domains");
        }

        _db.StoreDomains.Add(new StoreDomain { StoreId = CurrentStore.Id, Domain = normalized, IsPrimary = false, IsCustom = true, IsVerified = false });
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = $"Domaine {normalized} ajouté. Configurez le CNAME chez votre registrar puis cliquez sur « Vérifier ».";
        return Redirect("/app/domains");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanAccessCustomDomainAsync(CurrentStore.OwnerId, ct))
        {
            TempData["Toast"] = "Les domaines personnalisés sont réservés au plan Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/domains");
        }

        var domain = await _db.StoreDomains.FirstOrDefaultAsync(d => d.StoreId == CurrentStore.Id && d.Id == id && d.IsCustom, ct);
        if (domain is null) return NotFound();
        if (domain.IsVerified) { TempData["Toast"] = "Domaine déjà vérifié."; return Redirect("/app/domains"); }

        if (await PointsToAdhicomAsync(domain.Domain))
        {
            domain.IsVerified = true;
            domain.VerifiedAtUtc = DateTime.UtcNow;
            domain.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            TempData["Toast"] = $"« {domain.Domain} » est vérifié et sert votre boutique. Le TLS se provisionne côté passerelle (voir la doc opérations).";
        }
        else
        {
            TempData["Toast"] = $"{domain.Domain} ne pointe pas encore sur Adhicom. Vérifiez le CNAME chez votre registrar (propagation DNS jusqu'à 24 h).";
            TempData["ToastType"] = "error";
        }
        return Redirect("/app/domains");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var domain = await _db.StoreDomains.FirstOrDefaultAsync(d => d.StoreId == CurrentStore.Id && d.Id == id && d.IsCustom, ct);
        if (domain is null) return NotFound();
        _db.StoreDomains.Remove(domain);
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = $"Domaine {domain.Domain} supprimé. Le sous-domaine {CurrentStore.Slug}.{_baseDomain} reste actif.";
        return Redirect("/app/domains");
    }

    private static string? NormalizeDomain(string input)
    {
        var d = (input ?? string.Empty).Trim().ToLowerInvariant();
        d = d.Replace("https://", string.Empty).Replace("http://", string.Empty);
        var slash = d.IndexOf('/');
        if (slash >= 0) d = d[..slash];
        var colon = d.IndexOf(':');
        if (colon >= 0) d = d[..colon];
        d = d.TrimStart('.');
        return DomainPattern.IsMatch(d) ? d : null;
    }

    /// <summary>Le domaine partage-t-il au moins une IP avec adhicom.com ? (CNAME direct ou aplatissement CDN type Cloudflare).</summary>
    private async Task<bool> PointsToAdhicomAsync(string domain)
    {
        try
        {
            var ours = await Dns.GetHostAddressesAsync(_baseDomain);
            var theirs = await Dns.GetHostAddressesAsync(domain);
            var oursSet = ours.Select(ip => ip.ToString()).ToHashSet();
            return theirs.Any(ip => oursSet.Contains(ip.ToString()));
        }
        catch (Exception) { return false; }
    }
}
