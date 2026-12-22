# TypeOSound

TypeOSound contains runtime, editor and test projects and depends on TypeOCore,
TypeOTK and TypeD (editor only).

## Audio content

Load `SoundModule` when configuring TypeO, then use
`ContentLoader.LoadContent<Sound>(path)` to load a WAV (8-, 16-, 24- or 32-bit uncompressed PCM),
Ogg Vorbis or MP3 file. Mono and stereo audio is decoded into a 16-bit OpenAL
buffer. The whole file is kept in memory; streaming is not yet implemented.
Ogg files must contain a single logical Vorbis stream.

In TypeD, WAV, Ogg Vorbis and MP3 files appear as sound content with a default
sound thumbnail and can be selected for compatible content properties.

```csharp
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Sound.Contents;
using TypeOEngine.Typedeaf.Sound.Services;

// Configure the game:
typeO.LoadModule<SoundModule>();

// Once typeO has started:
var runtime = (TypeO)typeO;
var contentLoader = runtime.Context.Game.ContentLoader;
Sound sound = contentLoader.LoadContent<Sound>("audio/effect.ogg");
SoundManagerService audio = runtime.Context.GetService<SoundManagerService>();
SoundPlayback playback = audio.CreatePlayback(sound);
audio.SetVolume(playback, 0.5f);
audio.SetPitch(playback, 1.0f);
audio.SetLooping(playback, true);
audio.Play(playback);
```

The module registers `SoundManagerService`, which can also be injected into a
TypeO object with `[TypeOInject]`. For immediate playback, `audio.Play(sound)`
creates, starts and returns a handle. Keep the handle for as long as it is needed.
Later, for example:

```csharp
audio.Pause(playback);
audio.Play(playback); // Resume
audio.Stop(playback);
audio.Release(playback);
contentLoader.UnloadContent(sound);
```

Each playback instance has its own source and state, so the same sound can play
more than once simultaneously. The service controls each instance through its
handle, including state, volume, pitch and looping. Playback is non-spatial.
`Play` resumes a paused instance, restarts an already playing instance, and
starts a stopped instance from the beginning. A non-looping instance stops when
it finishes; it remains available for reuse until released. Releasing an instance
stops it. Unloading sound content automatically stops and releases all its
instances; service cleanup releases any remaining sounds and instances. Using a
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
