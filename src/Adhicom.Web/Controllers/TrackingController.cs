using Adhicom.Application.Common;
using Adhicom.Domain.Common;
using Adhicom.Domain.Orders;
using Adhicom.Infrastructure.Persistence;
using Adhicom.Web.Infrastructure;
using Adhicom.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Controllers;

/// <summary>
/// Suivi public d'une commande : numéro public + téléphone utilisé à la commande.
/// Aucune donnée sensible n'est exposée (nom masqué côté client par la vue).
/// Rate limiting : 10 requêtes/minute par IP (politique « public-forms »).
/// </summary>
[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-forms")]
[AllowAnonymous]
public class TrackingController : Controller
{
    private readonly AdhicomDbContext _db;
    private readonly ITenantContext _tenant;

    public TrackingController(AdhicomDbContext db, ITenantContext tenant) => (_db, _tenant) = (db, tenant);

    [HttpGet("/suivi")]
    public IActionResult Index(string? numero = null)
        => View(new TrackingViewModel { Form = new TrackingInputModel { OrderNumber = numero ?? string.Empty } });

    [HttpPost("/suivi")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(TrackingInputModel model, CancellationToken ct)
    {
        var vm = new TrackingViewModel { Form = model, Searched = true };
        if (!ModelState.IsValid) return View(vm);

        var number = model.OrderNumber.Trim().ToUpperInvariant().Replace(" ", "");
        var phone = NormalizePhone(model.CustomerPhone);

        Order? order;
        string? storeName;
        using (_tenant.BypassScope())
        {
            order = await _db.Orders.AsNoTracking().Include(o => o.Items).Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.OrderNumber == number, ct);
            storeName = order is null ? null : await _db.Stores.AsNoTracking().Where(s => s.Id == order.StoreId).Select(s => s.Name).FirstOrDefaultAsync(ct);
        }

        if (order is null || NormalizePhone(order.CustomerPhone) != phone)
        {
            vm.Found = false;
            return View(vm); // réponse volontairement identique en cas d'échec (pas d'énumération)
        }

        vm.Found = true;
        vm.StoreName = storeName;
        vm.OrderNumber = order.OrderNumber;
        vm.CreatedAtUtc = order.CreatedAtUtc;
        vm.StatusLabel = Ui.OrderStatus(order.Status);
        vm.IsCancelled = order.Status is OrderStatus.Cancelled or OrderStatus.Refused;
        vm.IsReturned = order.Status == OrderStatus.Returned;
        vm.ItemCount = order.Items.Sum(i => i.Quantity);
        vm.Total = order.Total;
        vm.Currency = order.Currency;

        var steps = new (string Label, OrderStatus Target)[]
        {
            ("Commande reçue", OrderStatus.Pending),
            ("Confirmée par la boutique", OrderStatus.Confirmed),
            ("En préparation", OrderStatus.Preparing),
            ("Prête pour la livraison", OrderStatus.ReadyToShip),
            ("En livraison", OrderStatus.OutForDelivery),
            ("Livrée", OrderStatus.Delivered),
        };

        var currentIndex = Array.FindIndex(steps, st => st.Target == order.Status);
        var deliveredAt = order.Status == OrderStatus.Delivered ? order.UpdatedAtUtc : (DateTime?)null;
        for (var i = 0; i < steps.Length; i++)
        {
            var hist = order.StatusHistory
                .Where(h => h.NewStatus == steps[i].Target)
                .OrderBy(h => h.ChangedAtUtc)
                .Select(h => (DateTime?)h.ChangedAtUtc)
                .FirstOrDefault();
            if (hist is null && steps[i].Target == OrderStatus.Delivered) hist = deliveredAt;
            int state;
            if (vm.IsCancelled || vm.IsReturned)
                state = i == 0 ? 1 : 0;
            else
                state = i < currentIndex ? 1 : (i == currentIndex ? (currentIndex >= steps.Length - 1 ? 1 : 2) : 0);
            vm.Timeline.Add(new TrackingStep { Label = steps[i].Label, At = hist, State = state });
        }

        return View(vm);
    }

    private static string NormalizePhone(string raw)
    {
        var digits = new string((raw ?? string.Empty).Where(char.IsDigit).ToArray());
        // Comparaison sur les 9 derniers chiffres (numéros nationaux CD)
        return digits.Length > 9 ? digits[^9..] : digits;
    }
}
