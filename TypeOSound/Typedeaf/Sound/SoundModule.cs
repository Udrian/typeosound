using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound.Contents;
using TypeOEngine.Typedeaf.Sound.Services;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Entry point for the TypeOSound runtime module.</summary>
public class SoundModule : Module<SoundModuleOption>
{
    /// <inheritdoc/>
    protected override void Initialize() { }

    /// <inheritdoc/>
    protected override void Cleanup() { }

    /// <inheritdoc/>
    protected override void LoadExtensions(TypeO typeO)
    {
        typeO.AddService<SoundManagerService>();
        typeO.BindContent<Contents.Sound, TKSound>();
    }
}