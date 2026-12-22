using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound.Contents;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Entry point for the TypeOSound runtime module.</summary>
public class SoundModule : Module<SoundModuleOption>
{
    private readonly AudioDevice AudioDevice = new();

    /// <inheritdoc/>
    protected override void Initialize() { }

    /// <inheritdoc/>
    protected override void Cleanup() => AudioDevice.Dispose();

    /// <inheritdoc/>
    protected override void LoadExtensions(TypeO typeO) => typeO.BindContent<Contents.Sound, TKSound>();

    internal AudioDevice Audio => AudioDevice;
}
