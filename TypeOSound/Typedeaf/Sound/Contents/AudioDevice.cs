using System.Runtime.InteropServices;
using OpenTK.Audio.OpenAL;

namespace TypeOEngine.Typedeaf.Sound.Contents;

internal sealed class AudioDevice : IDisposable
{
    private static readonly object ContextLock = new();
    private readonly HashSet<int> _buffers = new();
    private ALDevice _device;
    private ALContext _context;
    private bool _disposed;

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
                    _buffers.Add(buffer);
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
            return _context;
        }
    }

    internal void DeleteBuffer(int buffer)
    {
        lock (ContextLock)
        {
            if (_disposed || !_buffers.Contains(buffer))
                return;
            WithContext(() =>
            {
                AL.DeleteBuffer(buffer);
                CheckError("deleting an audio buffer");
                _buffers.Remove(buffer);
                return 0;
            });
        }
    }

    public void Dispose()
    {
        lock (ContextLock)
        {
            if (_disposed)
                return;
            _disposed = true;
            if (_context == ALContext.Null)
                return;

            try
            {
                WithContext(() =>
                {
                    if (_buffers.Count > 0)
                    {
                        AL.DeleteBuffers(_buffers.ToArray());
                        CheckError("deleting audio buffers");
                        _buffers.Clear();
                    }
                    return 0;
                });
            }
            finally
            {
                if (ALC.GetCurrentContext() == _context && !ALC.MakeContextCurrent(ALContext.Null))
                    throw new InvalidOperationException("Could not release the OpenAL context.");
                ALC.DestroyContext(_context);
                _context = ALContext.Null;
                if (!ALC.CloseDevice(_device))
                    throw new InvalidOperationException("Could not close the OpenAL device.");
                _device = ALDevice.Null;
            }
        }
    }

    private void EnsureContext()
    {
        if (_context != ALContext.Null)
            return;

        ConfigureLibrary();
        _device = ALC.OpenDevice(null);
        if (_device == ALDevice.Null)
            throw new InvalidOperationException("Could not open the default OpenAL device.");
        _context = ALC.CreateContext(_device, new[] { 0 });
        if (_context == ALContext.Null)
        {
            var error = ALC.GetError(_device);
            ALC.CloseDevice(_device);
            _device = ALDevice.Null;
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
        if (previous != _context && !ALC.MakeContextCurrent(_context))
            throw new InvalidOperationException("Could not activate the OpenAL context.");
        try
        {
            return action();
        }
        finally
        {
            if (previous != _context && !ALC.MakeContextCurrent(previous))
                throw new InvalidOperationException("Could not restore the previous OpenAL context.");
        }
    }

    private void ValidateBuffer(int buffer)
    {
        ThrowIfDisposed();
        if (!_buffers.Contains(buffer))
            throw new ObjectDisposedException(nameof(Sound), "The audio buffer has been unloaded.");
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(AudioDevice));
    }

    private static void CheckError(string operation)
    {
        var error = AL.GetError();
        if (error != ALError.NoError)
            throw new InvalidOperationException($"OpenAL error while {operation}: {error}.");
    }
}
