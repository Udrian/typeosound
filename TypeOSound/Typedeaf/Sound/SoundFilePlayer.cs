using OpenTK.Audio.OpenAL;
using TypeOEngine.Typedeaf.Sound.Contents;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Plays and seeks an audio file independently of a game context.</summary>
public sealed class SoundFilePlayer : IDisposable
{
    private readonly AudioDevice Device = new();
    private readonly AudioDevice.PlaybackSource Source;
    private bool Disposed;
    private bool Ended;
    private bool Started;
    private TimeSpan? PendingPosition;

    /// <summary>Decodes a supported audio file and prepares it for playback.</summary>
    public SoundFilePlayer(string path)
    {
        try
        {
            var audio = AudioDecoder.Decode(path);
            Duration = TimeSpan.FromSeconds(audio.Data.Length / ((double)sizeof(short) * audio.Channels * audio.SampleRate));
            Source = Device.CreateSource(Device.CreateBuffer(audio));
        }
        catch
        {
            Device.Dispose();
            throw;
        }
    }

    /// <summary>Gets the total duration.</summary>
    public TimeSpan Duration { get; }

    /// <summary>Gets whether audio is currently playing.</summary>
    public bool IsPlaying => State == ALSourceState.Playing;

    /// <summary>Gets whether audio is paused.</summary>
    public bool IsPaused => State == ALSourceState.Paused;

    private ALSourceState State => Use(source => (ALSourceState)AL.GetSource(source, ALGetSourcei.SourceState));

    /// <summary>Gets or sets the playback position.</summary>
    public TimeSpan Position
    {
        get
        {
            var state = State;
            if (Ended || (Started && state == ALSourceState.Stopped))
                return Duration;
            if (PendingPosition.HasValue)
                return PendingPosition.Value;
            return TimeSpan.FromSeconds(Use(source => AL.GetSource(source, ALSourcef.SecOffset)));
        }
        set
        {
            if (value < TimeSpan.Zero || value > Duration)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (value == Duration)
            {
                Stop();
                Ended = true;
                PendingPosition = null;
                return;
            }
            Ended = false;
            var state = State;
            if (state is ALSourceState.Initial or ALSourceState.Stopped)
            {
                Started = false;
                PendingPosition = value;
            }
            else
                Use(source => { AL.Source(source, ALSourcef.SecOffset, (float)value.TotalSeconds); return 0; });
        }
    }

    /// <summary>Starts or resumes playback.</summary>
    public void Play()
    {
        if (Ended || (Started && State == ALSourceState.Stopped))
            Position = TimeSpan.Zero;
        Use(source =>
        {
            if (PendingPosition.HasValue)
                AL.Source(source, ALSourcef.SecOffset, (float)PendingPosition.Value.TotalSeconds);
            AL.SourcePlay(source);
            return 0;
        });
        PendingPosition = null;
        Started = true;
        Ended = false;
    }

    /// <summary>Pauses playback.</summary>
    public void Pause() => Use(source => { AL.SourcePause(source); return 0; });

    /// <summary>Stops playback and returns to the beginning.</summary>
    public void Stop()
    {
        Use(source => { AL.SourceStop(source); AL.Source(source, ALSourcef.SecOffset, 0f); return 0; });
        Started = false;
        Ended = false;
        PendingPosition = TimeSpan.Zero;
    }

    private T Use<T>(Func<int, T> action)
    {
        ObjectDisposedException.ThrowIf(Disposed, this);
        return Device.UseSource(Source, action);
    }

    /// <summary>Releases the audio source, buffer and device.</summary>
    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        Device.Dispose();
    }
}
