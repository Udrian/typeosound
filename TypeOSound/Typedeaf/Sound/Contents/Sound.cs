using OpenTK.Audio.OpenAL;
using TypeOEngine.Typedeaf.Core.Engine.Contents;

namespace TypeOEngine.Typedeaf.Sound.Contents;

/// <summary>Audio content stored in an OpenAL buffer.</summary>
public abstract class Sound : Content
{
    /// <summary>Number of interleaved audio channels.</summary>
    public int Channels { get; protected set; }

    /// <summary>Number of audio frames per second.</summary>
    public int SampleRate { get; protected set; }

    /// <summary>Duration of the decoded audio.</summary>
    public TimeSpan Duration { get; protected set; }

    /// <summary>OpenAL buffer handle, valid until the content is unloaded or the module is cleaned up.</summary>
    public abstract int BufferHandle { get; }

    /// <summary>OpenAL context that owns the buffer.</summary>
    public abstract ALContext AudioContext { get; }
}
