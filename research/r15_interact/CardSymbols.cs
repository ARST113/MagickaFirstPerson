// External symbols for compile-only checking of ControlCard.cs against XNA and stock metadata.
using Microsoft.Xna.Framework.Graphics;
using Magicka.GameLogic.Entities;
namespace MagickaFirstPerson {
    static class RuntimeHooks {
        public static bool Swapped, DialProfile, FpsLayout, ControlHelp, EscapePrompt, MagickPrompt;
        public static int AimCursor, SpellWheelView;
        public static Avatar HudAvatar;
    }
    static class CombatHud { public static void Draw(GraphicsDevice gd,SpriteBatch batch,Avatar player) {} }
    static class SpellDialView {
        public static void Dispose(){}
        public static void Draw(GraphicsDevice gd, SpriteBatch batch,Texture2D atlas,int wheel){}
    }
}
