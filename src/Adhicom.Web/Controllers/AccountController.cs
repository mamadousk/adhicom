using System.Security.Claims;
using Adhicom.Application.Notifications;
using Adhicom.Domain.Common;
using Adhicom.Infrastructure.Identity;
using Adhicom.Application.Common;
using Adhicom.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Adhicom.Web.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailSender _email;
    private readonly INotificationService _notifications;
    private readonly ILogger<AccountController> _logger;
    private readonly IWebHostEnvironment _env;

    public AccountController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager,
        IEmailSender email, INotificationService notifications, ILogger<AccountController> logger, IWebHostEnvironment env)
        => (_userManager, _signInManager, _email, _notifications, _logger, _env) = (userManager, signInManager, email, notifications, logger, env);

    [HttpGet("/account/login")]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginViewModel());
    }

    [HttpPost("/account/login")]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-forms")]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user is not null && !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Ce compte est désactivé. Contactez le support Adhicom.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.RequiresTwoFactor)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return RedirectToAction(nameof(LoginWith2fa), new { returnUrl });
        }
        if (result.Succeeded)
        {
            _logger.LogInformation("Connexion réussie pour {Email}", model.Email);
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            if (user is not null && await _userManager.IsInRoleAsync(user, AppRoles.SuperAdmin)) return Redirect("/admin");
            return Redirect("/app");
        }
        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Compte verrouillé suite à trop de tentatives. Réessayez dans 10 minutes.");
            return View(model);
        }

        ModelState.AddModelError(string.Empty, "Identifiants invalides.");
        return View(model);
    }

    [HttpGet("/account/register")]
    public IActionResult Register(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new RegisterViewModel());
    }

    [HttpPost("/account/register")]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-forms")]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        if (!ModelState.IsValid) return View(model);

        var existing = await _userManager.FindByEmailAsync(model.Email);
        if (existing is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "Cette adresse e-mail est déjà utilisée.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        if (!await _userManager.IsInRoleAsync(user, AppRoles.Merchant))
            await _userManager.AddToRoleAsync(user, AppRoles.Merchant);

        await _signInManager.SignInAsync(user, isPersistent: false);
        try
        {
            await _email.SendAsync(model.Email, "Bienvenue sur Adhicom 🎉",
                $"Bonjour {model.FirstName},\n\nBienvenue sur Adhicom !\n\nÉtape 1 : créez votre boutique sur https://adhicom.com/app/stores/create (sous-domaine gratuit {(model.Email.Split('@')[0])}.adhicom.com au choix).\nÉtape 2 : ajoutez vos produits et vos moyens de paiement (paiement à la livraison disponible dès le premier jour).\nÉtape 3 : partagez votre lien boutique et recevez vos premières commandes.\n\nBesoin d'aide ? support@adhicom.com\n\n— L'équipe Adhicom (Adhil & Co)");
        }
        catch (Exception ex) { _logger.LogWarning(ex, "E-mail de bienvenue non envoyé à {Email}", model.Email); }

        await _notifications.NotifyAsync(Guid.Parse(user.Id), null, "welcome", "Bienvenue sur Adhicom 🎉",
            "Votre compte est créé. Créez maintenant votre boutique en quelques minutes.", "/app/stores/create");

        _logger.LogInformation("Nouvelle inscription : {Email}", model.Email);
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return Redirect("/app/stores/create");
    }

    [HttpPost("/account/logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return Redirect("/");
    }

    [HttpGet("/account/forgot-password")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost("/account/forgot-password")]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-forms")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        // Réponse identique dans tous les cas : ne pas divulguer l'existence d'un compte
        if (user is not null)
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link = Url.Action(nameof(ResetPassword), "Account", new { email = model.Email, token }, Request.Scheme);
            await _email.SendAsync(model.Email, "Réinitialisation du mot de passe — Adhicom",
                $"Bonjour,\n\nPour réinitialiser votre mot de passe, ouvrez le lien suivant :\n{link}\n\nSi vous n'êtes pas à l'origine de cette demande, ignorez cet e-mail.");
            if (_env.IsDevelopment()) ViewData["DevResetLink"] = link; // commodité locale uniquement
        }

        ViewData["Submitted"] = true;
        return View(model);
    }

    [HttpGet("/account/reset-password")]
    public IActionResult ResetPassword(string email, string token)
        => View(new ResetPasswordViewModel { Email = email, Token = token });

    [HttpPost("/account/reset-password")]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-forms")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user is null) return View("ResetPasswordConfirmation"); // ne pas divulguer

        var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
        if (result.Succeeded) return View("ResetPasswordConfirmation");

        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
        return View(model);
    }

    // ===================== 2FA (TOTP) =====================
    [HttpGet("/account/login-2fa")]
    public IActionResult LoginWith2fa(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new TwoFactorLoginViewModel());
    }

    [HttpPost("/account/login-2fa")]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-forms")]
    public async Task<IActionResult> LoginWith2fa(TwoFactorLoginViewModel model, string? returnUrl = null)
    {
        if (!ModelState.IsValid) return View(model);
        var code = (model.Code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
        var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(code, isPersistent: model.RememberMe, rememberClient: model.RememberMe);
        if (result.Succeeded)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
            return Redirect("/app");
        }
        if (result.IsLockedOut) { ModelState.AddModelError(string.Empty, "Compte verrouillé. Réessayez dans 10 minutes."); return View(model); }
        ModelState.AddModelError(nameof(model.Code), "Code invalide. Vérifiez votre application authenticator (heure du téléphone) puis réessayez.");
        return View(model);
    }

    // NB : [AllowAnonymous] est au niveau classe — on vérifie explicitement l'authentification ici
    [HttpGet("/account/twofactor")]
    public async Task<IActionResult> TwoFactor()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");

        ViewData["Enabled"] = user.TwoFactorEnabled;
        if (!user.TwoFactorEnabled)
        {
            var key = await _userManager.GetAuthenticatorKeyAsync(user);
            if (key is null) { await _userManager.ResetAuthenticatorKeyAsync(user); key = await _userManager.GetAuthenticatorKeyAsync(user); }
            ViewData["AuthenticatorKey"] = key;
            ViewData["AuthenticatorKeyFormatted"] = key is null ? "" : FormatAuthenticatorKey(key);
            ViewData["Otpauth"] = $"otpauth://totp/Adhicom:{Uri.EscapeDataString(user.Email ?? "user")}?secret={key}&issuer=Adhicom&digits=6&period=30";
        }
        if (TempData["RecoveryCodes"] is string packed && packed.Length > 0)
            ViewData["RecoveryCodes"] = packed.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return View();
    }

    [HttpPost("/account/twofactor/enable")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TwoFactorEnable(string code)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");
        var ok = await _userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider,
            (code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty));
        if (!ok)
        {
            TempData["Toast"] = "Code invalide — synchronisez l'heure de votre téléphone et réessayez.";
            TempData["ToastType"] = "error";
            return Redirect("/account/twofactor");
        }
        await _userManager.SetTwoFactorEnabledAsync(user, true);
        var codes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        if (codes is not null) TempData["RecoveryCodes"] = string.Join('\n', codes);
        TempData["Toast"] = "Double authentification activée 🎉";
        return Redirect("/account/twofactor");
    }

    [HttpPost("/account/twofactor/disable")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TwoFactorDisable(string code)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");
        var ok = await _userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider,
            (code ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty));
        if (!ok)
        {
            TempData["Toast"] = "Code invalide — la 2FA reste active.";
            TempData["ToastType"] = "error";
            return Redirect("/account/twofactor");
        }
        await _userManager.SetTwoFactorEnabledAsync(user, false);
        await _userManager.ResetAuthenticatorKeyAsync(user);
        TempData["Toast"] = "Double authentification désactivée.";
        return Redirect("/account/twofactor");
    }

    [HttpPost("/account/twofactor/recovery-codes")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TwoFactorRecoveryCodes()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");
        var codes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        if (codes is not null) TempData["RecoveryCodes"] = string.Join('\n', codes);
        return Redirect("/account/twofactor");
    }

    private static string FormatAuthenticatorKey(string key) =>
        string.Join(' ', Enumerable.Range(0, (key.Length + 3) / 4).Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4))));

    // ===================== RGPD — « Mes données » =====================
    [HttpGet("/account/my-data")]
    public async Task<IActionResult> MyData()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");
        ViewData["StoresOwned"] = await CountOwnedStoresAsync(user);
        return View(user);
    }

    [HttpPost("/account/my-data/export")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MyDataExport()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");

        var stores = await ListOwnedStoresAsync(user);
        var roles = await _userManager.GetRolesAsync(user);
        var payload = new
        {
            exportDateUtc = DateTime.UtcNow,
            compte = new { user.FirstName, user.LastName, user.Email, user.UserName, user.PhoneNumber, user.CreatedAtUtc, user.EmailConfirmed, roles },
            boutiques = stores.Select(st => new { st.Name, st.Slug, st.Status, st.CreatedAtUtc }),
            note = "Les commandes de vos boutiques sont conservées au titre des obligations comptables (montants, dates, statuts) ; les coordonnées des acheteurs peuvent être anonymisées depuis l'espace Clients."
        };
        var bytes = System.Text.Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(payload, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        return File(bytes, "application/json", $"adhicom-mes-donnees-{DateTime.UtcNow:yyyyMMdd}.json");
    }

    [HttpPost("/account/my-data/anonymize")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MyDataAnonymize()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Redirect("/account/login");

        // 1) PII du compte effacée (adresse de livraison/facturation future impossible)
        var anonEmail = $"deleted-{user.Id}@anon.invalid";
        user.FirstName = "Compte";
        user.LastName = "supprimé";
        user.Email = anonEmail;
        user.UserName = anonEmail;
        user.NormalizedEmail = anonEmail.ToUpperInvariant();
        user.NormalizedUserName = anonEmail.ToUpperInvariant();
        user.PhoneNumber = null;
        user.IsActive = false;
        user.UpdatedAtUtc = DateTime.UtcNow;
        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);

        // 2) Boutiques possédés : fermées (les commandes historiques sont conservées)
        var db = HttpContext.RequestServices.GetRequiredService<Adhicom.Infrastructure.Persistence.AdhicomDbContext>();
        var stores = await db.Stores.Where(st => st.OwnerId == Guid.Parse(user.Id)).ToListAsync();
        foreach (var st in stores) st.Status = Adhicom.Domain.Common.StoreStatus.Closed;
        await db.SaveChangesAsync();

        await _signInManager.SignOutAsync();
        _logger.LogInformation("Compte {UserId} anonymisé (RGPD)", user.Id);
        return View("MyDataDeleted");
    }

    private async Task<int> CountOwnedStoresAsync(ApplicationUser user)
    {
        var db = HttpContext.RequestServices.GetRequiredService<Adhicom.Infrastructure.Persistence.AdhicomDbContext>();
        return await db.Stores.CountAsync(st => st.OwnerId == Guid.Parse(user.Id));
    }

    private async Task<List<Adhicom.Domain.Stores.Store>> ListOwnedStoresAsync(ApplicationUser user)
    {
        var db = HttpContext.RequestServices.GetRequiredService<Adhicom.Infrastructure.Persistence.AdhicomDbContext>();
        return await db.Stores.AsNoTracking().Where(st => st.OwnerId == Guid.Parse(user.Id)).ToListAsync();
    }

    [HttpGet("/account/access-denied")]
    public IActionResult AccessDenied() => View();
}

