using TypeD.Components;
using TypeD.Helpers;
using TypeD.Models.Data;
using TypeDSound.Code;
using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Core.Entities;
using TypeOEngine.Typedeaf.Core.Interfaces;
using RuntimeSoundComponent = TypeOEngine.Typedeaf.Sound.Sound;
using TypeD.Models.Data.Hooks;

namespace TypeDSound.Components;

/// <summary>Creates the editor component for sound playback.</summary>
public static class SoundComponent
{
    /// <summary>Creates a sound component definition.</summary>
    public static Component Create() => new()
    {
        ClassName = typeof(RuntimeSoundComponent).Name,
        Namespace = typeof(RuntimeSoundComponent).Namespace,
        Template = new SoundComponentTemplate(),
        Interfaces = new() { typeof(IUpdatable) },
        Icon = "sound.png"
    };
}

/// <summary>Places sound components under scenes, entities, or logic.</summary>
public sealed class SoundComponentTemplate : ComponentTemplate<SoundCode>
{
    internal static void FilterChildren(ChildrenFilterHook hook)
    {
        if (hook.Parent != null && (hook.Parent.IsBasedOn(typeof(Scene)) ||
            hook.Parent.IsBasedOn(typeof(Entity)) || hook.Parent.IsBasedOn(typeof(Logic))))
            hook.Filter.Filters += $"{typeof(RuntimeSoundComponent).FullName};";
    }

    /// <inheritdoc/>
    public override bool CanHaveChildren => false;
    /// <inheritdoc/>
    public override bool SupportsInstanceCreation => true;
    /// <inheritdoc/>
    public override string ParentInjectionType => typeof(TypeOEngine.Typedeaf.Sound.SoundManager).FullName;
    private static string Manager(string parent) =>
        $"{parent}.OwningContext.GetOrCreateInjection<global::TypeOEngine.Typedeaf.Sound.SoundManager>({parent})";
    /// <inheritdoc/>
    public override string GetInstanceCreationCode(Component instance, string parentExpression, string idExpression) =>
        $"{Manager(parentExpression)}.Create<global::{instance.FullName}>({idExpression})";
    /// <inheritdoc/>
    public override string GetInstanceLookupCode(Component instance, string parentExpression, string pathExpression) =>
        $"{Manager(parentExpression)}.GetSoundByID<global::{instance.FullName}>({pathExpression})";
    /// <inheritdoc/>
    public override string GetInstanceRemovalCode(Component instance, string parentExpression, string instanceExpression) =>
        $"if ({instanceExpression} != null) {Manager(parentExpression)}.Destroy({instanceExpression});";
    /// <inheritdoc/>
    public override void ChildrenFilter(FilterHelper filter) => filter.ExcludeAll = true;
    /// <inheritdoc/>
    public override bool CanAddToParent(Component parent) => parent != null &&
        (parent.IsBasedOn(typeof(Scene)) || parent.IsBasedOn(typeof(Entity)) || parent.IsBasedOn(typeof(Logic)));
}
