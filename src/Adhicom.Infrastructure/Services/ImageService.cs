using Adhicom.Application.Common;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Adhicom.Infrastructure.Services;

/// <summary>
/// Traitement des images produit : redimensionnement sans agrandissement (max 1600 px) + vignette 480 px,
/// ré-encodage en WebP qualité 80 (gain type : −60 à −90 % vs JPEG d'origine).
/// Les fichiers sources ne sont jamais servis directement aux visiteurs.
/// </summary>
public sealed class ImageService : IImageService
{
    private const int MaxMainDimension = 1600;
    private const int MaxThumbDimension = 480;
    private readonly ILogger<ImageService> _logger;

    public ImageService(ILogger<ImageService> logger) => _logger = logger;

    public async Task<ProcessedImage> ProcessAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        Image<Rgba32> image;
        try
        {
            content.Position = 0;
            image = await Image.LoadAsync<Rgba32>(content, cancellationToken);
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            _logger.LogWarning("Image illisible rejetée : {Message}", ex.Message);
            throw new InvalidOperationException("Le fichier envoyé n'est pas une image lisible (JPEG, PNG ou WebP).");
        }

        using (image)
        {
            var width = image.Width;
            var height = image.Height;
            var encoder = new WebpEncoder { Quality = 80 };

            byte[] main;
            using (var clone = image.Clone())
            {
                var resize = new ResizeOptions { Size = new Size(MaxMainDimension, MaxMainDimension), Mode = ResizeMode.Max };
                clone.Mutate(x => x.Resize(resize));
                using var ms = new MemoryStream();
                await clone.SaveAsync(ms, encoder, cancellationToken);
                main = ms.ToArray();
            }

            byte[] thumb;
            using (var clone = image.Clone())
            {
                var resize = new ResizeOptions { Size = new Size(MaxThumbDimension, MaxThumbDimension), Mode = ResizeMode.Max };
                clone.Mutate(x => x.Resize(resize));
                using var ms = new MemoryStream();
                await clone.SaveAsync(ms, encoder, cancellationToken);
                thumb = ms.ToArray();
            }

            return new ProcessedImage(main, thumb, width, height);
        }
    }
}
