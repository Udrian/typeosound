using TypeOEngine.Typedeaf.Sound.Contents;
using TypeOEngine.Typedeaf.Sound.Services;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Playback state of a sound instance.</summary>
public enum SoundPlaybackState
{
    /// <summary>The instance has not yet been played.</summary>
    Initial,
    /// <summary>The instance is playing.</summary>
    Playing,
    /// <summary>The instance is paused.</summary>
    Paused,
    /// <summary>The instance has stopped or finished playing.</summary>
    Stopped
}

/// <summary>Identifies one playback instance managed by a <see cref="SoundManagerService"/>.</summary>
public sealed class SoundPlayback
{
    internal SoundPlayback(SoundManagerService owner, AudioDevice.PlaybackSource source)
    {
        Owner = owner;
        Source = source;
    }

    internal SoundManagerService Owner { get; }
    internal AudioDevice.PlaybackSource Source { get; }
}
