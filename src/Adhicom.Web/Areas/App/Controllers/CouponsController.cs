using Adhicom.Application.Notifications;
using Adhicom.Application.Stores;
using Adhicom.Application.Subscriptions;
using Adhicom.Application.Common;
using Adhicom.Domain.Marketing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Areas.App.Controllers;

/// <summary>Codes promo de la boutique active (isolation tenant).</summary>
public class CouponsController : MerchantControllerBase
{
    private static readonly System.Text.RegularExpressions.Regex CodePattern =
        new(@"^[A-Z0-9_-]{3,40}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private readonly Adhicom.Infrastructure.Persistence.AdhicomDbContext _db;

    public CouponsController(Adhicom.Infrastructure.Persistence.AdhicomDbContext db,
        IStoreService storeService, ITenantContext tenant, ICurrentUser currentUser, INotificationService notifications, ISubscriptionLimitService limits)
        : base(storeService, tenant, currentUser, notifications, limits)
        => _db = db;

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var plan = await Limits.GetEffectivePlanAsync(CurrentUserId, ct);
        ViewData["PlanLocked"] = !plan.AllowCoupons;
        ViewData["PlanName"] = plan.Name;
        var coupons = await _db.Coupons.Where(c => c.StoreId == CurrentStore.Id)
            .OrderByDescending(c => c.IsActive).ThenByDescending(c => c.CreatedAtUtc)
            .ToListAsync(ct);
        return View(coupons);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string code, string? description, string type, decimal value,
        decimal? minSubtotal, DateTime? startsAt, DateTime? expiresAt, int? maxUses, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanUseCouponsAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "Les codes promo sont réservés aux plans Pro et Business. Passez à une formule supérieure pour les utiliser.";
            TempData["ToastType"] = "error";
            return Redirect("/app/coupons");
        }

        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        var errors = new List<string>();
        if (!CodePattern.IsMatch(normalized)) errors.Add("Code invalide (3–40 caractères : A–Z, 0–9, « - », « _ »).");
        if (!Enum.TryParse<CouponType>(type, ignoreCase: true, out var parsedType)) errors.Add("Type de remise invalide.");
        if (parsedType == CouponType.Percent && (value <= 0m || value > 100m)) errors.Add("Un pourcentage doit être entre 1 et 100.");
        if (parsedType == CouponType.Fixed && value <= 0m) errors.Add("Le montant fixe doit être positif.");
        if (expiresAt is not null && startsAt is not null && expiresAt < startsAt) errors.Add("La date d'expiration précède la date de début.");
        if (maxUses is < 1) errors.Add("Le nombre maximal d'usages doit être ≥ 1.");
        if (errors.Count > 0)
        {
            TempData["Toast"] = string.Join(" ", errors);
            TempData["ToastType"] = "error";
            return Redirect("/app/coupons");
        }

        var exists = await _db.Coupons.AnyAsync(c => c.StoreId == CurrentStore.Id && c.Code == normalized, ct);
        if (exists)
        {
            TempData["Toast"] = $"Le code « {normalized} » existe déjà dans cette boutique.";
            TempData["ToastType"] = "error";
            return Redirect("/app/coupons");
        }

        _db.Coupons.Add(new Coupon
        {
            StoreId = CurrentStore.Id,
            Code = normalized,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            Type = parsedType,
            Value = Math.Round(value, 2),
            MinSubtotal = minSubtotal is > 0m ? Math.Round(minSubtotal.Value, 2) : null,
            StartsAtUtc = startsAt is { } sa ? DateTime.SpecifyKind(sa.Date, DateTimeKind.Utc) : null,
            ExpiresAtUtc = expiresAt is { } ea ? DateTime.SpecifyKind(ea.Date, DateTimeKind.Utc) : null,
            MaxUses = maxUses,
            IsActive = true
        });
        await _db.SaveChangesAsync(ct);

        TempData["Toast"] = $"Code « {normalized} » créé.";
        return Redirect("/app/coupons");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanUseCouponsAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "Les codes promo sont réservés aux plans Pro et Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/coupons");
        }
        var coupon = await _db.Coupons.FirstOrDefaultAsync(c => c.StoreId == CurrentStore.Id && c.Id == id, ct);
        if (coupon is null) return NotFound();
        coupon.IsActive = !coupon.IsActive;
        coupon.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = coupon.IsActive ? $"Code « {coupon.Code} » réactivé." : $"Code « {coupon.Code} » désactivé.";
        return Redirect("/app/coupons");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanUseCouponsAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "Les codes promo sont réservés aux plans Pro et Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/coupons");
        }
        var coupon = await _db.Coupons.FirstOrDefaultAsync(c => c.StoreId == CurrentStore.Id && c.Id == id, ct);
        if (coupon is null) return NotFound();
        if (coupon.UsedCount > 0)
        {
            // Historique des commandes à préserver : on désactive plutôt que supprimer
            coupon.IsActive = false;
            TempData["Toast"] = "Code déjà utilisé : il a été désactivé pour préserver l'historique.";
        }
        else
        {
            _db.Coupons.Remove(coupon);
            TempData["Toast"] = $"Code « {coupon.Code} » supprimé.";
        }
        await _db.SaveChangesAsync(ct);
        return Redirect("/app/coupons");
    }
}
