using System.Text;
using Microsoft.AspNetCore.Html;

namespace Adhicom.Web.Infrastructure;

/// <summary>
/// Icônes SVG « monoline » (style Feather/Lucide) utilisées dans toute l'interface.
/// Remplace les emojis : rendent de la même façon sur tous les systèmes, pilotées par `currentColor`,
/// accessibles (aria-hidden) et nettes sur écran HiDPI.
/// Usage en vue : @Icons.Render("cart")  ou  @Icons.Render("truck", 22)
/// </summary>
public static class Icons
{
    private const int DefaultSize = 20;

    // Tracés (stroke) — cohérents entre eux : viewBox 24x24, stroke-width 2, round caps/joins.
    private static readonly Dictionary<string, string> Stroke = new(StringComparer.OrdinalIgnoreCase)
    {
        ["home"] = "<path d=\"M3 9.5 12 3l9 6.5V19a2 2 0 0 1-2 2h-4v-6h-6v6H5a2 2 0 0 1-2-2z\"/>",
        ["grid"] = "<rect x=\"3\" y=\"3\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"14\" y=\"3\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"3\" y=\"14\" width=\"7\" height=\"7\" rx=\"1.5\"/><rect x=\"14\" y=\"14\" width=\"7\" height=\"7\" rx=\"1.5\"/>",
        ["inbox"] = "<path d=\"M22 12h-6l-2 3h-4l-2-3H2\"/><path d=\"M5.5 5.1 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.5-6.9A2 2 0 0 0 16.7 4H7.3a2 2 0 0 0-1.8 1.1z\"/>",
        ["box"] = "<path d=\"M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z\"/><polyline points=\"3.5 7 12 12 20.5 7\"/><line x1=\"12\" y1=\"22\" x2=\"12\" y2=\"12\"/>",
        ["package"] = "<path d=\"M16.5 9.4 7.55 4.24\"/><path d=\"M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z\"/><polyline points=\"3.3 7 12 12 20.7 7\"/><line x1=\"12\" y1=\"22\" x2=\"12\" y2=\"12\"/>",
        ["tag"] = "<path d=\"M20.59 13.41 12 4.83A2 2 0 0 0 10.59 4H4v6.59a2 2 0 0 0 .59 1.41l8.58 8.59a2 2 0 0 0 2.83 0l4.59-4.59a2 2 0 0 0 0-2.82z\"/><line x1=\"7.5\" y1=\"7.5\" x2=\"7.51\" y2=\"7.51\"/>",
        ["users"] = "<path d=\"M17 21v-2a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4v2\"/><circle cx=\"10\" cy=\"7\" r=\"4\"/><path d=\"M23 21v-2a4 4 0 0 0-3-3.87\"/><path d=\"M16 3.13a4 4 0 0 1 0 7.75\"/>",
        ["user"] = "<circle cx=\"12\" cy=\"8\" r=\"4\"/><path d=\"M4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1\"/>",
        ["bar-chart"] = "<line x1=\"18\" y1=\"20\" x2=\"18\" y2=\"10\"/><line x1=\"12\" y1=\"20\" x2=\"12\" y2=\"4\"/><line x1=\"6\" y1=\"20\" x2=\"6\" y2=\"14\"/>",
        ["pie-chart"] = "<path d=\"M21.21 15.89A10 10 0 1 1 8 2.83\"/><path d=\"M22 2 12 12\"/>",
        ["truck"] = "<rect x=\"1.5\" y=\"4\" width=\"13\" height=\"13\" rx=\"1.5\"/><path d=\"M14.5 8h4l3.5 3.5V17h-7.5\"/><circle cx=\"6\" cy=\"18.5\" r=\"1.8\"/><circle cx=\"17.5\" cy=\"18.5\" r=\"1.8\"/>",
        ["credit-card"] = "<rect x=\"2\" y=\"5\" width=\"20\" height=\"14\" rx=\"2\"/><line x1=\"2\" y1=\"10\" x2=\"22\" y2=\"10\"/>",
        ["banknote"] = "<rect x=\"2\" y=\"6\" width=\"20\" height=\"12\" rx=\"2\"/><circle cx=\"12\" cy=\"12\" r=\"2.6\"/><circle cx=\"6\" cy=\"12\" r=\".6\" fill=\"currentColor\" stroke=\"none\"/><circle cx=\"18\" cy=\"12\" r=\".6\" fill=\"currentColor\" stroke=\"none\"/>",
        ["percent"] = "<line x1=\"19\" y1=\"5\" x2=\"5\" y2=\"19\"/><circle cx=\"7.5\" cy=\"7.5\" r=\"2.5\"/><circle cx=\"16.5\" cy=\"16.5\" r=\"2.5\"/>",
        ["star"] = "<polygon points=\"12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2\"/>",
        ["message"] = "<path d=\"M21 11.5a8.38 8.38 0 0 1-.9 3.8 8.5 8.5 0 0 1-7.6 6 8.38 8.38 0 0 1-3.8-.9L3 21l1.6-5.7a8.38 8.38 0 0 1-.9-3.8 8.5 8.5 0 0 1 6-7.6 8.38 8.38 0 0 1 3.8-.9h.5a8.48 8.48 0 0 1 8 8v.5z\"/>",
        ["mail"] = "<rect x=\"2\" y=\"4\" width=\"20\" height=\"16\" rx=\"2\"/><polyline points=\"22 6 12 13 2 6\"/>",
        ["bell"] = "<path d=\"M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9\"/><path d=\"M13.7 21a2 2 0 0 1-3.4 0\"/>",
        ["search"] = "<circle cx=\"11\" cy=\"11\" r=\"7\"/><line x1=\"21\" y1=\"21\" x2=\"16.3\" y2=\"16.3\"/>",
        ["cart"] = "<circle cx=\"9\" cy=\"21\" r=\"1.6\"/><circle cx=\"20\" cy=\"21\" r=\"1.6\"/><path d=\"M1 1h4l2.7 13.4a2 2 0 0 0 2 1.6h9.7a2 2 0 0 0 2-1.6L23 6H6\"/>",
        ["bag"] = "<path d=\"M6 2 3 6v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6l-3-4z\"/><line x1=\"3\" y1=\"6\" x2=\"21\" y2=\"6\"/><path d=\"M16 10a4 4 0 0 1-8 0\"/>",
        ["check"] = "<polyline points=\"20 6 9 17 4 10\"/>",
        ["check-circle"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><polyline points=\"8.5 12.5 11.5 15.5 15.5 9.5\"/>",
        ["x"] = "<line x1=\"18\" y1=\"6\" x2=\"6\" y2=\"18\"/><line x1=\"6\" y1=\"6\" x2=\"18\" y2=\"18\"/>",
        ["plus"] = "<line x1=\"12\" y1=\"5\" x2=\"12\" y2=\"19\"/><line x1=\"5\" y1=\"12\" x2=\"19\" y2=\"12\"/>",
        ["minus"] = "<line x1=\"5\" y1=\"12\" x2=\"19\" y2=\"12\"/>",
        ["chevron-down"] = "<polyline points=\"6 9 12 15 18 9\"/>",
        ["chevron-right"] = "<polyline points=\"9 18 15 12 9 6\"/>",
        ["arrow-right"] = "<line x1=\"5\" y1=\"12\" x2=\"19\" y2=\"12\"/><polyline points=\"12 5 19 12 12 19\"/>",
        ["arrow-up-right"] = "<line x1=\"7\" y1=\"17\" x2=\"17\" y2=\"7\"/><polyline points=\"7 7 17 7 17 17\"/>",
        ["external"] = "<path d=\"M18 13v6a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6\"/><polyline points=\"15 3 21 3 21 9\"/><line x1=\"10\" y1=\"14\" x2=\"21\" y2=\"3\"/>",
        ["settings"] = "<line x1=\"4\" y1=\"7\" x2=\"20\" y2=\"7\"/><circle cx=\"9\" cy=\"7\" r=\"2\"/><line x1=\"4\" y1=\"12\" x2=\"20\" y2=\"12\"/><circle cx=\"15\" cy=\"12\" r=\"2\"/><line x1=\"4\" y1=\"17\" x2=\"20\" y2=\"17\"/><circle cx=\"7\" cy=\"17\" r=\"2\"/>",
        ["globe"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><line x1=\"2\" y1=\"12\" x2=\"22\" y2=\"12\"/><path d=\"M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z\"/>",
        ["shield"] = "<path d=\"M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z\"/>",
        ["clock"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><polyline points=\"12 6 12 12 16 14\"/>",
        ["file-text"] = "<path d=\"M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8z\"/><polyline points=\"14 2 14 8 20 8\"/><line x1=\"16\" y1=\"13\" x2=\"8\" y2=\"13\"/><line x1=\"16\" y1=\"17\" x2=\"8\" y2=\"17\"/>",
        ["edit"] = "<path d=\"M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7\"/><path d=\"M18.5 2.5a2.12 2.12 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z\"/>",
        ["trash"] = "<polyline points=\"3 6 5 6 21 6\"/><path d=\"M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6m3 0V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2\"/>",
        ["download"] = "<path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4\"/><polyline points=\"7 10 12 15 17 10\"/><line x1=\"12\" y1=\"15\" x2=\"12\" y2=\"3\"/>",
        ["upload"] = "<path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4\"/><polyline points=\"17 8 12 3 7 8\"/><line x1=\"12\" y1=\"3\" x2=\"12\" y2=\"15\"/>",
        ["eye"] = "<path d=\"M1 12s4-8 11-8 11 8 11 8-4 8-11 8S1 12 1 12z\"/><circle cx=\"12\" cy=\"12\" r=\"3\"/>",
        ["info"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><line x1=\"12\" y1=\"16\" x2=\"12\" y2=\"12\"/><line x1=\"12\" y1=\"8\" x2=\"12.01\" y2=\"8\"/>",
        ["alert"] = "<path d=\"M10.29 3.86 1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z\"/><line x1=\"12\" y1=\"9\" x2=\"12\" y2=\"13\"/><line x1=\"12\" y1=\"17\" x2=\"12.01\" y2=\"17\"/>",
        ["log-out"] = "<path d=\"M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4\"/><polyline points=\"16 17 21 12 16 7\"/><line x1=\"21\" y1=\"12\" x2=\"9\" y2=\"12\"/>",
        ["menu"] = "<line x1=\"4\" y1=\"7\" x2=\"20\" y2=\"7\"/><line x1=\"4\" y1=\"12\" x2=\"20\" y2=\"12\"/><line x1=\"4\" y1=\"17\" x2=\"20\" y2=\"17\"/>",
        ["phone"] = "<path d=\"M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6A19.79 19.79 0 0 1 2.08 4a2 2 0 0 1 2-2.18h3a2 2 0 0 1 2 1.72c.13.96.36 1.9.7 2.81a2 2 0 0 1-.45 2.11L8.09 10.91a16 16 0 0 0 6 6l2.87-1.24a2 2 0 0 1 2.11.45c.9.34 1.85.57 2.81.7A2 2 0 0 1 22 16.92z\"/>",
        ["map-pin"] = "<path d=\"M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z\"/><circle cx=\"12\" cy=\"10\" r=\"3\"/>",
        ["link"] = "<path d=\"M10 13a5 5 0 0 0 7.07 0l3.54-3.54a5 5 0 0 0-7.07-7.07L12 4\"/><path d=\"M14 11a5 5 0 0 0-7.07 0l-3.54 3.54a5 5 0 0 0 7.07 7.07L12 20\"/>",
        ["lock"] = "<rect x=\"3\" y=\"11\" width=\"18\" height=\"11\" rx=\"2\"/><path d=\"M7 11V7a5 5 0 0 1 10 0v4\"/>",
        ["key"] = "<path d=\"M21 2l-2 2m-7.6 7.6a5 5 0 1 0-7.07 7.07 5 5 0 0 0 7.07-7.07zm0 0L21 2\"/>",
        ["heart"] = "<path d=\"M20.84 4.61a5.5 5.5 0 0 0-7.78 0L12 4.67l-1.06-1.06a5.5 5.5 0 0 0-7.78 7.78l1.06 1.06L12 21.23l7.78-7.78 1.06-1.06a5.5 5.5 0 0 0 0-7.78z\"/>",
        ["store"] = "<path d=\"M4 10l1.2-6.2A2 2 0 0 1 7.15 2h9.7a2 2 0 0 1 1.95 1.8L20 10\"/><path d=\"M3 10h18v2a3 3 0 0 1-3 3h-.5a3 3 0 0 1-3-3v-2\"/><path d=\"M5 10v9a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2v-9\"/><path d=\"M9.5 21v-5.5h5V21\"/>",
        ["layers"] = "<polygon points=\"12 2 2 7 12 12 22 7 12 2\"/><polyline points=\"2 12 12 17 22 12\"/><polyline points=\"2 17 12 22 22 17\"/>",
        ["receipt"] = "<path d=\"M4 2v20l2-1.2L8 22l2-1.2L12 22l2-1.2L16 22l2-1.2L20 22V2l-2 1.2L16 2l-2 1.2L12 2l-2 1.2L8 2l-2 1.2L4 2z\"/><line x1=\"8\" y1=\"8\" x2=\"16\" y2=\"8\"/><line x1=\"8\" y1=\"12\" x2=\"16\" y2=\"12\"/><line x1=\"8\" y1=\"16\" x2=\"13\" y2=\"16\"/>",
        ["sparkles"] = "<path d=\"M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9L12 3z\"/><path d=\"M19 15l.8 2 2 .8-2 .8-.8 2-.8-2-2-.8 2-.8.8-2z\"/>",
        ["rocket"] = "<path d=\"M4.5 16.5c-1.5.8-2 5-2 5s4.2-.5 5-2c.4-.8.3-2-.5-2.7a2.42 2.42 0 0 0-2.5-.3z\"/><path d=\"M12 15l-3-3a22 22 0 0 1 2-4 12.9 12.9 0 0 1 9.5-7.5A12.9 12.9 0 0 1 13 10.5a22 22 0 0 1-4 2z\"/><path d=\"M9 12H4s.6-3.5 2-5c1.5-1.5 5-2 5-2\"/><path d=\"M12 15v5s3.5-.6 5-2c1.5-1.5 2-5 2-5\"/>",
        ["image"] = "<rect x=\"3\" y=\"3\" width=\"18\" height=\"18\" rx=\"2\"/><circle cx=\"8.5\" cy=\"8.5\" r=\"1.5\"/><polyline points=\"21 15 16 10 5 21\"/>",
        ["sliders"] = "<line x1=\"6\" y1=\"21\" x2=\"6\" y2=\"14\"/><line x1=\"6\" y1=\"10\" x2=\"6\" y2=\"3\"/><line x1=\"12\" y1=\"21\" x2=\"12\" y2=\"12\"/><line x1=\"12\" y1=\"8\" x2=\"12\" y2=\"3\"/><line x1=\"18\" y1=\"21\" x2=\"18\" y2=\"16\"/><line x1=\"18\" y1=\"12\" x2=\"18\" y2=\"3\"/><line x1=\"4\" y1=\"14\" x2=\"8\" y2=\"14\"/><line x1=\"10\" y1=\"8\" x2=\"14\" y2=\"8\"/><line x1=\"16\" y1=\"16\" x2=\"20\" y2=\"16\"/>",
        ["copy"] = "<rect x=\"9\" y=\"9\" width=\"13\" height=\"13\" rx=\"2\"/><path d=\"M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1\"/>",
        ["life-buoy"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><circle cx=\"12\" cy=\"12\" r=\"4\"/><line x1=\"4.93\" y1=\"4.93\" x2=\"9.17\" y2=\"9.17\"/><line x1=\"14.83\" y1=\"14.83\" x2=\"19.07\" y2=\"19.07\"/><line x1=\"14.83\" y1=\"9.17\" x2=\"19.07\" y2=\"4.93\"/><line x1=\"4.93\" y1=\"19.07\" x2=\"9.17\" y2=\"14.83\"/>",
        ["log-in"] = "<path d=\"M15 3h4a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-4\"/><polyline points=\"10 17 15 12 10 7\"/><line x1=\"15\" y1=\"12\" x2=\"3\" y2=\"12\"/>",
        ["power"] = "<path d=\"M18.36 6.64a9 9 0 1 1-12.73 0\"/><line x1=\"12\" y1=\"2\" x2=\"12\" y2=\"12\"/>",
        ["flag"] = "<path d=\"M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z\"/><line x1=\"4\" y1=\"22\" x2=\"4\" y2=\"15\"/>",
        ["circle"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/>",
        ["x-circle"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><line x1=\"15\" y1=\"9\" x2=\"9\" y2=\"15\"/><line x1=\"9\" y1=\"9\" x2=\"15\" y2=\"15\"/>",
        ["palette"] = "<circle cx=\"13.5\" cy=\"6.5\" r=\".9\" fill=\"currentColor\" stroke=\"none\"/><circle cx=\"17.5\" cy=\"10\" r=\".9\" fill=\"currentColor\" stroke=\"none\"/><circle cx=\"18.5\" cy=\"14.5\" r=\".9\" fill=\"currentColor\" stroke=\"none\"/><circle cx=\"6.5\" cy=\"10\" r=\".9\" fill=\"currentColor\" stroke=\"none\"/><path d=\"M12 2a10 10 0 0 0-3 19.5c1.5.5 2.5-.5 2.5-1.7 0-1.3-1-1.9-1-3 0-1.2 1-2 2.2-2H15a7 7 0 0 0 7-7c0-3.3-4.5-5.8-10-5.8z\"/>",
        ["megaphone"] = "<path d=\"M3 11l18-5v12L3 14v-3z\"/><path d=\"M11.6 16.8a3 3 0 1 1-5.8-1.6\"/>",
        ["pause"] = "<rect x=\"6\" y=\"4\" width=\"4\" height=\"16\" rx=\"1\"/><rect x=\"14\" y=\"4\" width=\"4\" height=\"16\" rx=\"1\"/>",
        ["trending-down"] = "<polyline points=\"23 18 13.5 8.5 8.5 13.5 1 6\"/><polyline points=\"17 18 23 18 23 12\"/>",
        ["smartphone"] = "<rect x=\"6\" y=\"2\" width=\"12\" height=\"20\" rx=\"2\"/><line x1=\"10.5\" y1=\"18.5\" x2=\"13.5\" y2=\"18.5\"/>",
        ["camera"] = "<path d=\"M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2z\"/><circle cx=\"12\" cy=\"13\" r=\"4\"/>",
        ["book"] = "<path d=\"M4 19.5A2.5 2.5 0 0 1 6.5 17H20V2H6.5A2.5 2.5 0 0 0 4 4.5v15z\"/><line x1=\"8\" y1=\"6\" x2=\"16\" y2=\"6\"/>",
        ["wrench"] = "<path d=\"M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z\"/>",
        ["printer"] = "<polyline points=\"6 9 6 2 18 2 18 9\"/><path d=\"M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2\"/><rect x=\"6\" y=\"14\" width=\"12\" height=\"8\"/>",
        ["trophy"] = "<path d=\"M8 21h8M12 17v4M7 4h10v5a5 5 0 0 1-10 0V4z\"/><path d=\"M7 6H4.5a1 1 0 0 0-1 1c0 2.6 1.6 4.2 4 4.6M17 6h2.5a1 1 0 0 1 1 1c0 2.6-1.6 4.2-4 4.6\"/>",
        ["package-check"] = "<path d=\"M21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73l7 4a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16z\"/><polyline points=\"3.5 7 12 12 20.5 7\"/><line x1=\"12\" y1=\"22\" x2=\"12\" y2=\"12\"/><polyline points=\"9.3 15.7 11.2 17.6 14.7 13\"/>",
    };

    // Icônes « remplies » (utilisées pour l'état actif / notes)
    private static readonly Dictionary<string, string> Fill = new(StringComparer.OrdinalIgnoreCase)
    {
        ["star-fill"] = "<polygon points=\"12 2 15.09 8.26 22 9.27 17 14.14 18.18 21.02 12 17.77 5.82 21.02 7 14.14 2 9.27 8.91 8.26 12 2\" fill=\"currentColor\" stroke=\"none\"/>",
    };

    /// <summary>Rend une icône SVG inline (aria-hidden). name inconnu : carré vide silencieux côté markup, jamais d'exception en vue.</summary>
    public static IHtmlContent Render(string name, int size = DefaultSize, string? className = null, string? ariaLabel = null)
    {
        var cls = string.IsNullOrWhiteSpace(className) ? "icon" : $"icon {className}";
        var a11y = ariaLabel is null ? "aria-hidden=\"true\"" : $"role=\"img\" aria-label=\"{Escape(ariaLabel)}\"";
        if (Stroke.TryGetValue(name, out var body))
        {
            return new HtmlString($"<svg class=\"{cls}\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" {a11y}>{body}</svg>");
        }
        if (Fill.TryGetValue(name, out var filled))
        {
            return new HtmlString($"<svg class=\"{cls}\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 24 24\" fill=\"currentColor\" stroke=\"none\" {a11y}>{filled}</svg>");
        }
        return new HtmlString($"<svg class=\"{cls}\" width=\"{size}\" height=\"{size}\" viewBox=\"0 0 24 24\" fill=\"none\" aria-hidden=\"true\"></svg>");
    }


    /// <summary>Rend 5 étoiles (pleines/vides) pour une note 0–5.</summary>
    public static IHtmlContent Stars(int rating, int size = 16)
    {
        var filled = Math.Clamp(rating, 0, 5);
        var sb = new StringBuilder("<span class=\"stars\">");
        for (var i = 0; i < 5; i++)
        {
            Append(sb, i < filled ? Render("star-fill", size) : Render("star", size));
        }
        sb.Append("</span>");
        return new HtmlString(sb.ToString());
    }

    private static void Append(StringBuilder sb, IHtmlContent content)
    {
        using var sw = new StringWriter(sb);
        content.WriteTo(sw, System.Text.Encodings.Web.HtmlEncoder.Default);
    }

    /// <summary>Liste des noms disponibles (debug / sélecteurs d'icônes).</summary>
    public static IReadOnlyCollection<string> Names => Stroke.Keys.Concat(Fill.Keys).ToList();

    private static string Escape(string value) => value
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
