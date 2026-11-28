using Adhicom.Application.Notifications;
using Adhicom.Application.Stores;
using Adhicom.Application.Subscriptions;
using Adhicom.Application.Common;
using Adhicom.Domain.Catalog;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Areas.App.Controllers;

/// <summary>Modération des avis clients (approbation / rejet / suppression) pour la boutique active.</summary>
public class ReviewsController : MerchantControllerBase
{
    private readonly Adhicom.Infrastructure.Persistence.AdhicomDbContext _db;

    public ReviewsController(Adhicom.Infrastructure.Persistence.AdhicomDbContext db,
        IStoreService storeService, ITenantContext tenant, ICurrentUser currentUser, INotificationService notifications, ISubscriptionLimitService limits)
        : base(storeService, tenant, currentUser, notifications, limits)
        => _db = db;

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var plan = await Limits.GetEffectivePlanAsync(CurrentUserId, ct);
        ViewData["PlanLocked"] = !plan.AllowMarketing;
        ViewData["PlanName"] = plan.Name;
        var reviews = await _db.ProductReviews.Include(r => r.Product)
            .Where(r => r.StoreId == CurrentStore.Id)
            .OrderBy(r => r.Status).ThenByDescending(r => r.CreatedAtUtc)
            .Take(200)
            .ToListAsync(ct);
        return View(reviews);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanUseReviewsAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "Les avis clients sont réservés aux plans Pro et Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/reviews");
        }
        var review = await _db.ProductReviews.FirstOrDefaultAsync(r => r.StoreId == CurrentStore.Id && r.Id == id, ct);
        if (review is null) return NotFound();
        review.Status = ReviewStatus.Approved;
        review.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = "Avis publié sur la fiche produit.";
        return Redirect("/app/reviews");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanUseReviewsAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "Les avis clients sont réservés aux plans Pro et Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/reviews");
        }
        var review = await _db.ProductReviews.FirstOrDefaultAsync(r => r.StoreId == CurrentStore.Id && r.Id == id, ct);
        if (review is null) return NotFound();
        review.Status = ReviewStatus.Rejected;
        review.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = "Avis rejeté.";
        return Redirect("/app/reviews");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        if (RequireCanManage() is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanUseReviewsAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "Les avis clients sont réservés aux plans Pro et Business.";
            TempData["ToastType"] = "error";
            return Redirect("/app/reviews");
        }
        var review = await _db.ProductReviews.FirstOrDefaultAsync(r => r.StoreId == CurrentStore.Id && r.Id == id, ct);
        if (review is null) return NotFound();
        _db.ProductReviews.Remove(review);
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = "Avis supprimé.";
        return Redirect("/app/reviews");
    }
}
