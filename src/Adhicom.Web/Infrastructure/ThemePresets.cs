namespace Adhicom.Web.Infrastructure;

/// <summary>
/// Préréglages de thème « pro » inspirés des grandes plateformes :
/// chaque préréglage définit couleur primaire, couleur secondaire et police.
/// Le ThemeKey est stocké sur la boutique (colonne existante) — aucun changement de schéma.
/// </summary>
public sealed record ThemePreset(
    string Key,
    string Name,
    string Tagline,
    string BestFor,
    string PrimaryColor,
    string SecondaryColor,
    string FontFamily,
    string PreviewSurface);

public static class ThemePresets
{
    public static readonly IReadOnlyList<ThemePreset> All = new List<ThemePreset>
    {
        new("generaliste", "Essence",       "Équilibré et intemporel",        "Tous secteurs",            "#0E5A43", "#E3A008", "system", "#F4F9F6"),
        new("mode",        "Éditorial",     "Épuré, typographies affirmées",  "Mode, prêt-à-porter",      "#1B1B1F", "#C9A227", "serif",  "#F7F5F2"),
        new("tech",        "Circuit",       "Précis et orienté produit",      "High-tech, électronique",  "#0F172A", "#2563EB", "system", "#F2F5FA"),
        new("beaute",      "Pétale",        "Doux, chaleureux et soigné",     "Beauté, cosmétiques",      "#6D2B3F", "#E5A9B8", "rounded","#FBF4F6"),
        new("epicerie",    "Marché",        "Généreux et vivant",             "Alimentation, épicerie",   "#166534", "#F59E0B", "rounded","#F6FAF0"),
        new("noir",        "Noir Absolu",   "Premium et dramatique",          "Bijouterie, luxe, sneakers","#17181C", "#E3A008", "serif",  "#F4F3F1"),
    };

    public static ThemePreset? Find(string? key) =>
        All.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
}
