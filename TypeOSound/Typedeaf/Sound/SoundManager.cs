using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Attributes;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Core.Engine.Interfaces;
using TypeOEngine.Typedeaf.Core.Entities;

namespace TypeOEngine.Typedeaf.Sound;

/// <summary>Owns and manages the lifetime of a parent's sound objects.</summary>
public sealed class SoundManager : TypeOObject, IHasParent
{
    [TypeOInject]
    private Context Context { get; set; }

    private readonly HashSet<Sound> Sounds = new();
    private readonly HashSet<Sound> PendingDestruction = new();
    private UpdateLoop UpdateLoop { get; set; }

    /// <inheritdoc/>
    public TypeOObject Parent { get; }

    internal SoundManager(TypeOObject parent)
    {
        if (parent is not Scene and not Entity and not Logic)
            throw new ArgumentException("Sounds require a scene, entity, or logic parent.", nameof(parent));
        Parent = parent;
    }

    /// <inheritdoc/>
    protected override void Initialize() => UpdateLoop = FindUpdateLoop(Parent);

    /// <inheritdoc/>
    protected override void Cleanup()
    {
        foreach (var sound in Sounds.ToArray())
            Destroy(sound);
    }

    /// <summary>Creates a sound owned by this manager's parent.</summary>
    public T Create<T>(string id = null) where T : Sound, new() => (T)Create(typeof(T), id);

    /// <summary>Creates a sound of the specified runtime type.</summary>
    public Sound Create(Type type, string id = null)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!Initialized || Parent.IsCleaningUp)
            throw new InvalidOperationException("The sound manager is not active.");
        if (!typeof(Sound).IsAssignableFrom(type) || type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null)
            throw new ArgumentException("The sound must be a concrete Sound type with a public parameterless constructor.", nameof(type));

        var sound = (Sound)Activator.CreateInstance(type);
        sound.Parent = Parent;
        Sounds.Add(sound);
        try
        {
            Context.InitializeObject(sound, Parent, id);
            if (PendingDestruction.Contains(sound))
                Destroy(sound);
            if (!Sounds.Contains(sound))
                throw new InvalidOperationException("The sound was destroyed during initialization.");
            UpdateLoop?.Push(sound);
            return sound;
        }
        catch
        {
            PendingDestruction.Remove(sound);
            if (Sounds.Remove(sound))
            {
                if (sound.Initialized) Context.CleanupObject(sound);
                else Context.DestroyObject(sound);
            }
            throw;
        }
    }

    /// <summary>Gets an owned sound by its full hierarchical identifier.</summary>
    public T GetSoundByID<T>(string id) where T : Sound =>
        Context.GetTypeOObjectByID<T>(id) is { } sound && Sounds.Contains(sound) &&
        !PendingDestruction.Contains(sound) ? sound : null;

    /// <summary>Destroys an owned sound.</summary>
    public void Destroy(Sound sound)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (!Sounds.Contains(sound))
            throw new InvalidOperationException("The sound is not owned by this manager.");
        if (!sound.Initialized)
        {
            PendingDestruction.Add(sound);
            return;
        }
        PendingDestruction.Remove(sound);
        Sounds.Remove(sound);
        UpdateLoop?.Pop(sound);
        Context.CleanupObject(sound);
    }

    /// <summary>Destroys all sounds owned by this manager.</summary>
    public void Clear()
    {
        foreach (var sound in Sounds.ToArray())
            Destroy(sound);
    }

    private static UpdateLoop FindUpdateLoop(TypeOObject parent) => parent switch
    {
        Scene scene => scene.UpdateLoop,
        Entity entity => entity.UpdateLoop,
        IHasParent child when child.Parent != null => FindUpdateLoop(child.Parent),
        _ => null
    };
}
