using Microsoft.AspNetCore.Components.Forms;

namespace BlazorBccDk;

/// <summary>Saves uploaded images to wwwroot/uploads/yyyy/MM and returns their public URL.</summary>
public sealed class ImageStorage(IWebHostEnvironment env)
{
    public const long MaxBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> Allowed = [".jpg", ".jpeg", ".png", ".webp", ".gif"];

    public async Task<string> SaveAsync(IBrowserFile file)
    {
        var ext = Path.GetExtension(file.Name).ToLowerInvariant();
        if (!Allowed.Contains(ext))
            throw new InvalidOperationException("Kun billeder (jpg, png, webp, gif) kan uploades.");
        if (file.Size > MaxBytes)
            throw new InvalidOperationException("Billedet er for stort (maks. 10 MB).");

        var now = DateTime.Now;
        var relDir = Path.Combine("uploads", now.ToString("yyyy"), now.ToString("MM"));
        var absDir = Path.Combine(env.WebRootPath, relDir);
        Directory.CreateDirectory(absDir);

        var name = $"{Guid.NewGuid():N}{ext}";
        await using (var target = File.Create(Path.Combine(absDir, name)))
        await using (var source = file.OpenReadStream(MaxBytes))
        {
            await source.CopyToAsync(target);
        }

        return "/" + Path.Combine(relDir, name).Replace('\\', '/');
    }
}
