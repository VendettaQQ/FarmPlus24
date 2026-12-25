using System.IO;
using System.Windows.Media.Imaging;

namespace FarmPlus24.Services;

/// <summary>Copies admin-selected artwork into the user's persistent application data folder.</summary>
public sealed class ImageAssetService
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp"
    };

    private readonly AppStore _store;

    public ImageAssetService(AppStore store) => _store = store;

    public string Import(string sourcePath, string group)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Выбранный файл не найден.", sourcePath);
        var extension = Path.GetExtension(sourcePath);
        if (!AllowedExtensions.Contains(extension))
            throw new InvalidOperationException("Поддерживаются только PNG, JPG, JPEG и BMP.");
        var info = new FileInfo(sourcePath);
        if (info.Length <= 0 || info.Length > 12 * 1024 * 1024)
            throw new InvalidOperationException("Размер изображения должен быть от 1 байта до 12 МБ.");

        try
        {
            using var stream = File.OpenRead(sourcePath);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
            if (decoder.Frames.Count == 0)
                throw new InvalidOperationException("Файл не содержит изображения.");
            var frame = decoder.Frames[0];
            long pixelCount = (long)frame.PixelWidth * frame.PixelHeight;
            if (frame.PixelWidth is < 1 or > 8192 || frame.PixelHeight is < 1 or > 8192 || pixelCount > 24_000_000L)
                throw new InvalidOperationException("Размер изображения слишком велик. Ограничение — 24 мегапикселя.");
        }
        catch (InvalidOperationException) { throw; }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FormatException or System.Runtime.InteropServices.COMException)
        {
            throw new InvalidOperationException("Не удалось прочитать изображение. Выбери исправный PNG или JPG.", ex);
        }

        string safeGroup = group == "cases" ? "cases" : "products";
        string directory = Path.Combine(_store.ImagesDirectory, safeGroup);
        Directory.CreateDirectory(directory);
        string fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        string destination = Path.Combine(directory, fileName);
        File.Copy(sourcePath, destination, overwrite: false);
        return destination;
    }
}
