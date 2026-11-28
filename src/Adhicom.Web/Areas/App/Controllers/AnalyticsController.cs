using System.Text;
using Adhicom.Application.Notifications;
using Adhicom.Application.Stores;
using Adhicom.Application.Subscriptions;
using Adhicom.Application.Common;
using Adhicom.Application.Stats;
using Adhicom.Domain.Orders;
using Adhicom.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Areas.App.Controllers;

/// <summary>Analytique vendeur : synthèse des ventes encaissées sur une période + export CSV (plans payants).</summary>
public class AnalyticsController : MerchantControllerBase
{
    private readonly Adhicom.Infrastructure.Persistence.AdhicomDbContext _db;
    private readonly IStatsService _stats;

    public AnalyticsController(Adhicom.Infrastructure.Persistence.AdhicomDbContext db, IStatsService stats,
        IStoreService storeService, ITenantContext tenant, ICurrentUser currentUser, INotificationService notifications, ISubscriptionLimitService limits)
        : base(storeService, tenant, currentUser, notifications, limits)
        => (_db, _stats) = (db, stats);

    public async Task<IActionResult> Index(int days = 30, CancellationToken ct = default)
    {
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var plan = await Limits.GetEffectivePlanAsync(CurrentUserId, ct);
        var advanced = plan.AllowAdvancedAnalytics;
        var canExport = plan.AllowExports;

        days = days is 7 or 14 or 30 or 90 ? days : 30;
        if (!advanced && days > 14)
        {
            days = 14;
            TempData["Toast"] = "Les rapports 30 et 90 jours sont inclus dans le plan Pro. Rapport affiché sur 14 jours.";
            TempData["ToastType"] = "error";
        }

        var to = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = to.AddDays(-(days - 1));
        var rows = await _stats.GetSalesReportAsync(CurrentStore.Id, from, to, ct);

        var fromUtc = DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var items = await (from i in _db.OrderItems.AsNoTracking()
                           join o in _db.Orders.AsNoTracking() on i.OrderId equals o.Id
                           where i.StoreId == CurrentStore.Id && o.CreatedAtUtc >= fromUtc
                           select i).ToListAsync(ct);
        var top = items
            .GroupBy(i => i.ProductName)
            .Select(g => new { Name = g.Key, Qty = g.Sum(x => x.Quantity), Revenue = Math.Round(g.Sum(x => x.UnitPrice * x.Quantity), 2) })
            .OrderByDescending(x => x.Qty).Take(8).ToList();

        var paidOrders = rows.Sum(r => r.Orders) - rows.Sum(r => r.Cancelled);
        var settings = await _db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(x => x.StoreId == CurrentStore.Id, ct);
        var currency = settings?.Currency ?? "USD";
        var vm = new AnalyticsViewModel
        {
            Store = CurrentStore,
            Currency = currency,
            From = from,
            To = to,
            Days = days,
            AdvancedUnlocked = advanced,
            ExportUnlocked = canExport,
            PlanName = plan.Name,
            TotalOrders = rows.Sum(r => r.Orders),
            RevenueTotal = rows.Sum(r => r.Revenue),
            AverageOrderValue = rows.Sum(r => r.Revenue) > 0 && paidOrders > 0 ? Math.Round(rows.Sum(r => r.Revenue) / paidOrders, 2) : 0m,
            Delivered = rows.Sum(r => r.Delivered),
            Cancelled = rows.Sum(r => r.Cancelled),
            Rows = rows.ToList(),
            TopProducts = top.Select(t => new TopProductDto(t.Name, t.Qty, t.Revenue)).ToList()
        };
        return View(vm);
    }

    [HttpGet("/app/analytics/export")]
    public async Task<IActionResult> Export(int days = 30, CancellationToken ct = default)
    {
        if (CurrentStore is null) return Redirect("/app/stores/create");
        if (!await Limits.CanExportCustomersAsync(CurrentUserId, ct))
        {
            TempData["Toast"] = "L'export CSV des ventes est réservé aux plans Starter et supérieurs.";
            TempData["ToastType"] = "error";
            return Redirect("/app/analytics");
        }
        var to = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = to.AddDays(-(Math.Clamp(days, 1, 90) - 1));
        var rows = await _stats.GetSalesReportAsync(CurrentStore.Id, from, to, ct);

        var sb = new StringBuilder();
        sb.AppendLine("Date;Commandes;CA encaisse;Livrees;Annulees");
        foreach (var r in rows)
            sb.AppendLine(string.Join(';', r.Date.ToString("yyyy-MM-dd"), r.Orders, r.Revenue.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), r.Delivered, r.Cancelled));

        // BOM UTF-8 pour Excel
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(),
            "text/csv", $"ventes-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
    }
}
