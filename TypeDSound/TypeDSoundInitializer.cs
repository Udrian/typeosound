using System.IO;
using TypeD;
using TypeD.Models.Data;
using TypeD.Models.Interfaces;
using TypeD.Models.Data.Hooks;
using TypeD.Models.Providers.Interfaces;
using TypeDCore.Models.Data.Hooks;
using TypeDSound.Components;
using TypeDSound.Models.Data;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound.Contents;
using TypeOEngine.Typedeaf.Sound;
using Module = TypeOEngine.Typedeaf.Core.Engine.Module;
using EditorSoundComponent = TypeDSound.Components.SoundComponent;
using RuntimeSound = TypeOEngine.Typedeaf.Sound.Sound;
using AudioContent = TypeOEngine.Typedeaf.Sound.Contents.Sound;

namespace TypeDSound;

/// <summary>Entry point for TypeOSound editor integration.</summary>
public class TypeDSoundInitializer : TypeDModuleInitializer
{
    private IContentProvider ContentProvider { get; set; }
    private IComponentProvider ComponentProvider { get; set; }
    private IHookModel HookModel { get; set; }
    private SoundPreview Preview { get; set; }
    private Action<ContentPreviewHook> PreviewHook { get; set; }

    /// <inheritdoc/>
    public override void Initializer(Project project)
    {
        ContentProvider = Resources.Get<IContentProvider>();
        ContentProvider.AddSupportedContentType<SoundContent, AudioContent, TKSound>("wav", "sound.png");
        ContentProvider.AddSupportedContentType<SoundContent, AudioContent, TKSound>("ogg", "sound.png");
        ContentProvider.AddSupportedContentType<SoundContent, AudioContent, TKSound>("mp3", "sound.png");
        ComponentProvider = Resources.Get<IComponentProvider>();
        ComponentProvider.AddBaseTypeComponent(EditorSoundComponent.Create());
        HookModel = Resources.Get<IHookModel>();
        Preview = new SoundPreview(Resources.Get<ILogModel>());
        PreviewHook = Preview.CreatePreview;
        HookModel.AddHook(PreviewHook);
        HookModel.AddHook<ViewerModulesHook>(AddViewerModule);
        HookModel.AddHook<ChildrenFilterHook>(SoundComponentTemplate.FilterChildren);
        HookModel.AddHook<ViewerObjectCreateHook>(CreateSound);
        HookModel.AddHook<ViewerObjectRemoveHook>(RemoveSound);
        HookModel.AddHook<ViewerClearingHook>(ClearSounds);

        if (!string.IsNullOrEmpty(project?.Location))
            Resources.Get<IIconModel>().AddDefaultIconsPath(Path.Combine(project.ProjectModuleEditorContentPath, "Assets", "Icons"));
    }

    /// <inheritdoc/>
    public override void Uninitializer()
    {
        ContentProvider.RemoveSupportedContentType<SoundContent>("wav");
        ContentProvider.RemoveSupportedContentType<SoundContent>("ogg");
        ContentProvider.RemoveSupportedContentType<SoundContent>("mp3");
        ComponentProvider.RemoveBaseTypeComponent(EditorSoundComponent.Create());
        HookModel.RemoveHook<ViewerModulesHook>(AddViewerModule);
        HookModel.RemoveHook<ChildrenFilterHook>(SoundComponentTemplate.FilterChildren);
        HookModel.RemoveHook<ViewerObjectCreateHook>(CreateSound);
        HookModel.RemoveHook<ViewerObjectRemoveHook>(RemoveSound);
        HookModel.RemoveHook<ViewerClearingHook>(ClearSounds);
        HookModel.RemoveHook(PreviewHook);
        Preview.Dispose();
    }

    private static void AddViewerModule(ViewerModulesHook hook) =>
        hook.Modules.Add(new Tuple<Module, ModuleOption>(new SoundModule(), new SoundModuleOption()));

    private static void CreateSound(ViewerObjectCreateHook hook)
    {
        if (hook.Component.IsBasedOn(typeof(RuntimeSound)))
            hook.Result = hook.Context.GetOrCreateInjection<SoundManager>(hook.Parent).Create(hook.RuntimeType, hook.Component.ID);
    }

    private static void RemoveSound(ViewerObjectRemoveHook hook)
    {
        if (hook.Object is RuntimeSound sound)
        {
            var manager = hook.Context.GetInjection<SoundManager>(sound.Parent)
                ?? throw new InvalidOperationException("The sound's manager is unavailable.");
            manager.Destroy(sound);
            hook.Handled = true;
        }
    }

    private static void ClearSounds(ViewerClearingHook hook)
    {
        var scene = hook.Context.Game.Scenes.CurrentScene;
        if (scene != null) hook.Context.GetInjection<SoundManager>(scene)?.Clear();
    }
}
