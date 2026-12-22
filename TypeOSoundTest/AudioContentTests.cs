using System.Buffers.Binary;
using OpenTK.Audio.OpenAL;
using NAudio.Wave;
using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Sound.Contents;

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

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public class AudioTestGame : Game
    {
        public AudioTestGame() => RunSynchronously = false;
        public override void Update(double dt) { }
        public override void Draw() { }
    }
}
