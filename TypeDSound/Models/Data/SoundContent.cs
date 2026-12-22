using System;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using TypeD.Models.Data;

namespace TypeDSound.Models.Data;

/// <summary>Editor representation of an audio content file.</summary>
public class SoundContent : Content
{
    /// <inheritdoc/>
    public override Task<Bitmap> CreateThumbnailAsync()
    {
        using var stream = typeof(SoundContent).Assembly.GetManifestResourceStream("TypeDSound.Assets.Icons.sound.png")
            ?? throw new InvalidOperationException("The embedded sound thumbnail is missing.");
        return Task.FromResult(new Bitmap(stream));
    }
}
