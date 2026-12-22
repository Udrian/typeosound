using OpenTK.Audio.OpenAL;
using TypeOEngine.Typedeaf.Core.Engine.Services;
using TypeOEngine.Typedeaf.Sound.Contents;

namespace TypeOEngine.Typedeaf.Sound.Services;

/// <summary>Manages independent, non-spatial playback instances for sound content.</summary>
public class SoundManagerService : Service
{
    private readonly AudioDevice Device = new();

    internal AudioDevice Audio => Device;

    /// <inheritdoc/>
    protected override void Initialize() { }

    /// <inheritdoc/>
    protected override void Cleanup() => Device.Dispose();

    /// <summary>Creates an initially idle playback instance for a sound loaded by this service.</summary>
    /// <param name="sound">The loaded sound to play.</param>
    /// <returns>A handle to release with <see cref="Release"/> when no longer needed.</returns>
    public SoundPlayback CreatePlayback(Contents.Sound sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (!Initialized)
            throw new InvalidOperationException("The sound manager service is not initialized.");
        if (sound is not TKSound tkSound)
            throw new ArgumentException("The sound must be loaded by this sound manager.", nameof(sound));
        return new SoundPlayback(this, Device.CreateSource(tkSound));
    }

    /// <summary>Creates and starts an independent playback instance.</summary>
    /// <param name="sound">The loaded sound to play.</param>
    /// <returns>A handle to release with <see cref="Release"/> when no longer needed.</returns>
    public SoundPlayback Play(Contents.Sound sound)
    {
        var playback = CreatePlayback(sound);
        try
        {
            Play(playback);
            return playback;
        }
        catch
        {
            Release(playback);
            throw;
        }
    }

    /// <summary>Starts or resumes playback. Playing an already playing instance restarts it.</summary>
    public void Play(SoundPlayback playback) => Use(playback, source => { AL.SourcePlay(source); return 0; });

    /// <summary>Pauses playback.</summary>
    public void Pause(SoundPlayback playback) => Use(playback, source => { AL.SourcePause(source); return 0; });

    /// <summary>Stops playback; the next play starts from the beginning.</summary>
    public void Stop(SoundPlayback playback) => Use(playback, source => { AL.SourceStop(source); return 0; });

    /// <summary>Gets the current playback state. A finished non-looping sound is stopped.</summary>
    public SoundPlaybackState GetState(SoundPlayback playback) => Use(playback, source =>
        (ALSourceState)AL.GetSource(source, ALGetSourcei.SourceState) switch
        {
            ALSourceState.Initial => SoundPlaybackState.Initial,
            ALSourceState.Playing => SoundPlaybackState.Playing,
            ALSourceState.Paused => SoundPlaybackState.Paused,
            ALSourceState.Stopped => SoundPlaybackState.Stopped,
            _ => throw new InvalidOperationException("OpenAL returned an unknown playback state.")
        });

    /// <summary>Gets linear gain, where zero is silent and one is the original volume.</summary>
    public float GetVolume(SoundPlayback playback) => Use(playback, source => AL.GetSource(source, ALSourcef.Gain));

    /// <summary>Sets linear gain. The value must be finite and non-negative.</summary>
    public void SetVolume(SoundPlayback playback, float value)
    {
        if (!float.IsFinite(value) || value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Volume must be finite and non-negative.");
        Use(playback, source => { AL.Source(source, ALSourcef.Gain, value); return 0; });
    }

    /// <summary>Gets the playback rate multiplier, where one is the original pitch.</summary>
    public float GetPitch(SoundPlayback playback) => Use(playback, source => AL.GetSource(source, ALSourcef.Pitch));

    /// <summary>Sets the playback rate multiplier. The value must be finite and positive.</summary>
    public void SetPitch(SoundPlayback playback, float value)
    {
        if (!float.IsFinite(value) || value <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), "Pitch must be finite and positive.");
        Use(playback, source => { AL.Source(source, ALSourcef.Pitch, value); return 0; });
    }

    /// <summary>Gets whether playback repeats until stopped.</summary>
    public bool GetLooping(SoundPlayback playback) => Use(playback, source => AL.GetSource(source, ALSourceb.Looping));

    /// <summary>Sets whether playback repeats until stopped.</summary>
    public void SetLooping(SoundPlayback playback, bool looping) =>
        Use(playback, source => { AL.Source(source, ALSourceb.Looping, looping); return 0; });

    /// <summary>Stops playback and releases its source. Safe to call more than once.</summary>
    public void Release(SoundPlayback playback)
    {
        ValidateOwner(playback);
        Device.DeleteSource(playback.Source);
    }

    private T Use<T>(SoundPlayback playback, Func<int, T> action)
    {
        ValidateOwner(playback);
        return Device.UseSource(playback.Source, action);
    }

    private void ValidateOwner(SoundPlayback playback)
    {
        ArgumentNullException.ThrowIfNull(playback);
        if (!ReferenceEquals(playback.Owner, this))
            throw new ArgumentException("The playback belongs to another sound manager.", nameof(playback));
    }
}
