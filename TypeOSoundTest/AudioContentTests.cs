using System.Buffers.Binary;
using OpenTK.Audio.OpenAL;
using NAudio.Wave;
using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Attributes;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Sound.Contents;
using TypeOEngine.Typedeaf.Sound.Services;

namespace TypeOSoundTest;

public class AudioContentTests
{
    [Theory]
    [InlineData("tone.wav", 1)]
    [InlineData("tone.ogg", 2)]
    [InlineData("tone.mp3", 2)]
    public void DecodesSupportedFormats(string name, int channels)
    {
        var audio = AudioDecoder.Decode(Fixture(name));

        Assert.Equal(channels, audio.Channels);
        Assert.Equal(22050, audio.SampleRate);
        Assert.InRange(audio.Data.Length / (double)(channels * sizeof(short) * audio.SampleRate), 0.08, 0.2);
        Assert.Contains(audio.Data, value => value != 0);
    }

    [Fact]
    public void RejectsUnsupportedAndInvalidFiles()
    {
        Assert.Throws<NotSupportedException>(() => AudioDecoder.Decode(Fixture("tone.flac")));
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav");
        try
        {
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            Assert.Throws<EndOfStreamException>(() => AudioDecoder.Decode(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SupportsExtensiblePcmAndRejectsMultichannel()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav");
        try
        {
            using (var writer = new WaveFileWriter(path, new WaveFormatExtensible(22050, 24, 2)))
                writer.Write(new byte[] { 0, 0, 64, 0, 0, 192 }, 0, 6);
            var decoded = AudioDecoder.Decode(path);
            Assert.Equal(2, decoded.Channels);
            Assert.Equal(4, decoded.Data.Length);
            Assert.InRange(BinaryPrimitives.ReadInt16LittleEndian(decoded.Data.AsSpan(0, 2)), 16000, 16500);
            Assert.InRange(BinaryPrimitives.ReadInt16LittleEndian(decoded.Data.AsSpan(2, 2)), -16500, -16000);

            using (var writer = new WaveFileWriter(path, new WaveFormat(22050, 16, 3)))
                writer.Write(new byte[6], 0, 6);
            Assert.Throws<NotSupportedException>(() => AudioDecoder.Decode(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsChainedOggStreamsRatherThanTruncatingThem()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.ogg");
        try
        {
            File.WriteAllBytes(path, File.ReadAllBytes(Fixture("tone.ogg"))
                .Concat(File.ReadAllBytes(Fixture("tone2.ogg"))).ToArray());
            Assert.Throws<NotSupportedException>(() => AudioDecoder.Decode(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ContentLoaderCreatesAndReleasesOpenAlBuffers()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("audio-test").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var loader = runtime.Context.Game.ContentLoader;
            var invalidFile = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.flac");
            try
            {
                File.Copy(Fixture("tone.wav"), invalidFile);
                var registered = runtime.Context.ListAllTypeOObjects().Count;
                Assert.Throws<NotSupportedException>(() => loader.LoadContent<Sound>(invalidFile));
                Assert.Equal(registered, runtime.Context.ListAllTypeOObjects().Count);
            }
            finally
            {
                File.Delete(invalidFile);
            }
            var sound = loader.LoadContent<Sound>(Fixture("tone.wav"));
            Assert.IsType<TKSound>(sound);
            Assert.Equal(1, sound.Channels);
            Assert.Equal(22050, sound.SampleRate);
            Assert.InRange(sound.Duration.TotalSeconds, 0.099, 0.101);

            var previous = ALC.GetCurrentContext();
            var audioContext = sound.AudioContext;
            var handle = sound.BufferHandle;
            try
            {
                Assert.True(ALC.MakeContextCurrent(audioContext));
                Assert.True(AL.IsBuffer(handle));
                loader.UnloadContent(sound);
                Assert.False(AL.IsBuffer(handle));
            }
            finally
            {
                Assert.True(ALC.MakeContextCurrent(previous));
            }

            Assert.Throws<ObjectDisposedException>(() => sound.BufferHandle);
            sound = loader.LoadContent<Sound>(Fixture("tone.ogg"));
            var mp3 = loader.LoadContent<Sound>(Fixture("tone.mp3"));
            Assert.Equal(2, mp3.Channels);
            runtime.Context.Cleanup();
            Assert.Throws<ObjectDisposedException>(() => sound.BufferHandle);
            Assert.Throws<ObjectDisposedException>(() => mp3.BufferHandle);
        }
        finally
        {
            try
            {
                if (runtime.Context.Game.Initialized)
                    runtime.Context.Cleanup();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
            }
        }
    }

    [Fact]
    public void PlaybackInstancesControlIndependentSourcesAndFinish()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("playback-test").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var manager = runtime.Context.GetService<SoundManagerService>();
            Assert.NotNull(manager);
            Assert.True(manager.Initialized);
            Assert.Same(manager, ((AudioTestGame)runtime.Context.Game).SoundManager);
            var sound = runtime.Context.Game.ContentLoader.LoadContent<Sound>(Fixture("tone.wav"));
            var first = manager.CreatePlayback(sound);
            var second = manager.CreatePlayback(sound);
            Assert.Equal(SoundPlaybackState.Initial, manager.GetState(first));
            Assert.Equal(1, manager.GetVolume(first));
            Assert.Equal(1, manager.GetPitch(first));
            Assert.False(manager.GetLooping(first));
            manager.SetVolume(first, 0.4f);
            manager.SetPitch(first, 1.25f);
            manager.SetLooping(first, true);
            Assert.Equal(0.4f, manager.GetVolume(first), 3);
            Assert.Equal(1.25f, manager.GetPitch(first), 3);
            Assert.True(manager.GetLooping(first));
            Assert.Equal(1, manager.GetVolume(second));

            Assert.Throws<ArgumentOutOfRangeException>(() => manager.SetVolume(first, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.SetVolume(first, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.SetPitch(first, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => manager.SetPitch(first, float.PositiveInfinity));
            manager.SetLooping(second, true);
            manager.Play(first);
            manager.Play(second);
            Assert.Equal(SoundPlaybackState.Playing, manager.GetState(first));
            manager.Pause(first);
            Assert.Equal(SoundPlaybackState.Paused, manager.GetState(first));
            manager.Play(first);
            Assert.Equal(SoundPlaybackState.Playing, manager.GetState(first));
            manager.Stop(first);
            Assert.Equal(SoundPlaybackState.Stopped, manager.GetState(first));
            Assert.Equal(SoundPlaybackState.Playing, manager.GetState(second));

            manager.SetLooping(first, false);
            manager.Play(first);
            Assert.True(SpinWait.SpinUntil(() => manager.GetState(first) == SoundPlaybackState.Stopped, TimeSpan.FromSeconds(5)));
            manager.Play(first);
            Assert.NotEqual(SoundPlaybackState.Initial, manager.GetState(first));
            manager.Release(first);
            manager.Release(first);
            Assert.Throws<ObjectDisposedException>(() => manager.Play(first));
            var oneShot = manager.Play(sound);
            Assert.NotEqual(SoundPlaybackState.Initial, manager.GetState(oneShot));
            manager.Release(oneShot);
        }
        finally
        {
            try
            {
                if (runtime.Context.Game.Initialized)
                    runtime.Context.Cleanup();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
            }
        }
    }

    [Fact]
    public void UnloadAndModuleCleanupReleaseSourcesWithoutAffectingOtherSounds()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("source-lifetime").LoadModule<SoundModule>();
        var otherRuntime = (TypeO)TypeO.Create<AudioTestGame>("other-device").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            otherRuntime.Start();
            var manager = runtime.Context.GetService<SoundManagerService>();
            var otherManager = otherRuntime.Context.GetService<SoundManagerService>();
            var loader = runtime.Context.Game.ContentLoader;
            var sound = loader.LoadContent<Sound>(Fixture("tone.wav"));
            var otherSound = loader.LoadContent<Sound>(Fixture("tone.ogg"));
            var foreignSound = otherRuntime.Context.Game.ContentLoader.LoadContent<Sound>(Fixture("tone.wav"));
            Assert.Throws<ArgumentNullException>(() => manager.CreatePlayback(null!));
            Assert.Throws<ArgumentException>(() => manager.CreatePlayback(foreignSound));
            Assert.Throws<ArgumentNullException>(() => manager.GetState(null!));

            var previous = ALC.GetCurrentContext();
            try
            {
                Assert.True(ALC.MakeContextCurrent(foreignSound.AudioContext));
                var first = manager.CreatePlayback(sound);
                var second = manager.CreatePlayback(sound);
                var survivor = manager.CreatePlayback(otherSound);
                Assert.Throws<ArgumentException>(() => otherManager.Play(first));
                Assert.Throws<ArgumentException>(() => otherManager.Release(first));
                manager.SetLooping(first, true);
                manager.SetLooping(second, true);
                manager.SetLooping(survivor, true);
                manager.Play(first);
                manager.Play(second);
                manager.Play(survivor);
                Assert.Equal(foreignSound.AudioContext, ALC.GetCurrentContext());
                loader.UnloadContent(sound);
                Assert.Equal(foreignSound.AudioContext, ALC.GetCurrentContext());
                Assert.Throws<ObjectDisposedException>(() => manager.Play(first));
                Assert.Throws<ObjectDisposedException>(() => manager.GetState(second));
                Assert.Throws<ObjectDisposedException>(() => manager.CreatePlayback(sound));
                manager.Release(first);
                Assert.Equal(SoundPlaybackState.Playing, manager.GetState(survivor));

                var replacement = manager.CreatePlayback(otherSound);
                manager.SetLooping(replacement, true);
                manager.Play(replacement);
                Assert.Throws<ObjectDisposedException>(() => manager.Stop(first));
                Assert.Equal(SoundPlaybackState.Playing, manager.GetState(replacement));
                runtime.Context.Cleanup();
                Assert.False(manager.Initialized);
                Assert.Throws<ObjectDisposedException>(() => manager.Stop(survivor));
                Assert.Throws<ObjectDisposedException>(() => manager.GetState(replacement));
                Assert.Throws<InvalidOperationException>(() => manager.CreatePlayback(otherSound));
                manager.Release(replacement);
                Assert.Equal(foreignSound.AudioContext, ALC.GetCurrentContext());
            }
            finally
            {
                Assert.True(ALC.MakeContextCurrent(previous));
            }
        }
        finally
        {
            try
            {
                if (runtime.Context.Game.Initialized)
                    runtime.Context.Cleanup();
                if (otherRuntime.Context.Game.Initialized)
                    otherRuntime.Context.Cleanup();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
            }
        }
    }

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public class AudioTestGame : Game
    {
        [TypeOInject]
        public SoundManagerService SoundManager { get; private set; } = null!;

        public AudioTestGame() => RunSynchronously = false;
        public override void Update(double dt) { }
        public override void Draw() { }
    }
}
