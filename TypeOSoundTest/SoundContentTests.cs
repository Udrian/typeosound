using Avalonia;
using Avalonia.Headless;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using TypeD;
using TypeD.Code;
using TypeD.Components;
using TypeD.Helpers;
using TypeD.Models;
using TypeD.Models.Data;
using TypeD.Models.Data.Hooks;
using TypeD.Models.Interfaces;
using TypeD.Models.Providers.Interfaces;
using TypeDCore.Models.Data.Hooks;
using TypeDCore.Components;
using TypeDCore.Code.Scene;
using TypeDCore.Code.Entity;
using TypeDCore.Code.Logic;
using TypeD.ViewModel;
using TypeDSound;
using TypeDSound.Code;
using TypeDSound.Components;
using TypeDSound.Models.Data;
using TypeOEngine.Typedeaf.Sound;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Core.Engine.Events;
using TypeOEngine.Typedeaf.Sound.Contents;
using RuntimeSoundComponent = TypeOEngine.Typedeaf.Sound.Sound;
using AudioContent = TypeOEngine.Typedeaf.Sound.Contents.Sound;
using EditorSoundComponent = TypeDSound.Components.SoundComponent;

namespace TypeOSoundTest;

[Collection("Audio and headless")]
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
                var componentType = typeof(Content).Assembly.GetType("TypeD.Models.Providers.ComponentProvider", throwOnError: true)!;
                var components = (IComponentProvider)Activator.CreateInstance(componentType)!;
                var hookType = typeof(Content).Assembly.GetType("TypeD.Models.HookModel", throwOnError: true)!;
                var hooks = (IHookModel)Activator.CreateInstance(hookType)!;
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
                var resources = new TestResources(provider, icons, components, hooks);
                components.Init(resources);
                typeof(TypeDModuleInitializer).GetProperty(nameof(TypeDModuleInitializer.Resources))!
                    .SetValue(initializer, resources);

                initializer.Initializer(project);
                Assert.Single(components.GetBaseTypeComponents(), component => component.FullName == typeof(RuntimeSoundComponent).FullName);
                var previewPath = Path.Combine(directory, "effect.WAV");
                Assert.IsType<Avalonia.Controls.MenuItem>(hooks.Shoot(new ContentPreviewHook
                {
                    Presentation = ContentPreviewPresentation.Menu, GetPath = () => previewPath
                }).Result);
                Assert.IsType<Avalonia.Controls.Button>(hooks.Shoot(new ContentPreviewHook
                {
                    Presentation = ContentPreviewPresentation.Inline, ContentType = typeof(AudioContent), GetPath = () => previewPath
                }).Result);
                Assert.IsType<Avalonia.Controls.Grid>(hooks.Shoot(new ContentPreviewHook
                {
                    Presentation = ContentPreviewPresentation.Selector, GetPath = () => previewPath
                }).Result);
                Assert.Null(hooks.Shoot(new ContentPreviewHook
                {
                    Presentation = ContentPreviewPresentation.Menu, GetPath = () => "image.png"
                }).Result);
                var previousResources = ViewModelBase.ResourceModel;
                typeof(ViewModelBase).GetProperty(nameof(ViewModelBase.ResourceModel))!.SetValue(null, resources);
                try
                {
                    var sound = EditorSoundComponent.Create();
                    var source = CoreComponent.SceneComponent();
                    source.Children.Add(sound);
                    typeof(Component).GetProperty(nameof(Component.ParentComponent))!.SetValue(sound, source);
                    foreach (var parent in new[] { CoreComponent.SceneComponent(), CoreComponent.EntityComponent(), CoreComponent.LogicComponent() })
                    {
                        typeof(ComponentTemplate).GetProperty(nameof(ComponentTemplate.Component))!.SetValue(parent.Template, parent);
                        Assert.True(sound.Template.CanAddToParent(parent));
                        var filter = new FilterHelper();
                        parent.FilterChildren(filter);
                        Assert.False(filter.Filter(sound.FullName));
                        Assert.True(parent.Template.CanAddChild(sound));
                        Assert.True(ComponentMoveRules.TryResolve(sound, parent, MovePosition.Child, out _, out _));
                        Action<ChildrenFilterHook> exclude = hook => hook.Filter.Exclude += sound.FullName + ";";
                        hooks.AddHook(exclude);
                        Assert.False(ComponentMoveRules.TryResolve(sound, parent, MovePosition.Child, out _, out _));
                        hooks.RemoveHook(exclude);
                    }
                    var game = CoreComponent.GameComponent();
                    Assert.False(sound.Template.CanAddToParent(game));
                    var gameFilter = new FilterHelper();
                    game.FilterChildren(gameFilter);
                    Assert.True(gameFilter.Filter(sound.FullName));
                    Assert.False(sound.Template.CanAddToParent(CoreComponent.DrawableComponent()));
                }
                finally
                {
                    typeof(ViewModelBase).GetProperty(nameof(ViewModelBase.ResourceModel))!.SetValue(null, previousResources);
                }
                Assert.Single(hooks.Shoot(new ViewerModulesHook()).Modules, module => module.Item1 is SoundModule);
                var runtime = (TypeO)TypeO.Create<AudioContentTests.AudioTestGame>("viewer-sound").LoadModule<SoundModule>();
                try
                {
                    runtime.Start();
                    var scene = runtime.Context.Game.Scenes.SetScene<AudioContentTests.AudioTestScene>();
                    var definition = EditorSoundComponent.Create();
                    definition.ID = "sound";
                    var create = hooks.Shoot(new ViewerObjectCreateHook
                    {
                        Context = runtime.Context, Component = definition, RuntimeType = typeof(RuntimeSoundComponent), Parent = scene
                    });
                    var live = Assert.IsType<RuntimeSoundComponent>(create.Result);
                    Assert.True(hooks.Shoot(new ViewerObjectRemoveHook { Context = runtime.Context, Object = live }).Handled);
                    Assert.False(live.Initialized);
                    live = Assert.IsType<RuntimeSoundComponent>(hooks.Shoot(new ViewerObjectCreateHook
                    {
                        Context = runtime.Context, Component = definition, RuntimeType = typeof(RuntimeSoundComponent), Parent = scene
                    }).Result);
                    hooks.Shoot(new ViewerClearingHook { Context = runtime.Context });
                    Assert.False(live.Initialized);
                }
                finally
                {
                    if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
                }
                Assert.Contains(iconFolder, icons.ListDefaultIconsPaths());
                icons.Sync(project);
                Assert.True(File.Exists(Path.Combine(project.ProjectIconsPath, "sound.png")));
                foreach (var extension in new[] { "wav", "ogg", "mp3" })
                {
                    var association = provider.GetAssociation(extension);
                    Assert.NotNull(association);
                    Assert.Equal(typeof(SoundContent), association.EditorType);
                    Assert.Equal(typeof(AudioContent), association.EngineBaseType);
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
                Assert.Null(hooks.Shoot(new ContentPreviewHook
                {
                    Presentation = ContentPreviewPresentation.Menu, GetPath = () => previewPath
                }).Result);
                var removedFilter = new FilterHelper();
                hooks.Shoot(new ChildrenFilterHook { Parent = CoreComponent.SceneComponent(), Filter = removedFilter });
                Assert.DoesNotContain(typeof(RuntimeSoundComponent).FullName!, removedFilter.Filters);
                Assert.DoesNotContain(components.GetBaseTypeComponents(), component => component.FullName == typeof(RuntimeSoundComponent).FullName);
                Assert.Empty(hooks.Shoot(new ViewerModulesHook()).Modules);
                foreach (var extension in new[] { "wav", "ogg", "mp3" })
                {
                    Assert.Null(provider.GetAssociation(extension));
                    Assert.Null(provider.GetIcon(extension));
                    var path = Path.Combine(directory, $"sample.{extension.ToUpperInvariant()}");
                    Assert.IsType<Content>(await provider.GetContentAsync(path));
                }

                initializer.Initializer(project);
                Assert.Equal(3, provider.GetAssociationsForEngineType(typeof(AudioContent)).Count);
                Assert.Single(hooks.Shoot(new ViewerModulesHook()).Modules);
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

    [Fact]
    public void SoundComponent_GeneratesRuntimeLifecycleAndExposesPlaybackEvents()
    {
        var dtoType = typeof(Content).Assembly.GetType("TypeD.Models.DTO.ProjectDTO", throwOnError: true)!;
        var project = (Project)Activator.CreateInstance(typeof(Project),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, [Path.GetTempPath(), Activator.CreateInstance(dtoType)!], null)!;
        var component = new Component
        {
            ClassName = "Effect",
            Namespace = "Game",
            BaseInheritedComponent = EditorSoundComponent.Create()
        };
        var code = new SoundCode(component);
        typeof(Codalyzer).GetProperty(nameof(Codalyzer.Project))!.SetValue(code, project);
        code.Init();
        code.Generate();
        var baseFile = (Codalyzer.CodeFile)typeof(Codalyzer).GetProperty("BaseFile",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(code)!;
        var typeDFile = (Codalyzer.CodeFile)typeof(TypeDCodalyzer).GetProperty("TypeDFile",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(code)!;
        Assert.Contains("base.Initialize();", typeDFile.Output.ToString());
        Assert.Contains("base.Update(dt);", baseFile.Output.ToString());
        Assert.Contains("base.Cleanup();", baseFile.Output.ToString());
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Concat(AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
                .Select(assembly => assembly.Location))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("GeneratedSoundComponent",
            [CSharpSyntaxTree.ParseText(baseFile.Output.ToString()), CSharpSyntaxTree.ParseText(typeDFile.Output.ToString())],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
        Assert.Equal(typeof(TypeOEngine.Typedeaf.Core.Engine.TypeOObject), typeof(RuntimeSoundComponent).BaseType);
        Assert.Equal(typeof(double), typeof(RuntimeSoundComponent).GetProperty(nameof(RuntimeSoundComponent.Volume))!.PropertyType);
        Assert.Equal(typeof(double), typeof(RuntimeSoundComponent).GetProperty(nameof(RuntimeSoundComponent.Pitch))!.PropertyType);
        var inputs = EventInput.GetDefinitions(typeof(RuntimeSoundComponent)).Select(input => input.Name).ToArray();
        Assert.Contains("Play", inputs);
        Assert.Contains("Stop", inputs);
        Assert.Contains("Pause", inputs);
        Assert.Contains("Unpause", inputs);
        Assert.Contains("Resume", inputs);
        var signals = EventSignal.GetDefinitions(typeof(RuntimeSoundComponent)).Select(signal => signal.Name).ToArray();
        Assert.Contains("OnComplete", signals);
        Assert.Contains("OnPlay", signals);
    }

    [Theory]
    [InlineData("scene")]
    [InlineData("entity")]
    [InlineData("logic")]
    public void ParentWithSound_GeneratesCompilableServiceOwnedChild(string parentKind)
    {
        var dtoType = typeof(Content).Assembly.GetType("TypeD.Models.DTO.ProjectDTO", throwOnError: true)!;
        var project = (Project)Activator.CreateInstance(typeof(Project),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            null, [Path.GetTempPath(), Activator.CreateInstance(dtoType)!], null)!;
        var sound = new Component { ClassName = "Effect", Namespace = "Game", BaseInheritedComponent = EditorSoundComponent.Create(), Public = true, ID = "sound" };
        var parent = new Component
        {
            ClassName = "Parent",
            Namespace = "Game",
            BaseInheritedComponent = parentKind switch
            {
                "scene" => CoreComponent.SceneComponent(),
                "entity" => CoreComponent.EntityComponent(),
                _ => CoreComponent.LogicComponent()
            }
        };
        parent.Children.Add(sound);
        parent.EventGraph.Connections.Add(new EventConnection
        {
            Source = "sound", Signal = "OnPlay", EventType = typeof(TypeOEvent).FullName,
            Target = "sound", Input = "Stop"
        });
        var soundCode = new SoundCode(sound);
        TypeDCodalyzer parentCode = parentKind switch
        {
            "scene" => new SceneCode(parent),
            "entity" => new EntityCode(parent),
            _ => new LogicCode(parent)
        };
        var sources = new List<string>();
        foreach (var code in new TypeDCodalyzer[] { soundCode, parentCode })
        {
            typeof(Codalyzer).GetProperty(nameof(Codalyzer.Project))!.SetValue(code, project);
            code.Init();
            code.Generate();
            foreach (var name in new[] { "BaseFile", "TypeDFile" })
            {
                var file = (Codalyzer.CodeFile)code.GetType().GetProperty(name,
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(code)!;
                sources.Add(file.Output.ToString());
            }
        }
        Assert.Contains("Create<global::Game.Effect>", string.Join(Environment.NewLine, sources));
        Assert.Contains("global::TypeOEngine.Typedeaf.Sound.SoundManager __typeDInjection", string.Join(Environment.NewLine, sources));
        Assert.Contains("GetSoundByID<global::Game.Effect>", string.Join(Environment.NewLine, sources));
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Concat(AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
                .Select(assembly => assembly.Location))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("GeneratedParentWithSound_" + Guid.NewGuid().ToString("N"),
            sources.Select(source => CSharpSyntaxTree.ParseText(source)), references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
        using var output = new MemoryStream();
        var emitted = compilation.Emit(output);
        Assert.True(emitted.Success, string.Join(Environment.NewLine, emitted.Diagnostics));
        var parentType = System.Reflection.Assembly.Load(output.ToArray()).GetType("Game.Parent", throwOnError: true)!;
        var runtime = (TypeO)TypeO.Create<AudioContentTests.AudioTestGame>("generated-sound").LoadModule<SoundModule>();
        try
        {
            runtime.Start();
            var scene = runtime.Context.Game.Scenes.SetScene<AudioContentTests.AudioTestScene>();
            TypeOObject liveParent = parentKind switch
            {
                "scene" => runtime.Context.Game.Scenes.SetScene(parentType),
                "entity" => scene.Entities.Create(parentType, "parent"),
                _ => scene.Logics.Create(parentType, "parent")
            };
            var manager = runtime.Context.GetInjection<SoundManager>(liveParent);
            Assert.NotNull(manager);
            Assert.Same(manager, parentType.GetProperty("__typeDInjection0",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(liveParent));
            var path = ((liveParent as TypeOEngine.Typedeaf.Core.Engine.Interfaces.IHasParent)?.FullParentPath ?? "") + liveParent.ID + "/sound";
            var liveSound = manager.GetSoundByID<RuntimeSoundComponent>(path);
            Assert.NotNull(liveSound);
            Assert.Same(runtime.Context.Game.ContentLoader, liveSound.ContentLoader);
        }
        finally
        {
            if (runtime.Context.Game.Initialized) runtime.Context.Cleanup();
        }
    }

    private sealed class TestResources(IContentProvider provider, IIconModel icons, IComponentProvider components, IHookModel hooks) : IResourceModel
    {
        public T Get<T>() where T : class => (provider as T ?? icons as T ?? components as T ?? hooks as T)!;
        public void Init(IResourceModel resourceModel) => throw new NotSupportedException();
        public void Add(List<object> values) => throw new NotSupportedException();
        public void Add(object value) => throw new NotSupportedException();
        public void Add(string key, object value) => throw new NotSupportedException();
        public void Add(List<Tuple<string, object>> keyValues) => throw new NotSupportedException();
        public void Remove(string key) => throw new NotSupportedException();
        public T Get<T>(string key) where T : class => throw new NotSupportedException();
    }
}
