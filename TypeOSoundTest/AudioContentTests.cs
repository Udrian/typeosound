using System.Buffers.Binary;
using OpenTK.Audio.OpenAL;
using NAudio.Wave;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using TypeD.Models.Data.Hooks;
using TypeD.Models.Interfaces;
using TypeDSound;
using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Attributes;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Core.Engine.Contents;
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Sound.Contents;
using Sound = TypeOEngine.Typedeaf.Sound.Contents.Sound;
using RuntimeSound = TypeOEngine.Typedeaf.Sound.Sound;

namespace TypeOSoundTest;

[Collection("Audio and headless")]
public class AudioContentTests
{
    [Fact]
    public async Task PreviewControlsPlaySeekAndReleaseOnDetach()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.wav");
        try
        {
            using (var writer = new WaveFileWriter(path, new WaveFormat(22050, 16, 1)))
                writer.Write(new byte[22050 * 2 * 2]);
            using var session = HeadlessUnitTestSession.StartNew(typeof(SoundContentTests.TestAppBuilder));
            await session.Dispatch(() =>
            {
                var type = typeof(TypeDSoundInitializer).Assembly.GetType("TypeDSound.SoundPreview", true)!;
                var log = new PreviewTestLog();
                using var preview = (IDisposable)Activator.CreateInstance(type,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, [log], null)!;
                var create = (Action<ContentPreviewHook>)Delegate.CreateDelegate(
                    typeof(Action<ContentPreviewHook>), preview, type.GetMethod("CreatePreview",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!);

                var selector = new ContentPreviewHook { Presentation = ContentPreviewPresentation.Selector, GetPath = () => path };
                create(selector);
                var grid = Assert.IsType<Grid>(selector.Result);
                var window = new Window { Content = grid };
                window.Show();
                var play = Assert.IsType<Button>(grid.Children[0]);
                var pause = Assert.IsType<Button>(grid.Children[1]);
                var stop = Assert.IsType<Button>(grid.Children[2]);
                var current = Assert.IsType<TextBlock>(grid.Children[3]);
                var slider = Assert.IsType<Slider>(grid.Children[4]);
                var total = Assert.IsType<TextBlock>(grid.Children[5]);
                Assert.InRange(slider.Maximum, 1.99, 2.01);
                Assert.Equal("0:02.00", total.Text);
                slider.Value = 1;
                Assert.InRange(slider.Value, 0.99, 1.01);
                Assert.Equal("0:01.00", current.Text);
                play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(pause.IsEnabled);
                pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.True(play.IsEnabled);
                Assert.InRange(slider.Value, 0.99, 1.1);
                slider.Value = 1;
                Assert.InRange(slider.Value, 0.99, 1.01);
                stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(0, slider.Value);
                slider.Value = 1;
                Assert.InRange(slider.Value, 0.99, 1.01);

                string selected = null!;
                var changed = new PreviewTestPath();
                var inline = new ContentPreviewHook
                {
                    Presentation = ContentPreviewPresentation.Inline, ContentType = typeof(Sound),
                    GetPath = () => selected, PathSource = changed
                };
                create(inline);
                var button = Assert.IsType<Button>(inline.Result);
                window.Content = button;
                Assert.False(button.IsEnabled);
                selected = path;
                changed.Notify();
                Assert.True(button.IsEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var menu = new ContentPreviewHook { Presentation = ContentPreviewPresentation.Menu, GetPath = () => path };
                create(menu);
                var item = Assert.IsType<MenuItem>(menu.Result);
                Assert.Equal("Stop playing", item.Header);
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                create(menu);
                Assert.Equal("Play", Assert.IsType<MenuItem>(menu.Result).Header);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                preview.Dispose();
                Assert.False(button.IsEnabled);
                window.Close();
                Assert.Empty(log.Messages);
                return true;
            }, CancellationToken.None);
        }
        finally
        {
            File.Delete(path);
            Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
        }
    }

    private sealed class PreviewTestPath : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        public void Notify() => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs("Value"));
    }

    private sealed class PreviewTestLog : ILogModel
    {
        public List<string> Messages { get; } = new();
        public void Init(IResourceModel resources) { }
        public void AttachLogOutput(string name, Action<string> action) { }
        public void DetachLogOutput(string name) { }
        public void Log(string message) => Messages.Add(message);
    }

    [Fact]
    public void FilePlayerSupportsSeekingPausingAndStopping()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        try
        {
            using var player = new SoundFilePlayer(Fixture("tone.wav"));
            Assert.InRange(player.Duration.TotalSeconds, 0.099, 0.101);
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Position = TimeSpan.FromSeconds(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => player.Position = player.Duration + TimeSpan.FromSeconds(1));
            player.Position = TimeSpan.FromSeconds(0.05);
            player.Play();
            player.Pause();
            Assert.True(player.IsPaused);
            Assert.InRange(player.Position.TotalSeconds, 0.045, 0.1);
            player.Play();
            Assert.True(player.IsPlaying);
            player.Stop();
            Assert.Equal(TimeSpan.Zero, player.Position);
            player.Position = player.Duration;
            Assert.Equal(player.Duration, player.Position);
            player.Play();
            Assert.True(player.IsPlaying);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
        }
    }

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
            Assert.Same(runtime.Context.Game.ContentLoader, ((AudioTestGame)runtime.Context.Game).InjectedContentLoader);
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
            var scene = runtime.Context.Game.Scenes.SetScene<AudioTestScene>();
            Assert.Same(scene.Sounds, scene.OtherSounds);
            var manager = scene.Sounds.Create<RuntimeSound>();
            Assert.NotNull(manager);
            Assert.True(manager.Initialized);
            Assert.Same(runtime.Context.Game.ContentLoader, manager.ContentLoader);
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
            manager.PausePlayback(first);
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
            var manager = runtime.Context.Game.Scenes.SetScene<AudioTestScene>().Sounds.Create<RuntimeSound>();
            var otherManager = otherRuntime.Context.Game.Scenes.SetScene<AudioTestScene>().Sounds.Create<RuntimeSound>();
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

    [Fact]
    public void SoundComponent_ManagesOverlappingPlaybackInputsAndCompletion()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("sound-logic").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var loader = runtime.Context.Game.ContentLoader;
            var sound = loader.LoadContent<Sound>(Fixture("tone.wav"));
            var scene = runtime.Context.Game.Scenes.SetScene<AudioTestScene>();
            var logic = scene.Sounds.Create<RuntimeSound>();
            var plays = 0;
            var stops = 0;
            var pauses = 0;
            var resumes = 0;
            var completions = 0;
            logic.OnPlay.Subscribe(_ => plays++);
            logic.OnStop.Subscribe(_ => stops++);
            logic.OnPause.Subscribe(_ => pauses++);
            logic.OnResume.Subscribe(_ => resumes++);
            logic.OnComplete.Subscribe(_ => completions++);
            Assert.False(logic.AutoPlay);
            Assert.True(logic.AllowOverlap);
            Assert.Throws<InvalidOperationException>(logic.Play);
            logic.Content = sound;
            logic.Looping = true;
            logic.Play();
            logic.Play();
            var manager = logic;
            var active = (List<SoundPlayback>)typeof(RuntimeSound).GetField("Playbacks",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(logic)!;
            var first = active[0];
            var second = active[1];
            logic.Volume = 0.3f;
            logic.Pitch = 1.5f;
            Assert.Equal(0.3f, manager.GetVolume(first), 3);
            Assert.Equal(0.3f, manager.GetVolume(second), 3);
            Assert.Equal(1.5f, manager.GetPitch(first), 3);
            Assert.True(manager.GetLooping(second));
            Assert.Throws<ArgumentOutOfRangeException>(() => logic.Volume = -1);
            Assert.Throws<ArgumentOutOfRangeException>(() => logic.Pitch = 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => logic.Pitch = double.Epsilon);
            Assert.Throws<ArgumentOutOfRangeException>(() => logic.Volume = double.MaxValue);
            logic.Pause = true;
            Assert.Equal(SoundPlaybackState.Paused, manager.GetState(first));
            Assert.Equal(SoundPlaybackState.Paused, manager.GetState(second));
            logic.Resume();
            Assert.Equal(SoundPlaybackState.Playing, manager.GetState(first));
            Assert.Equal(1, pauses);
            Assert.Equal(1, resumes);
            logic.Stop();
            Assert.Equal(2, plays);
            Assert.Equal(2, stops);
            Assert.Equal(0, completions);

            logic.AllowOverlap = false;
            logic.Play();
            logic.Play();
            Assert.Equal(3, stops);
            logic.Stop();
            Assert.Equal(4, stops);

            logic.AllowOverlap = true;
            logic.Looping = false;
            logic.Pitch = 1;
            logic.Play();
            logic.Play();
            Assert.True(SpinWait.SpinUntil(() =>
            {
                logic.Update(0);
                return completions == 2;
            }, TimeSpan.FromSeconds(5)));
            logic.Update(0);
            Assert.Equal(2, completions);
            Assert.Equal(4, stops);

            logic.Looping = true;
            logic.Play();
            loader.UnloadContent(sound);
            logic.Update(0);
            logic.Stop();
            Assert.Equal(2, completions);
            Assert.Equal(4, stops);
            Assert.Throws<InvalidOperationException>(logic.Play);
        }
        finally
        {
            try
            {
                if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
            }
        }
    }

    [Fact]
    public void SoundComponent_AutoPlayWaitsForConfiguredContentAndRunsOnlyOnce()
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("sound-auto").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var scene = runtime.Context.Game.Scenes.SetScene<AudioTestScene>();
            var logic = scene.Sounds.Create<RuntimeSound>();
            var plays = 0;
            logic.OnPlay.Subscribe(_ => plays++);
            logic.AutoPlay = true;
            logic.Update(0);
            Assert.Equal(0, plays);
            logic.Content = runtime.Context.Game.ContentLoader.LoadContent<Sound>(Fixture("tone.wav"));
            logic.Update(0);
            logic.Update(0);
            Assert.Equal(1, plays);
        }
        finally
        {
            try
            {
                if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
            }
        }
    }

    [Theory]
    [InlineData("scene")]
    [InlineData("entity")]
    [InlineData("logic")]
    public void SoundComponent_UpdatesAndReleasesWithEachSupportedParent(string parentKind)
    {
        var oldDriver = Environment.GetEnvironmentVariable("ALSOFT_DRIVERS");
        Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("sound-owner").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var scene = runtime.Context.Game.Scenes.SetScene<AudioTestScene>();
            var entity = scene.Entities.Create<TypeOEngine.Typedeaf.Core.Entities.Entity>("entity");
            var logic = entity.Logics.Create<AudioTestLogic>(id: "logic");
            TypeOObject owner = parentKind switch
            {
                "scene" => scene,
                "entity" => entity,
                _ => logic
            };
            var manager = runtime.Context.GetOrCreateInjection<SoundManager>(owner);
            var component = manager.Create<RuntimeSound>("sound");
            var ownerPath = ((owner as TypeOEngine.Typedeaf.Core.Engine.Interfaces.IHasParent)?.FullParentPath ?? "") + owner.ID;
            Assert.Same(component, manager.GetSoundByID<RuntimeSound>($"{ownerPath}/sound"));
            Assert.Throws<InvalidOperationException>(() => component.Parent = null);
            component.Content = runtime.Context.Game.ContentLoader.LoadContent<Sound>(Fixture("tone.wav"));
            component.Looping = true;
            component.AutoPlay = true;
            var plays = 0;
            component.OnPlay.Subscribe(_ => plays++);
            scene.UpdateLoop.Update(0);
            scene.UpdateLoop.Update(0);
            Assert.Equal(1, plays);

            if (parentKind == "scene") runtime.Context.Game.Scenes.ClearScenes();
            else if (parentKind == "entity") entity.Remove();
            else entity.Logics.Destroy(logic);
            Assert.False(component.Initialized);
            Assert.Null(manager.GetSoundByID<RuntimeSound>($"{ownerPath}/sound"));
            scene.UpdateLoop.Update(0);
        }
        finally
        {
            try
            {
                if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
            }
            finally
            {
                Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", oldDriver);
            }
        }
    }

    [Fact]
    public void SoundManager_RollsBackFailedSoundInitialization()
    {
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("sound-failure").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var scene = runtime.Context.Game.Scenes.SetScene<AudioTestScene>();
            var manager = scene.Sounds;
            Assert.Throws<InvalidOperationException>(() => manager.Create<FailingSound>("sound"));
            Assert.Null(manager.GetSoundByID<RuntimeSound>($"{scene.ID}/sound"));
            var replacement = manager.Create<RuntimeSound>("sound");
            Assert.True(replacement.Initialized);
        }
        finally
        {
            if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
        }
    }

    public class FailingSound : RuntimeSound
    {
        protected override void Initialize() => throw new InvalidOperationException("Initialization failed.");
    }

    [Fact]
    public void SoundManager_IsCleanedUpWhenParentInitializationFails()
    {
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("parent-failure").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            Assert.Throws<InvalidOperationException>(() => runtime.Context.Game.Scenes.SetScene<FailingParentScene>());
            Assert.NotNull(FailingParentScene.CreatedManager);
            Assert.False(FailingParentScene.CreatedManager.Initialized);
        }
        finally
        {
            if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
        }
    }

    public class FailingParentScene : Scene
    {
        public static SoundManager CreatedManager { get; private set; }
        [TypeOInject]
        public SoundManager Sounds { get; private set; }
        protected override void Initialize()
        {
            CreatedManager = Sounds;
            throw new InvalidOperationException("Parent initialization failed.");
        }
        protected override void Cleanup() { }
        public override void Update(double dt) { }
        public override void Draw() { }
        public override void OnEnter(Scene from) { }
        public override void OnExit(Scene to) { }
    }

    [Fact]
    public void SoundManager_CleansUpWhenParentIsDestroyedDuringInitialization()
    {
        var runtime = (TypeO)TypeO.Create<AudioTestGame>("sound-reentrant").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var scene = runtime.Context.Game.Scenes.SetScene<AudioTestScene>();
            var logic = scene.Logics.Create<AudioTestLogic>(id: "logic");
            var manager = runtime.Context.GetOrCreateInjection<SoundManager>(logic);
            Assert.Throws<InvalidOperationException>(() => manager.Create<ParentDestroyingSound>("sound"));
            Assert.False(logic.Initialized);
            Assert.Null(runtime.Context.GetTypeOObjectByID<RuntimeSound>($"{scene.ID}/logic/sound"));
            manager.Clear();
        }
        finally
        {
            if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
        }
    }

    public class ParentDestroyingSound : RuntimeSound
    {
        protected override void Initialize()
        {
            var logic = (Logic)Parent;
            logic.LogicManager.Destroy(logic);
        }
    }

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public class AudioTestGame : Game
    {
        [TypeOInject]
        public ContentLoader InjectedContentLoader { get; private set; } = null!;

        public AudioTestGame() => RunSynchronously = false;
        public override void Update(double dt) { }
        public override void Draw() { }
    }

    public class AudioTestScene : Scene
    {
        [TypeOInject]
        public SoundManager Sounds { get; private set; } = null!;
        [TypeOInject]
        public SoundManager OtherSounds { get; private set; } = null!;
        public override void Update(double dt) { }
        public override void Draw() { }
        public override void OnEnter(Scene from) { }
        public override void OnExit(Scene to) { }
        protected override void Cleanup() { }
    }

    public class AudioTestLogic : Logic
    {
        protected override void Initialize() { }
        protected override void Cleanup() { }
        public override void Update(double dt) { }
    }
}
