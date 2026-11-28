using Adhicom.Domain.Common;

namespace Adhicom.Domain.Marketing;

public enum CouponType
{
    Percent = 0,   // Pourcentage du sous-total (Value = 1..100)
    Fixed = 1      // Montant fixe en devise boutique
}

/// <summary>
/// Coupon de réduction d'une boutique. Le code est unique par boutique (insensible à la casse,
/// stocké en majuscules). Les limites sont vérifiées côté serveur à la commande ;
/// le compteur d'usages est incrémenté atomiquement au placement de la commande.
/// </summary>
public class Coupon : TenantEntity
{
    /// <summary>Code public, ex. "BIENVENUE10". Unique par boutique, stocké en majuscules.</summary>
    public required string Code { get; set; }
    public string? Description { get; set; }
    public CouponType Type { get; set; } = CouponType.Percent;
    public decimal Value { get; set; }
    public decimal? MinSubtotal { get; set; }
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    /// <summary>Nombre maximal d'utilisations (null = illimité).</summary>
    public int? MaxUses { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; } = true;
}
