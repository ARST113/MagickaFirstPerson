namespace MagickaFirstPerson {
    internal static class RuntimeHooks { public static bool RenderActive {get{return true;}} }
    internal static class LevelGeometryOverlay { internal static bool HasRoom(Magicka.Levels.GameScene level, PolygonHead.DataChannel channel){return true;} }
}