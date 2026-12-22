using System.IO;
using TypeD;
using TypeD.Models.Data;
using TypeD.Models.Interfaces;
using TypeD.Models.Providers.Interfaces;
using TypeDSound.Models.Data;
using TypeOEngine.Typedeaf.Sound.Contents;

namespace TypeDSound;

/// <summary>Entry point for TypeOSound editor integration.</summary>
public class TypeDSoundInitializer : TypeDModuleInitializer
{
    private IContentProvider ContentProvider { get; set; }

    /// <inheritdoc/>
    public override void Initializer(Project project)
    {
        ContentProvider = Resources.Get<IContentProvider>();
        ContentProvider.AddSupportedContentType<SoundContent, Sound, TKSound>("wav", "sound.png");
        ContentProvider.AddSupportedContentType<SoundContent, Sound, TKSound>("ogg", "sound.png");
        ContentProvider.AddSupportedContentType<SoundContent, Sound, TKSound>("mp3", "sound.png");

        if (!string.IsNullOrEmpty(project?.Location))
            Resources.Get<IIconModel>().AddDefaultIconsPath(Path.Combine(project.ProjectModuleEditorContentPath, "Assets", "Icons"));
    }

    /// <inheritdoc/>
    public override void Uninitializer()
    {
        ContentProvider.RemoveSupportedContentType<SoundContent>("wav");
        ContentProvider.RemoveSupportedContentType<SoundContent>("ogg");
        ContentProvider.RemoveSupportedContentType<SoundContent>("mp3");
    }
}
