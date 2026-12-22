using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Attributes;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Core.Engine.Contents;
using TypeOEngine.Typedeaf.Core.Engine.Events;
using TypeOEngine.Typedeaf.Core.Engine.Interfaces;
using TypeOEngine.Typedeaf.Core.Interfaces;
using TypeOEngine.Typedeaf.Sound.Contents;
using OpenTK.Audio.OpenAL;
using SoundContent = TypeOEngine.Typedeaf.Sound.Contents.Sound;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Plays sound content as a child of a scene, entity, or another logic.</summary>
public class Sound : TypeOObject, IHasParent, IUpdatable
{
    private readonly List<SoundPlayback> Playbacks = new();
    private readonly HashSet<SoundPlayback> OwnedPlaybacks = new();
    private SoundContent _sound;
    private double _volume = 1;
    private double _pitch = 1;
    private bool _looping;
    private bool _pause;
    private TypeOObject _parent;
    private bool AutoPlayPending = true;

    /// <summary>Gets or sets the component's owning scene, entity, or logic.</summary>
    public TypeOObject Parent
    {
        get => _parent;
        internal set
        {
            if (_parent != null && !ReferenceEquals(_parent, value))
                throw new InvalidOperationException("A sound component's parent cannot be changed.");
            _parent = value;
        }
    }

    /// <summary>Gets the game's content loader.</summary>
    [TypeOInject]
    public ContentLoader ContentLoader { get; private set; }

    /// <summary>Gets or sets the sound to play. Changing it releases existing playbacks.</summary>
    [TypeOProperty("The sound content to play.", Group = "Sound")]
    public SoundContent Content
    {
        get => _sound;
        set
        {
            if (ReferenceEquals(_sound, value)) return;
            ReleasePlaybacks();
            _sound = value;
        }
    }

    /// <summary>Gets or sets the non-negative linear volume.</summary>
    [TypeOProperty("Linear playback volume.", Group = "Sound")]
    public double Volume
    {
        get => _volume;
        set
        {
            if (!double.IsFinite(value) || value < 0 || value > float.MaxValue) throw new ArgumentOutOfRangeException(nameof(value));
            PruneUnloaded();
            foreach (var playback in Playbacks) SetVolume(playback, (float)value);
            _volume = value;
        }
    }

