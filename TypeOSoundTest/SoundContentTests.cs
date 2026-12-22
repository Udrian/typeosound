using Avalonia;
using Avalonia.Headless;
using TypeD;
using TypeD.Models.Data;
using TypeD.Models.Interfaces;
using TypeD.Models.Providers.Interfaces;
using TypeDSound;
using TypeDSound.Models.Data;
using TypeOEngine.Typedeaf.Sound.Contents;

namespace TypeOSoundTest;

public class SoundContentTests
{
    [Fact]
    public async Task Initializer_RegistersThumbnailsAndAssociationsAcrossReload()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"TypeDSoundTest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
            await session.Dispatch(async () =>
            {
                var providerType = typeof(Content).Assembly.GetType("TypeD.Models.Providers.ContentProvider", throwOnError: true)!;
                var provider = (IContentProvider)Activator.CreateInstance(providerType, Path.Combine(directory, "cache"), (Action<string>)(_ => { }))!;
                var iconType = typeof(Content).Assembly.GetType("TypeD.Models.IconModel", throwOnError: true)!;
                var icons = (IIconModel)Activator.CreateInstance(iconType)!;
                var dtoType = typeof(Content).Assembly.GetType("TypeD.Models.DTO.ProjectDTO", throwOnError: true)!;
                var project = (Project)Activator.CreateInstance(typeof(Project),
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, [directory, Activator.CreateInstance(dtoType)!], null)!;
                var iconFolder = Path.Combine(project.ProjectModuleEditorContentPath, "Assets", "Icons");
                Directory.CreateDirectory(iconFolder);
                using (var stream = typeof(SoundContent).Assembly.GetManifestResourceStream("TypeDSound.Assets.Icons.sound.png")!)
                using (var output = File.Create(Path.Combine(iconFolder, "sound.png")))
                    stream.CopyTo(output);

                var initializer = new TypeDSoundInitializer();
                typeof(TypeDModuleInitializer).GetProperty(nameof(TypeDModuleInitializer.Resources))!
                    .SetValue(initializer, new TestResources(provider, icons));

                initializer.Initializer(project);
                Assert.Contains(iconFolder, icons.ListDefaultIconsPaths());
                icons.Sync(project);
                Assert.True(File.Exists(Path.Combine(project.ProjectIconsPath, "sound.png")));
                foreach (var extension in new[] { "wav", "ogg", "mp3" })
                {
                    var association = provider.GetAssociation(extension);
                    Assert.NotNull(association);
                    Assert.Equal(typeof(SoundContent), association.EditorType);
                    Assert.Equal(typeof(Sound), association.EngineBaseType);
                    Assert.Equal(typeof(TKSound), association.EngineImplementationType);
                    Assert.Null(association.DefaultComponent);
                    Assert.Equal("sound.png", provider.GetIcon(extension));

                    var path = Path.Combine(directory, $"sample.{extension.ToUpperInvariant()}");
                    await File.WriteAllBytesAsync(path, [1]);
                    var content = Assert.IsType<SoundContent>(await provider.GetContentAsync(path));
                    using var thumbnail = content.Thumbnail;
                    Assert.NotNull(thumbnail);
                    Assert.True(thumbnail.PixelSize.Width > 0 && thumbnail.PixelSize.Height > 0);
                }

                initializer.Uninitializer();
                foreach (var extension in new[] { "wav", "ogg", "mp3" })
                {
                    Assert.Null(provider.GetAssociation(extension));
                    Assert.Null(provider.GetIcon(extension));
                    var path = Path.Combine(directory, $"sample.{extension.ToUpperInvariant()}");
                    Assert.IsType<Content>(await provider.GetContentAsync(path));
                }

                initializer.Initializer(project);
                Assert.Equal(3, provider.GetAssociationsForEngineType(typeof(Sound)).Count);
                initializer.Uninitializer();
                return true;
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    public static class TestAppBuilder
    {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<Application>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }

    private sealed class TestResources(IContentProvider provider, IIconModel icons) : IResourceModel
    {
        public T Get<T>() where T : class => (provider as T ?? icons as T)!;
        public void Init(IResourceModel resourceModel) => throw new NotSupportedException();
        public void Add(List<object> values) => throw new NotSupportedException();
        public void Add(object value) => throw new NotSupportedException();
        public void Add(string key, object value) => throw new NotSupportedException();
        public void Add(List<Tuple<string, object>> keyValues) => throw new NotSupportedException();
        public void Remove(string key) => throw new NotSupportedException();
        public T Get<T>(string key) where T : class => throw new NotSupportedException();
    }
}
