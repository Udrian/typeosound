# TypeOSound

TypeOSound contains runtime, editor and test projects and depends on TypeOCore,
TypeOTK and TypeD (editor only).

## Audio content

Load `SoundModule` when configuring TypeO, then use
`ContentLoader.LoadContent<Sound>(path)` to load a WAV (8-, 16-, 24- or 32-bit uncompressed PCM),
Ogg Vorbis or MP3 file. Mono and stereo audio is decoded into a 16-bit OpenAL
buffer. The whole file is kept in memory; streaming and playback controls are
not yet implemented. Ogg files must contain a single logical Vorbis stream.

In TypeD, WAV, Ogg Vorbis and MP3 files appear as sound content with a default
sound thumbnail and can be selected for compatible content properties.

```csharp
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Sound.Contents;

// Configure the game:
typeO.LoadModule<SoundModule>();

// From an initialized game or entity:
Sound sound = ContentLoader.LoadContent<Sound>("audio/effect.ogg");
ContentLoader.UnloadContent(sound);
```

The sound exposes its duration, sample rate, channel count, OpenAL buffer handle
and owning context. OpenAL operations on the handle require that context to be
current. Release a sound with `ContentLoader.UnloadContent(sound)`; remaining
buffers and the audio device are released when the module is cleaned up.
An OpenAL Soft native library is included for supported desktop platforms, and
an available audio device is required when the first sound is loaded.

Initialize the TypeR submodule, then run `create_project_files.bat` on Windows
or `create_project_files.sh` on Unix to generate the solution and projects.
Run `dotnet test TypeOSoundTest` from this directory to execute the tests.

The module must be published with a version tag before it can be installed from
the TypeR module registry.
