# TypeOSound

TypeOSound contains runtime, editor and test projects and depends on TypeOCore,
TypeOTK and TypeD (editor only).

## Audio content

Load `SoundModule` when configuring TypeO, then use
`ContentLoader.LoadContent<SoundContent>(path)` (with `SoundContent` aliased to
`TypeOEngine.Typedeaf.Sound.Contents.Sound`) to load a WAV (8-, 16-, 24- or 32-bit uncompressed PCM),
Ogg Vorbis or MP3 file. Mono and stereo audio is decoded into a 16-bit OpenAL
buffer. The whole file is kept in memory; streaming is not yet implemented.
Ogg files must contain a single logical Vorbis stream.

In TypeD, WAV, Ogg Vorbis and MP3 files appear as sound content with a default
sound thumbnail and can be selected for compatible content properties. Preview a
sound from its content-panel context menu or the play button beside a sound
property. The content selector also provides play, pause, stop, and seek
controls with elapsed and total time. Preview playback stops when the selector
closes or its selected file changes.

Add a sound component under a scene, entity or logic to configure its
sound, volume, pitch, looping, auto-play and overlapping playback. Auto-play is
off and overlapping is enabled by default. The component exposes Play, Stop,
Pause, Unpause and Resume inputs and OnPlay, OnPause, OnResume, OnStop and
OnComplete outputs. OnComplete fires once per naturally finished playback.
`TypeOEngine.Typedeaf.Sound.Sound` derives directly from `TypeOObject`, not
`Logic`. Inject a `SoundManager` into a scene, entity, or logic and create
sounds with `Sounds.Create<Sound>()`. The manager cleans them up when the
parent is removed. The audio asset is assigned through the `Content` property.
TypeD adds the manager injection automatically for parents with sound children.

```csharp
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Core.Attributes;
using SoundContent = TypeOEngine.Typedeaf.Sound.Contents.Sound;

// Configure the game:
typeO.LoadModule<SoundModule>();

// In a scene, entity, or logic:
[TypeOInject]
private SoundManager Sounds { get; set; }

// Once initialized:
Sound player = Sounds.Create<Sound>();
SoundContent sound = player.ContentLoader.LoadContent<SoundContent>("audio/effect.ogg");
SoundPlayback playback = player.CreatePlayback(sound);
player.SetVolume(playback, 0.5f);
player.SetPitch(playback, 1.0f);
player.SetLooping(playback, true);
player.Play(playback);
```

The module registers an owner-scoped `SoundManager` injection. For immediate playback, `player.Play(sound)`
creates, starts and returns a handle. Keep the handle for as long as it is needed.
Later, for example:

```csharp
player.PausePlayback(playback);
player.Play(playback); // Resume
player.Stop(playback);
player.Release(playback);
player.ContentLoader.UnloadContent(sound);
```

Each playback instance has its own source and state, so the same sound can play
more than once simultaneously. The service controls each instance through its
handle, including state, volume, pitch and looping. Playback is non-spatial.
`Play` resumes a paused instance, restarts an already playing instance, and
starts a stopped instance from the beginning. A non-looping instance stops when
it finishes; it remains available for reuse until released. Releasing an instance
stops it. Unloading sound content automatically stops and releases all its
instances; parent cleanup releases its sounds and their playbacks. Module cleanup
releases remaining audio buffers and the device. Using a
released handle for playback operations throws `ObjectDisposedException`.

The sound exposes its duration, sample rate, channel count, OpenAL buffer handle
and owning context. OpenAL operations on the handle require that context to be
current. Release a sound with `ContentLoader.UnloadContent(sound)`; remaining
buffers and the audio device are released when the service is cleaned up.
An OpenAL Soft native library is included for supported desktop platforms, and
an available audio device is required when the first sound is loaded.

Initialize the TypeR submodule, then run `create_project_files.bat` on Windows
or `create_project_files.sh` on Unix to generate the solution and projects.
Run `dotnet test TypeOSoundTest` from this directory to execute the tests.

The module must be published with a version tag before it can be installed from
the TypeR module registry.
