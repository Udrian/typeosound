using TypeOEngine.Typedeaf.Core;
using TypeOEngine.Typedeaf.Core.Engine;
using TypeOEngine.Typedeaf.Sound;

namespace TypeOSoundTest;

public class SoundModuleTest
{
    [Fact]
    public void LoadModuleRegistersSoundModule()
    {
        var typeO = (TypeO)TypeO.Create<TestGame>("sound-test").LoadModule<SoundModule>();

        Assert.Single(typeO.Context.Modules.OfType<SoundModule>());
    }

    private class TestGame : Game
    {
        protected override void Initialize() { }
        protected override void Cleanup() { }
        public override void Update(double dt) { }
        public override void Draw() { }
    }
}
