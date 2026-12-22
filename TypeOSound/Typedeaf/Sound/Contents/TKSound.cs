using OpenTK.Audio.OpenAL;
using TypeOEngine.Typedeaf.Core.Attributes;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Core.Engine.Contents;

namespace TypeOEngine.Typedeaf.Sound.Contents;

/// <summary>Loads WAV, Ogg Vorbis and MP3 files into an OpenAL buffer.</summary>
public sealed class TKSound : Sound
{
    [TypeOInject]
    private Context Context { get; set; }

    [TypeOInject]
    internal ContentLoader ContentLoader { get; private set; }

    private AudioDevice AudioDevice { get; set; }
    private int Buffer { get; set; }

    internal AudioDevice Device => AudioDevice;
    internal int BufferId => Buffer;

    /// <inheritdoc/>
    public override int BufferHandle => AudioDevice?.GetBuffer(Buffer) ?? throw new ObjectDisposedException(nameof(TKSound), "The sound is not loaded.");

    /// <inheritdoc/>
    public override ALContext AudioContext => AudioDevice?.GetContext(Buffer) ?? throw new ObjectDisposedException(nameof(TKSound), "The sound is not loaded.");

    /// <inheritdoc/>
    protected override void Load(string path)
    {
        try
        {
            var decoded = AudioDecoder.Decode(path);
            AudioDevice = Context.Modules.OfType<SoundModule>().Single().Audio;
            Buffer = AudioDevice.CreateBuffer(decoded);
            Channels = decoded.Channels;
            SampleRate = decoded.SampleRate;
            Duration = TimeSpan.FromSeconds(decoded.Data.Length / ((double)sizeof(short) * Channels * SampleRate));
        }
        catch
        {
            // ContentLoader registers content before loading, but does not unregister failed loads.
            Context.DestroyObject(this);
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void Cleanup()
    {
        if (AudioDevice != null)
        {
            AudioDevice.DeleteBuffer(Buffer);
            AudioDevice = null;
            Buffer = 0;
        }
    }
}