    /// <summary>Gets or sets the positive playback rate multiplier.</summary>
    [TypeOProperty("Playback pitch multiplier.", Group = "Sound")]
    public double Pitch
    {
        get => _pitch;
        set
        {
            if (!double.IsFinite(value) || value > float.MaxValue || (float)value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
            PruneUnloaded();
            foreach (var playback in Playbacks) SetPitch(playback, (float)value);
            _pitch = value;
        }
    }

    /// <summary>Gets or sets whether playbacks repeat until stopped.</summary>
    [TypeOProperty("Repeat playback until stopped.", Group = "Sound")]
    public bool Looping
    {
        get => _looping;
        set
        {
            PruneUnloaded();
            foreach (var playback in Playbacks) SetLooping(playback, value);
            _looping = value;
        }
    }

    /// <summary>Gets or sets whether playback starts after initialization.</summary>
    [TypeOProperty("Start playback automatically.", Group = "Sound")]
    public bool AutoPlay { get; set; }

    /// <summary>Gets or sets whether a play request can overlap existing playbacks.</summary>
    [TypeOProperty("Allow simultaneous playbacks of this sound.", Group = "Sound")]
    public bool AllowOverlap { get; set; } = true;

    /// <summary>Pauses or resumes this component and its current playbacks.</summary>
    [TypeOProperty("Pause playback and updates.", Group = "Behavior")]
    public bool Pause
    {
        get => _pause;
        set
        {
            if (_pause == value) return;
            PruneUnloaded();
            _pause = value;
            foreach (var playback in Playbacks.ToArray())
            {
                var state = GetState(playback);
                if (value && state == SoundPlaybackState.Playing)
                    PausePlayback(playback);
                else if (!value && state == SoundPlaybackState.Paused)
                    Play(playback);
            }
            if (Initialized && Playbacks.Count > 0)
                (value ? OnPause : OnResume).Emit(new TypeOEvent());
        }
    }

    /// <summary>Raised whenever a playback starts.</summary>
    [TypeOEvent] public EventSignal<TypeOEvent> OnPlay { get; private set; }
    /// <summary>Raised when active playbacks are paused.</summary>
    [TypeOEvent] public EventSignal<TypeOEvent> OnPause { get; private set; }
    /// <summary>Raised when paused playbacks are resumed.</summary>
    [TypeOEvent] public EventSignal<TypeOEvent> OnResume { get; private set; }
    /// <summary>Raised for each explicitly stopped playback.</summary>
    [TypeOEvent] public EventSignal<TypeOEvent> OnStop { get; private set; }
    /// <summary>Raised once for each naturally completed playback.</summary>
    [TypeOEvent] public EventSignal<TypeOEvent> OnComplete { get; private set; }

    /// <inheritdoc/>
    protected override void Initialize() { }

    /// <summary>Starts a playback of the configured sound.</summary>
    [TypeOEventHandler]
    public void Play()
    {
        PruneUnloaded();
        if (Content == null || !Content.Initialized)
            throw new InvalidOperationException("A loaded sound must be assigned before playback.");
        if (!AllowOverlap) Stop();
        var playback = CreatePlayback(Content);
        try
        {
            SetVolume(playback, (float)Volume);
            SetPitch(playback, (float)Pitch);
            SetLooping(playback, Looping);
            Play(playback);
            if (Pause) PausePlayback(playback);
            Playbacks.Add(playback);
        }
        catch
        {
            Release(playback);
            throw;
        }
        OnPlay.Emit(new TypeOEvent());
    }

    /// <summary>Stops and releases all current playbacks.</summary>
    [TypeOEventHandler]
    public void Stop()
    {
        PruneUnloaded();
        CollectCompleted();
        foreach (var playback in Playbacks.ToArray())
        {
            if (!Playbacks.Remove(playback)) continue;
            Stop(playback);
            Release(playback);
            OnStop.Emit(new TypeOEvent());
        }
    }

    /// <summary>Resumes paused playback and updates.</summary>
    [TypeOEventHandler]
    public void Resume() => Pause = false;

    /// <inheritdoc/>
    public virtual void Update(double dt)
    {
        PruneUnloaded();
        if (AutoPlayPending)
        {
            if (AutoPlay && Content == null) return;
            AutoPlayPending = false;
            if (AutoPlay) Play();
        }
        CollectCompleted();
    }

    /// <inheritdoc/>
    protected override void Cleanup()
    {
        ReleasePlaybacks();
        foreach (var playback in OwnedPlaybacks.ToArray()) Release(playback);
    }

    private void PruneUnloaded()
    {
        if (_sound != null && !_sound.Initialized)
            ReleasePlaybacks();
    }

    private void ReleasePlaybacks()
    {
        foreach (var playback in Playbacks) Release(playback);
        Playbacks.Clear();
    }

    private void CollectCompleted()
    {
        foreach (var playback in Playbacks.ToArray())
        {
            if (!Playbacks.Contains(playback) || GetState(playback) != SoundPlaybackState.Stopped) continue;
            Playbacks.Remove(playback);
            Release(playback);
            OnComplete.Emit(new TypeOEvent());
        }
    }

    /// <summary>Creates an initially idle playback for loaded sound content.</summary>
    public SoundPlayback CreatePlayback(SoundContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!Initialized) throw new InvalidOperationException("The sound is not initialized.");
        if (content is not TKSound tkSound) throw new ArgumentException("Unsupported sound content.", nameof(content));
        if (!content.Initialized || tkSound.Device == null) throw new ObjectDisposedException(nameof(content));
        if (!ReferenceEquals(tkSound.ContentLoader, ContentLoader))
            throw new ArgumentException("The content belongs to another context.", nameof(content));
        var playback = new SoundPlayback(this, tkSound.Device, tkSound.Device.CreateSource(tkSound));
        OwnedPlaybacks.Add(playback);
        return playback;
    }

