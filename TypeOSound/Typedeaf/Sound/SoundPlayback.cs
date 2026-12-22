using TypeOEngine.Typedeaf.Sound.Contents;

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

/// <summary>Identifies one playback instance owned by a <see cref="Sound"/>.</summary>
public sealed class SoundPlayback
{
    internal SoundPlayback(Sound owner, AudioDevice device, AudioDevice.PlaybackSource source)
    {
        Owner = owner;
        Device = device;
        Source = source;
    }

    internal Sound Owner { get; }
    internal AudioDevice Device { get; }
    internal AudioDevice.PlaybackSource Source { get; }
}
