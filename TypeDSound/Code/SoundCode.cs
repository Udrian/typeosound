using TypeD.Code;
using TypeD.Models.Data;
using TypeDCore.Code;
using RuntimeSoundComponent = TypeOEngine.Typedeaf.Sound.Sound;

namespace TypeDSound.Code;

/// <summary>Generates code while preserving the runtime sound lifecycle.</summary>
public sealed class SoundCode(Component component) : EventComponentCode(component)
{
    /// <inheritdoc/>
    public override Type TypeOBaseType => typeof(RuntimeSoundComponent);

    /// <inheritdoc/>
    protected override void InitClass()
    {
        AddFunction(new Function(IsBaseComponentType
            ? "protected virtual void InternalInitialize()" : "protected override void InternalInitialize()", () =>
        {
            if (!IsBaseComponentType) Writer.AddLine("base.InternalInitialize();");
        }));
        AddFunction(new Function("public override void Update(double dt)", () => Writer.AddLine("base.Update(dt);")));
        AddFunction(new Function("protected override void Cleanup()", () => Writer.AddLine("base.Cleanup();")));
    }

    /// <inheritdoc/>
    protected override void InitTypeDClass()
    {
        AddFunction(new Function("protected override void Initialize()", () =>
        {
            Writer.AddLine("base.Initialize();");
            TypeDInitializeCode();
            if (IsBaseComponentType) Writer.AddLine("InternalInitialize();");
        }));
    }
}