    /// <summary>Creates and starts an independent playback.</summary>
    public SoundPlayback Play(SoundContent content)
    {
        var playback = CreatePlayback(content);
        try { Play(playback); return playback; }
        catch { Release(playback); throw; }
    }

    /// <summary>Starts or resumes a playback.</summary>
    public void Play(SoundPlayback playback) => Use(playback, source => { AL.SourcePlay(source); return 0; });
    /// <summary>Pauses a playback.</summary>
    public void PausePlayback(SoundPlayback playback) => Use(playback, source => { AL.SourcePause(source); return 0; });
    /// <summary>Stops a playback.</summary>
    public void Stop(SoundPlayback playback) => Use(playback, source => { AL.SourceStop(source); return 0; });
    /// <summary>Gets a playback's state.</summary>
    public SoundPlaybackState GetState(SoundPlayback playback) => Use(playback, source =>
        (ALSourceState)AL.GetSource(source, ALGetSourcei.SourceState) switch
        {
            ALSourceState.Initial => SoundPlaybackState.Initial,
            ALSourceState.Playing => SoundPlaybackState.Playing,
            ALSourceState.Paused => SoundPlaybackState.Paused,
            ALSourceState.Stopped => SoundPlaybackState.Stopped,
            _ => throw new InvalidOperationException("OpenAL returned an unknown playback state.")
        });
    /// <summary>Gets the playback's linear gain.</summary>
    public float GetVolume(SoundPlayback playback) => Use(playback, source => AL.GetSource(source, ALSourcef.Gain));
    /// <summary>Sets the playback's finite, non-negative linear gain.</summary>
    public void SetVolume(SoundPlayback playback, float value)
    {
        if (!float.IsFinite(value) || value < 0) throw new ArgumentOutOfRangeException(nameof(value));
        Use(playback, source => { AL.Source(source, ALSourcef.Gain, value); return 0; });
    }
    /// <summary>Gets the playback's rate multiplier.</summary>
    public float GetPitch(SoundPlayback playback) => Use(playback, source => AL.GetSource(source, ALSourcef.Pitch));
    /// <summary>Sets the playback's finite, positive rate multiplier.</summary>
    public void SetPitch(SoundPlayback playback, float value)
    {
        if (!float.IsFinite(value) || value <= 0) throw new ArgumentOutOfRangeException(nameof(value));
        Use(playback, source => { AL.Source(source, ALSourcef.Pitch, value); return 0; });
    }
    /// <summary>Gets whether the playback repeats.</summary>
    public bool GetLooping(SoundPlayback playback) => Use(playback, source => AL.GetSource(source, ALSourceb.Looping));
    /// <summary>Sets whether the playback repeats.</summary>
    public void SetLooping(SoundPlayback playback, bool looping) =>
        Use(playback, source => { AL.Source(source, ALSourceb.Looping, looping); return 0; });
    /// <summary>Releases a playback; safe to call more than once.</summary>
    public void Release(SoundPlayback playback)
    {
        ValidateOwner(playback);
        playback.Device.DeleteSource(playback.Source);
        OwnedPlaybacks.Remove(playback);
    }

    private T Use<T>(SoundPlayback playback, Func<int, T> action)
    {
        ValidateOwner(playback);
        return playback.Device.UseSource(playback.Source, action);
    }

    private void ValidateOwner(SoundPlayback playback)
    {
        ArgumentNullException.ThrowIfNull(playback);
        if (!ReferenceEquals(playback.Owner, this))
            throw new ArgumentException("The playback belongs to another sound.", nameof(playback));
    }
}
