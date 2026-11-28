using Adhicom.Domain.Common;

namespace Adhicom.Domain.Catalog;

public enum ReviewStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

/// <summary>
/// Avis client publié sur la boutique d'une boutique (produit). Modéré par le commerçant :
/// les avis en attente ne sont jamais affichés publiquement.
/// </summary>
public class ProductReview : TenantEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public required string CustomerName { get; set; }
    /// <summary>Note de 1 à 5.</summary>
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
