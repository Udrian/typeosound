using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound.Contents;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Entry point for the TypeOSound runtime module.</summary>
public class SoundModule : Module<SoundModuleOption>
{
    internal AudioDevice Audio { get; } = new();
    /// <inheritdoc/>
    protected override void Initialize() { }

    /// <inheritdoc/>
    protected override void Cleanup() => Audio.Dispose();

    /// <inheritdoc/>
    protected override void LoadExtensions(TypeO typeO)
    {
        typeO.RegisterInjection(owner => new SoundManager(owner));
        typeO.BindContent<Contents.Sound, TKSound>();
    }
}