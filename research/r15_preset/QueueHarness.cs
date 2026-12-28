// Test-only adapter. Check.ps1 fills in the pure queue operations from local
// analysis copies and omits the audio, achievement and particle side effects.
using System;
using System.Collections.Generic;

using Magicka;
using Magicka.GameLogic.Spells;



namespace Magicka
{
    [Flags] enum Elements { None=0,Earth=1,Water=2,Cold=4,Fire=8,Lightning=16,Arcane=32,Life=64,
                            Shield=128,Ice=256,Steam=512,Poison=1024,All=65535,PhysicalElements=257,Beams=96 }
    enum SpellType { Push,Spray,Projectile,Shield,Beam,Lightning,Magick }
    static class Defines { internal static Elements ElementFromIndex(int i){return (Elements)(1<<i);} }
    class StaticList<T>:List<T> {}
}
namespace Magicka.GameLogic.Spells
{
    struct Spell
    {
        // SPELL_BODY
    }
    class SpellManager
    {
        // MANAGER_BODY
    }
}
