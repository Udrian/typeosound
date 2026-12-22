using System.Runtime.InteropServices;
using OpenTK.Audio.OpenAL;

namespace TypeOEngine.Typedeaf.Sound.Contents;

internal sealed class AudioDevice : IDisposable
{
    private static readonly object ContextLock = new();
    private readonly HashSet<int> Buffers = new();
    private readonly HashSet<PlaybackSource> Sources = new();
    private ALDevice Device;
    private ALContext AudioContext;
    private bool Disposed;

    internal int CreateBuffer(DecodedAudio audio)
    {
        lock (ContextLock)
        {
            ThrowIfDisposed();
            EnsureContext();
            return WithContext(() =>
            {
                var buffer = AL.GenBuffer();
                CheckError("creating an audio buffer");
                try
                {
                    var format = audio.Channels == 1 ? ALFormat.Mono16 : ALFormat.Stereo16;
                    AL.BufferData(buffer, format, audio.Data, audio.SampleRate);
                    CheckError("uploading audio data");
                    Buffers.Add(buffer);
                    return buffer;
                }
                catch
                {
                    AL.DeleteBuffer(buffer);
                    throw;
                }
            });
        }
    }

    internal int GetBuffer(int buffer)
    {
        lock (ContextLock)
        {
            ValidateBuffer(buffer);
            return buffer;
        }
    }

    internal ALContext GetContext(int buffer)
    {
        lock (ContextLock)
        {
            ValidateBuffer(buffer);
            return AudioContext;
        }
    }

    internal PlaybackSource CreateSource(TKSound sound)
    {
        lock (ContextLock)
        {
            ThrowIfDisposed();
            if (sound.Device == null)
                throw new ObjectDisposedException(nameof(Sound), "The audio buffer has been unloaded.");
            if (!ReferenceEquals(sound.Device, this))
                throw new ArgumentException("The sound is not loaded by this audio device.", nameof(sound));
            return CreateSource(sound.BufferId);
        }
    }

    internal PlaybackSource CreateSource(int buffer)
    {
        lock (ContextLock)
        {
            ValidateBuffer(buffer);
            return WithContext(() =>
            {
                var handle = AL.GenSource();
                CheckError("creating an audio source");
                try
                {
                    AL.Source(handle, ALSourcei.Buffer, buffer);
                    AL.Source(handle, ALSourceb.SourceRelative, true);
                    CheckError("configuring an audio source");
                    var source = new PlaybackSource(handle, buffer);
                    Sources.Add(source);
                    return source;
                }
                catch
                {
                    AL.DeleteSource(handle);
                    throw;
                }
            });
        }
    }

    internal T UseSource<T>(PlaybackSource source, Func<int, T> action)
    {
        lock (ContextLock)
        {
            if (Disposed || !Sources.Contains(source))
                throw new ObjectDisposedException(nameof(SoundPlayback));
            return WithContext(() =>
            {
                var result = action(source.Handle);
                CheckError("using an audio source");
                return result;
            });
        }
    }

    internal void DeleteSource(PlaybackSource source)
    {
        lock (ContextLock)
        {
            if (Disposed || !Sources.Contains(source))
                return;
            WithContext(() =>
            {
                DeleteSourceCore(source);
                return 0;
            });
        }
    }

    private void DeleteSourceCore(PlaybackSource source)
    {
        AL.DeleteSource(source.Handle);
        CheckError("deleting an audio source");
        Sources.Remove(source);
    }

    internal void DeleteBuffer(int buffer)
    {
        lock (ContextLock)
        {
            if (Disposed || !Buffers.Contains(buffer))
                return;
            WithContext(() =>
            {
                foreach (var source in Sources.Where(source => source.Buffer == buffer).ToArray())
                    DeleteSourceCore(source);
                AL.DeleteBuffer(buffer);
                CheckError("deleting an audio buffer");
                Buffers.Remove(buffer);
                return 0;
            });
        }
    }

    public void Dispose()
    {
        lock (ContextLock)
        {
            if (Disposed)
                return;
            Disposed = true;
            if (AudioContext == ALContext.Null)
                return;

            try
            {
                WithContext(() =>
                {
                    foreach (var source in Sources.ToArray())
                        DeleteSourceCore(source);
                    if (Buffers.Count > 0)
                    {
                        AL.DeleteBuffers(Buffers.ToArray());
                        CheckError("deleting audio buffers");
                        Buffers.Clear();
                    }

                    return 0;
                });
            }
            finally
            {
                if (ALC.GetCurrentContext() == AudioContext && !ALC.MakeContextCurrent(ALContext.Null))
                    throw new InvalidOperationException("Could not release the OpenAL context.");
                ALC.DestroyContext(AudioContext);
                AudioContext = ALContext.Null;
                if (!ALC.CloseDevice(Device))
                    throw new InvalidOperationException("Could not close the OpenAL device.");
                Device = ALDevice.Null;
            }
        }
    }

    private void EnsureContext()
    {
        if (AudioContext != ALContext.Null)
            return;

        ConfigureLibrary();
        Device = ALC.OpenDevice(null);
        if (Device == ALDevice.Null)
            throw new InvalidOperationException("Could not open the default OpenAL device.");
        AudioContext = ALC.CreateContext(Device, new[] { 0 });
        if (AudioContext == ALContext.Null)
        {
            var error = ALC.GetError(Device);
            ALC.CloseDevice(Device);
            Device = ALDevice.Null;
            throw new InvalidOperationException($"Could not create an OpenAL context: {error}.");
        }
    }

    private static void ConfigureLibrary()
    {
        if (OpenALLibraryNameContainer.OverridePath != null)
            return;

        var names = new OpenALLibraryNameContainer();
        var defaultName = names.GetLibraryName();
        if (NativeLibrary.TryLoad(defaultName, typeof(AL).Assembly, null, out var library))
        {
            NativeLibrary.Free(library);
            return;
        }

        if (OperatingSystem.IsWindows())
            OpenALLibraryNameContainer.OverridePath = "soft_oal.dll";
        else if (OperatingSystem.IsLinux())
            OpenALLibraryNameContainer.OverridePath = "libopenal.so";
        else if (OperatingSystem.IsMacOS())
            OpenALLibraryNameContainer.OverridePath = "libopenal.dylib";
    }

    private T WithContext<T>(Func<T> action)
    {
        var previous = ALC.GetCurrentContext();
        if (previous != AudioContext && !ALC.MakeContextCurrent(AudioContext))
            throw new InvalidOperationException("Could not activate the OpenAL context.");
        try
        {
            return action();
        }
        finally
        {
            if (previous != AudioContext && !ALC.MakeContextCurrent(previous))
                throw new InvalidOperationException("Could not restore the previous OpenAL context.");
        }
    }

    private void ValidateBuffer(int buffer)
    {
        ThrowIfDisposed();
        if (!Buffers.Contains(buffer))
            throw new ObjectDisposedException(nameof(Sound), "The audio buffer has been unloaded.");
    }

    private void ThrowIfDisposed()
    {
        if (Disposed)
            throw new ObjectDisposedException(nameof(AudioDevice));
    }

    private static void CheckError(string operation)
    {
        var error = AL.GetError();
        if (error != ALError.NoError)
            throw new InvalidOperationException($"OpenAL error while {operation}: {error}.");
    }

    internal sealed class PlaybackSource(int handle, int buffer)
    {
        internal int Handle { get; } = handle;
        internal int Buffer { get; } = buffer;
    }
}
