using System.Globalization;
using Adhicom.Domain.Common;
using Adhicom.Domain.Administration;

namespace Adhicom.Web.Infrastructure;

/// <summary>Aides de présentation (vues) : devises et libellés du domaine en français.</summary>
public static class Ui
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static string Money(decimal amount, string? currency = "USD")
    {
        var symbol = currency switch
        {
            "USD" => "$",
            "CDF" => "FC",
            "XAF" or "XOF" => "FCFA",
            _ => currency ?? "USD"
        };
        return $"{amount.ToString("N2", Fr)} {symbol}";
    }

    public static string StoreStatus(StoreStatus s) => s switch
    {
        Adhicom.Domain.Common.StoreStatus.Draft => "Brouillon",
        Adhicom.Domain.Common.StoreStatus.PendingValidation => "En attente de validation",
        Adhicom.Domain.Common.StoreStatus.Active => "Active",
        Adhicom.Domain.Common.StoreStatus.Suspended => "Suspendue",
        Adhicom.Domain.Common.StoreStatus.Disabled => "Désactivée",
        Adhicom.Domain.Common.StoreStatus.Closed => "Fermée",
        _ => s.ToString()
    };

    public static string ProductStatus(ProductStatus s) => s switch
    {
        Adhicom.Domain.Common.ProductStatus.Draft => "Brouillon",
        Adhicom.Domain.Common.ProductStatus.Active => "Publié",
        Adhicom.Domain.Common.ProductStatus.Archived => "Archivé",
        _ => s.ToString()
    };

    public static string OrderStatus(OrderStatus s) => s switch
    {
        Adhicom.Domain.Common.OrderStatus.Pending => "En attente",
        Adhicom.Domain.Common.OrderStatus.Confirmed => "Confirmée",
        Adhicom.Domain.Common.OrderStatus.Preparing => "En préparation",
        Adhicom.Domain.Common.OrderStatus.ReadyToShip => "Prête à être expédiée",
        Adhicom.Domain.Common.OrderStatus.OutForDelivery => "En livraison",
        Adhicom.Domain.Common.OrderStatus.Delivered => "Livrée",
        Adhicom.Domain.Common.OrderStatus.Cancelled => "Annulée",
        Adhicom.Domain.Common.OrderStatus.Refused => "Refusée",
        Adhicom.Domain.Common.OrderStatus.Returned => "Retournée",
        _ => s.ToString()
    };

    public static string PaymentStatus(PaymentStatus s) => s switch
    {
        Adhicom.Domain.Common.PaymentStatus.Unpaid => "Non encaissé",
        Adhicom.Domain.Common.PaymentStatus.Pending => "En attente",
        Adhicom.Domain.Common.PaymentStatus.Paid => "Payée",
        Adhicom.Domain.Common.PaymentStatus.Failed => "Échoué",
        Adhicom.Domain.Common.PaymentStatus.Refunded => "Remboursé",
        Adhicom.Domain.Common.PaymentStatus.ToBeConfirmed => "À confirmer",
        _ => s.ToString()
    };

    public static string PaymentMethod(string method) => method switch
    {
        PaymentMethods.CashOnDelivery => "Paiement à la livraison",
        PaymentMethods.Manual => "Paiement manuel",
        PaymentMethods.MobileMoney => "Mobile Money",
        PaymentMethods.Card => "Carte bancaire",
        PaymentMethods.BankTransfer => "Virement bancaire",
        _ => method
    };

    public static string SubscriptionStatus(SubscriptionStatus s) => s switch
    {
        Adhicom.Domain.Common.SubscriptionStatus.Active => "Active",
        Adhicom.Domain.Common.SubscriptionStatus.Grace => "Période de grâce",
        Adhicom.Domain.Common.SubscriptionStatus.PastDue => "Impayée (limitée)",
        Adhicom.Domain.Common.SubscriptionStatus.Cancelled => "Annulée",
        Adhicom.Domain.Common.SubscriptionStatus.Expired => "Expirée",
        _ => s.ToString()
    };

    public static string TicketStatus(TicketStatus s) => s switch
    {
        Adhicom.Domain.Common.TicketStatus.Open => "Ouvert",
        Adhicom.Domain.Common.TicketStatus.InProgress => "En cours",
        Adhicom.Domain.Common.TicketStatus.Resolved => "Résolu",
        Adhicom.Domain.Common.TicketStatus.Closed => "Fermé",
        _ => s.ToString()
    };

    public static string ReportStatus(ReportStatus s) => s switch
    {
        Adhicom.Domain.Common.ReportStatus.New => "Nouveau",
        Adhicom.Domain.Common.ReportStatus.Reviewing => "En cours",
        Adhicom.Domain.Common.ReportStatus.Actioned => "Traité",
        Adhicom.Domain.Common.ReportStatus.Dismissed => "Classé sans suite",
        _ => s.ToString()
    };

    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1
            ? parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant()
            : (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }
}
