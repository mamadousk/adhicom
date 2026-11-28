using Adhicom.Application.Common;
using Adhicom.Application.Notifications;
using Adhicom.Application.Stores;
using Adhicom.Application.Subscriptions;
using Adhicom.Domain.Common;
using Adhicom.Domain.Stores;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Adhicom.Web.Areas.App.Controllers;

/// <summary>
/// Base de l'espace commerçant. À chaque requête, détermine la boutique active
/// STRICTEMENT à partir des appartenances (StoreMembers) de l'utilisateur authentifié —
/// jamais à partir d'un paramètre d'URL ou de formulaire — et positionne le tenant EF Core.
/// </summary>
[Area("App")]
[Authorize(Roles = AppRoles.Merchant + "," + AppRoles.SuperAdmin)]
public abstract class MerchantControllerBase : Controller
{
    protected IStoreService StoreService { get; }
    protected ITenantContext Tenant { get; }
    protected ICurrentUser CurrentUserCtx { get; }
    protected INotificationService Notifications { get; }
    protected ISubscriptionLimitService Limits { get; }

    protected Store? CurrentStore { get; private set; }
    /// <summary>Rôle de l'utilisateur courant dans la boutique active : « owner », « manager », « staff » (null si aucune boutique).</summary>
    protected string? CurrentRole { get; private set; }
    protected bool IsOwner => CurrentRole == "owner";
    protected bool CanManage => CurrentRole is "owner" or "manager"; // tout sauf abonnement et gestion d'équipe
    protected Guid CurrentUserId => CurrentUserCtx.UserId!.Value;

    protected IActionResult? RequireCanManage(string message = "Action réservée au propriétaire et aux managers.")
        => CanManage ? null : Forbidden(message);

    protected IActionResult? RequireOwner(string message = "Action réservée au propriétaire de la boutique.")
        => IsOwner ? null : Forbidden(message);

    private IActionResult Forbidden(string message)
    {
        TempData["Toast"] = message;
        TempData["ToastType"] = "error";
        return Redirect("/app");
    }

    protected MerchantControllerBase(IStoreService storeService, ITenantContext tenant, ICurrentUser currentUser, INotificationService notifications, ISubscriptionLimitService limits)
        => (StoreService, Tenant, CurrentUserCtx, Notifications, Limits) = (storeService, tenant, currentUser, notifications, limits);

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var userId = CurrentUserCtx.UserId;
        if (userId is null)
        {
            context.Result = RedirectToAction("Login", "Account", new { area = "" });
            return;
        }

        var myStores = await StoreService.ListMyStoresAsync(userId.Value);

        // Boutique active : cookie positionné via /app/stores/select et RE-VÉRIFIÉ à chaque requête
        var activeId = Request.Cookies.TryGetValue("adhicom_active_store", out var raw) && Guid.TryParse(raw, out var parsed) ? parsed : (Guid?)null;
        CurrentStore = activeId is { } active && myStores.Any(s => s.Id == active)
            ? myStores.First(s => s.Id == active)
            : myStores.FirstOrDefault();

        // Rôle dans la boutique active (autorisation fine)
        CurrentRole = CurrentStore is null ? null : await StoreService.GetMemberRoleAsync(userId.Value, CurrentStore.Id);

        // Le tenant est LE SEUL filtre appliqué aux requêtes de boutique
        Tenant.SetStore(CurrentStore?.Id, bypass: CurrentStore is null);

        ViewData["CurrentStore"] = CurrentStore;
        ViewData["CurrentRole"] = CurrentRole;
        ViewData["MyStores"] = myStores;
        ViewData["UnreadNotifications"] = await Notifications.GetUnreadCountAsync(userId.Value);

        await next();
    }
}
