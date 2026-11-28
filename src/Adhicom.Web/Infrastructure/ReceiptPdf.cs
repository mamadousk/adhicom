using Adhicom.Domain.Orders;
using Adhicom.Domain.Stores;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Adhicom.Web.Infrastructure;

/// <summary>Reçu PDF A5 (QuestPDF, licence Community). Généré à la demande depuis la page de confirmation.</summary>
public static class ReceiptPdf
{
    private static bool _licenseRegistered;

    public static byte[] Generate(Store store, StoreSettings? settings, Order order)
    {
        if (!_licenseRegistered)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            _licenseRegistered = true;
        }

        var currency = string.IsNullOrWhiteSpace(order.Currency) ? (settings?.Currency ?? "USD") : order.Currency;
        var money = (decimal v) => $"{v:N2} {currency}";

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(20);
                page.DefaultTextStyle(x => x.FontSize(8.5f).FontColor(Colors.Grey.Darken4));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text(store.Name).FontSize(15).SemiBold().FontColor(Colors.Green.Darken4);
                        col.Item().Text("ADHICOM").FontSize(6.5f).FontColor(Colors.Grey.Medium).LetterSpacing(0.6f);
                        if (!string.IsNullOrWhiteSpace(store.Address) || !string.IsNullOrWhiteSpace(store.City))
                            col.Item().Text($"{store.Address}{(store.City is null ? "" : $", {store.City}")}").FontSize(7.5f);
                        if (!string.IsNullOrWhiteSpace(settings?.ContactPhone))
                            col.Item().Text($"Tél : {settings.ContactPhone}").FontSize(7.5f);
                    });
                    row.ConstantItem(110).Column(col =>
                    {
                        col.Item().Text("REÇU").FontSize(13).SemiBold().AlignRight();
                        col.Item().Text(order.OrderNumber).FontSize(7.5f).AlignRight().FontColor(Colors.Grey.Darken2);
                        col.Item().Text(order.CreatedAtUtc.ToString("dd/MM/yyyy HH:mm 'UTC'")).FontSize(7f).AlignRight().FontColor(Colors.Grey.Medium);
                    });
                });

                page.Content().Column(col =>
                {
                    col.Spacing(8);
                    col.Item().PaddingVertical(2).LineHorizontal(0.7f).LineColor(Colors.Grey.Lighten2);
                    col.Item().Column(c =>
                    {
                        c.Item().Text("CLIENT").FontSize(6.5f).FontColor(Colors.Grey.Medium).LetterSpacing(0.5f);
                        c.Item().Text(order.CustomerName).SemiBold();
                        c.Item().Text($"Tél : {order.CustomerPhone}");
                        if (!string.IsNullOrWhiteSpace(order.CustomerCity) || !string.IsNullOrWhiteSpace(order.CustomerAddress))
                            c.Item().Text($"Livraison : {order.CustomerAddress}{(order.CustomerCity is null ? "" : $", {order.CustomerCity}")}");
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(4);   // Article
                            cols.RelativeColumn(1.2f);// Qté
                            cols.RelativeColumn(1.8f);// Prix
                            cols.RelativeColumn(1.8f);// Total
                        });
                        table.Header(header =>
                        {
                            foreach (var h in new[] { "ARTICLE", "QTÉ", "PRIX", "TOTAL" })
                                header.Cell().PaddingVertical(3).BorderBottom(0.7f).BorderColor(Colors.Green.Darken4)
                                    .Text(h).FontSize(6.5f).SemiBold().FontColor(Colors.Green.Darken4);
                        });
                        foreach (var item in order.Items)
                        {
                            var line = item.UnitPrice * item.Quantity;
                            table.Cell().PaddingVertical(3).BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten4).Text($"{item.ProductName}{(item.VariantName is null ? "" : $" — {item.VariantName}")}");
                            table.Cell().PaddingVertical(3).BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten4).Text(item.Quantity.ToString()).AlignCenter();
                            table.Cell().PaddingVertical(3).BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten4).Text(money(item.UnitPrice)).AlignRight();
                            table.Cell().PaddingVertical(3).BorderBottom(0.4f).BorderColor(Colors.Grey.Lighten4).Text(money(line)).AlignRight();
                        }
                    });

                    col.Item().AlignRight().Column(c =>
                    {
                        c.Item().Text($"Sous-total : {money(order.SubTotal)}");
                        if (order.DiscountTotal > 0)
                            c.Item().Text($"Remise{(string.IsNullOrWhiteSpace(order.CouponCode) ? "" : $" ({order.CouponCode})")} : −{money(order.DiscountTotal)}").FontColor(Colors.Green.Darken4);
                        if (order.ShippingFee > 0)
                            c.Item().Text($"Livraison : {money(order.ShippingFee)}");
                        c.Item().Text($"TOTAL : {money(order.Total)}").FontSize(11).SemiBold().FontColor(Colors.Green.Darken4);
                        c.Item().Text($"Paiement : {order.PaymentMethod}").FontSize(7f).FontColor(Colors.Grey.Medium);
                    });

                    col.Item().PaddingVertical(4).LineHorizontal(0.4f).LineColor(Colors.Grey.Lighten2);
                    col.Item().Text("Merci pour votre confiance !").FontSize(8.5f).Italic().AlignCenter();
                });

                page.Footer().AlignCenter().Text("Propulsée par Adhicom — la plateforme des boutiques en ligne du Congo · adhicom.com").FontSize(6.5f).FontColor(Colors.Grey.Medium);
            });
        });

        return doc.GeneratePdf();
    }
}
