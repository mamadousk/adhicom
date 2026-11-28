using Adhicom.Application.Common;
using Adhicom.Application.Notifications;
using Adhicom.Application.Stores;
using Adhicom.Application.Subscriptions;
using Adhicom.Domain.Stores;
using Adhicom.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Areas.App.Controllers;

/// <summary>Équipe boutique : membres (owner / manager / staff), invitations par e-mail à token unique, limite de sièges du plan.</summary>
public class TeamController : MerchantControllerBase
{
    private readonly Adhicom.Infrastructure.Persistence.AdhicomDbContext _db;
    private readonly IEmailSender _email;

    public TeamController(Adhicom.Infrastructure.Persistence.AdhicomDbContext db, IEmailSender email,
        IStoreService storeService, ITenantContext tenant, ICurrentUser currentUser, INotificationService notifications, ISubscriptionLimitService limits)
        : base(storeService, tenant, currentUser, notifications, limits)
        => (_db, _email) = (db, email);

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (RequireOwner("La gestion d'équipe est réservée au propriétaire de la boutique.") is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");

        var plan = await Limits.GetEffectivePlanAsync(CurrentStore.OwnerId, ct);
        var members = await _db.StoreMembers.Where(m => m.StoreId == CurrentStore.Id).ToListAsync(ct);
        var memberIds = members.Select(m => m.UserId).ToList();
        var userIds = memberIds.Select(id => id.ToString()).ToList();
        var users = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        var pending = await _db.StoreInvitations.Where(i => i.StoreId == CurrentStore.Id && i.AcceptedAtUtc == null && i.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(i => i.CreatedAtUtc).ToListAsync(ct);

        var vm = new TeamViewModel
        {
            PlanName = plan.Name,
            MaxSeats = plan.MaxUsers,
            SeatsUsed = members.Count + pending.Count,
            Members = members.Select(m =>
            {
                var u = users.FirstOrDefault(x => x.Id == m.UserId.ToString());
                return new TeamMemberDto { MemberId = m.Id, UserId = m.UserId.ToString(), Role = m.Role, Name = u?.FullName ?? "(compte supprimé)", Email = u?.Email ?? "—", CreatedAtUtc = m.CreatedAtUtc };
            }).OrderByDescending(m => m.Role == "owner").ThenBy(m => m.Name).ToList(),
            Invitations = pending.Select(i => new TeamInvitationDto { Id = i.Id, Email = i.Email, Role = i.Role, ExpiresAtUtc = i.ExpiresAtUtc, AcceptUrl = $"{Request.Scheme}://{Request.Host}/app/team/accept/{i.Token}" }).ToList()
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(string email, string role = "staff", CancellationToken ct = default)
    {
        if (RequireOwner("La gestion d'équipe est réservée au propriétaire de la boutique.") is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");

        var normalized = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.Length < 5 || !normalized.Contains('@'))
        {
            TempData["Toast"] = "Adresse e-mail invalide.";
            TempData["ToastType"] = "error";
            return Redirect("/app/team");
        }
        role = role == "manager" ? "manager" : "staff";

        var plan = await Limits.GetEffectivePlanAsync(CurrentStore.OwnerId, ct);
        var seatsUsed = await _db.StoreMembers.CountAsync(m => m.StoreId == CurrentStore.Id, ct)
                      + await _db.StoreInvitations.CountAsync(i => i.StoreId == CurrentStore.Id && i.AcceptedAtUtc == null && i.ExpiresAtUtc > DateTime.UtcNow, ct);
        if (seatsUsed >= plan.MaxUsers)
        {
            TempData["Toast"] = $"Sièges épuisés : le plan « {plan.Name} » autorise {plan.MaxUsers} utilisateur(s). Passez à une formule supérieure pour agrandir l'équipe.";
            TempData["ToastType"] = "error";
            return Redirect("/app/team");
        }

        var alreadyMember = await _db.Users.AsNoTracking()
            .Where(u => u.Email != null && u.Email.ToLower() == normalized)
            .Select(u => u.Id)
            .ToListAsync(ct);
        var memberIds = alreadyMember.Select(id => Guid.Parse(id)).ToList();
        if (memberIds.Count > 0 && await _db.StoreMembers.AnyAsync(m => m.StoreId == CurrentStore.Id && memberIds.Contains(m.UserId), ct))
        {
            TempData["Toast"] = "Cette personne est déjà membre de la boutique.";
            TempData["ToastType"] = "error";
            return Redirect("/app/team");
        }

        // Remplacer une éventuelle invitation pendante pour ce même e-mail
        var old = await _db.StoreInvitations.Where(i => i.StoreId == CurrentStore.Id && i.Email == normalized && i.AcceptedAtUtc == null).ToListAsync(ct);
        if (old.Count > 0) _db.StoreInvitations.RemoveRange(old);

        var token = Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant() + Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant()[..8];
        var invitation = new StoreInvitation
        {
            StoreId = CurrentStore.Id,
            Email = normalized,
            Role = role,
            Token = token,
            InvitedByUserId = CurrentUserId,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(7)
        };
        _db.StoreInvitations.Add(invitation);
        await _db.SaveChangesAsync(ct);

        var link = $"{Request.Scheme}://{Request.Host}/app/team/accept/{token}";
        try
        {
            await _email.SendAsync(normalized, $"Invitation à rejoindre « {CurrentStore.Name} » sur Adhicom",
                $"Bonjour,\n\n{CurrentStore.Name} vous invite à rejoindre son équipe boutique sur Adhicom (rôle : {(role == "manager" ? "Manager" : "Staff")}).\n\nOuvrez ce lien pour accepter (valable 7 jours) :\n{link}\n\nSi vous n'avez pas encore de compte Adhicom, créez-en un avec cette adresse e-mail puis rouvrez le lien.\n\n— L'équipe Adhicom", ct);
        }
        catch (Exception) { /* e-mail non délivré : le lien reste copiable depuis /app/team */ }

        TempData["Toast"] = $"Invitation envoyée à {normalized}. Lien valable 7 jours.";
        return Redirect("/app/team");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        if (RequireOwner("La gestion d'équipe est réservée au propriétaire de la boutique.") is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var invitation = await _db.StoreInvitations.FirstOrDefaultAsync(i => i.StoreId == CurrentStore.Id && i.Id == id, ct);
        if (invitation is null) return NotFound();
        _db.StoreInvitations.Remove(invitation);
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = $"Invitation à {invitation.Email} révoquée.";
        return Redirect("/app/team");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(Guid memberId, string role, CancellationToken ct)
    {
        if (RequireOwner("La gestion d'équipe est réservée au propriétaire de la boutique.") is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        role = role == "manager" ? "manager" : "staff";

        var member = await _db.StoreMembers.FirstOrDefaultAsync(m => m.StoreId == CurrentStore.Id && m.Id == memberId, ct);
        if (member is null) return NotFound();
        if (member.Role == "owner") { TempData["Toast"] = "Le rôle du propriétaire ne peut pas être modifié."; TempData["ToastType"] = "error"; return Redirect("/app/team"); }
        if (member.UserId == CurrentUserId) { TempData["Toast"] = "Vous ne pouvez pas modifier votre propre rôle."; TempData["ToastType"] = "error"; return Redirect("/app/team"); }
        member.Role = role;
        member.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = "Rôle mis à jour.";
        return Redirect("/app/team");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(Guid memberId, CancellationToken ct)
    {
        if (RequireOwner("La gestion d'équipe est réservée au propriétaire de la boutique.") is { } forbidden) return forbidden;
        if (CurrentStore is null) return Redirect("/app/stores/create");
        var member = await _db.StoreMembers.FirstOrDefaultAsync(m => m.StoreId == CurrentStore.Id && m.Id == memberId, ct);
        if (member is null) return NotFound();
        if (member.Role == "owner") { TempData["Toast"] = "Le propriétaire ne peut pas être retiré."; TempData["ToastType"] = "error"; return Redirect("/app/team"); }
        if (member.UserId == CurrentUserId) { TempData["Toast"] = "Vous ne pouvez pas vous retirer vous-même."; TempData["ToastType"] = "error"; return Redirect("/app/team"); }
        _db.StoreMembers.Remove(member);
        await _db.SaveChangesAsync(ct);
        TempData["Toast"] = "Membre retiré de la boutique.";
        return Redirect("/app/team");
    }

    // ===================== Acceptation (invité) =====================
    [HttpGet("/app/team/accept/{token}")]
    public async Task<IActionResult> Accept(string token, CancellationToken ct)
    {
        var invitation = await FindInvitationAsync(token, ct);
        if (invitation is null) return View("AcceptError", "invitation introuvable, déjà utilisée ou expirée");

        var user = await GetCurrentUserAsync();
        if (user is null) return Redirect($"/account/login?returnUrl=/app/team/accept/{token}");
        if (!string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
            return View("AcceptError", $"cette invitation est destinée à {invitation.Email}. Déconnectez-vous puis connectez-vous avec le bon compte.");

        using (Tenant.BypassScope())
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var exists = await _db.StoreMembers.AnyAsync(m => m.StoreId == invitation.StoreId && m.UserId == Guid.Parse(user.Id), ct);
            if (!exists)
                _db.StoreMembers.Add(new StoreMember { StoreId = invitation.StoreId, UserId = Guid.Parse(user.Id), Role = invitation.Role });
            invitation.AcceptedAtUtc = DateTime.UtcNow;
            invitation.AcceptedByUserId = Guid.Parse(user.Id);
            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        Response.Cookies.Append("adhicom_active_store", invitation.StoreId.ToString(), new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, Expires = DateTimeOffset.UtcNow.AddMonths(3), Secure = Request.IsHttps });
        TempData["Toast"] = "Bienvenue dans l'équipe ! Vous avez été ajouté·e comme " + (invitation.Role == "manager" ? "manager" : "staff") + ".";
        return Redirect("/app");
    }

    private async Task<StoreInvitation?> FindInvitationAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length is < 16 or > 80) return null;
        using (Tenant.BypassScope())
            return await _db.StoreInvitations.FirstOrDefaultAsync(i => i.Token == token && i.AcceptedAtUtc == null && i.ExpiresAtUtc > DateTime.UtcNow, ct);
    }

    private async Task<ApplicationUser?> GetCurrentUserAsync()
    {
        var userManager = HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
        return await userManager.GetUserAsync(User);
    }
}

public class TeamViewModel
{
    public string PlanName { get; set; } = "";
    public int MaxSeats { get; set; }
    public int SeatsUsed { get; set; }
    public List<TeamMemberDto> Members { get; set; } = new();
    public List<TeamInvitationDto> Invitations { get; set; } = new();
}

public class TeamMemberDto { public Guid MemberId { get; set; } public string UserId { get; set; } = ""; public string Role { get; set; } = "staff"; public string Name { get; set; } = ""; public string Email { get; set; } = ""; public DateTime CreatedAtUtc { get; set; } }
public class TeamInvitationDto { public Guid Id { get; set; } public string Email { get; set; } = ""; public string Role { get; set; } = "staff"; public DateTime ExpiresAtUtc { get; set; } public string AcceptUrl { get; set; } = ""; }
