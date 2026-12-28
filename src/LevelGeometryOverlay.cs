using System;
using System.IO;
using Magicka.GameLogic.GameStates;
using Microsoft.Xna.Framework.Graphics;
using PolygonHead;

namespace MagickaFirstPerson
{
    internal static class LevelGeometryOverlay
    {
        private static readonly RenderResourceSlot<SceneEnclosureGeometry> slot =
            new RenderResourceSlot<SceneEnclosureGeometry>();
        private static SceneEnclosureGeometry lastQueued;
        private static readonly RenderResourceSlot<CastleDungeon> roomSlot =
            new RenderResourceSlot<CastleDungeon>();

        private static Magicka.Levels.GameScene queuedRoom;
        private static DataChannel queuedChannel;

        internal static bool HasRoom(Magicka.Levels.GameScene level, DataChannel channel)
        {
            return level != null && Object.ReferenceEquals(queuedRoom, level) && queuedChannel == channel;
        }

        private static void Trace(string message)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "MagickaFirstPerson.geometry.log"), DateTime.UtcNow.ToString("u") +
                    " " + message + Environment.NewLine);
            }
            catch { }
        }

        internal static void BeforeRender(Scene renderedScene, DataChannel channel, bool enabled,
            bool legacyEnabled, bool mirrorEnabled)
        {
            queuedRoom = null;
            PlayState state = GameStateManager.Instance.CurrentState as PlayState;
            // The game's current scene camera is updated in PlayState.UpdateMiscB
            // even during a cutscene.  Keep enclosures eligible when that same
            // camera still has the FPS pose; input and HUD activity are separate.
            // The caller must still explicitly enable reconstructed geometry.
            bool active = enabled && channel != DataChannel.None && state != null &&
                state.Initialized && !state.IsPaused && RuntimeHooks.RenderActive &&
                Object.ReferenceEquals(state.Scene, renderedScene) &&
                Object.ReferenceEquals(state.Camera, renderedScene.Camera) &&
                state.Level != null && state.Level.CurrentScene != null;
            if (active && mirrorEnabled && CastleDungeon.Matches(state.Level.CurrentScene))
            {
                Magicka.Levels.GameScene level = state.Level.CurrentScene;
                CastleDungeon room = roomSlot.Get(level, Magicka.Game.Instance.GraphicsDevice, true,
                    delegate {
                        CastleDungeon result = CastleDungeon.Create(level);
                        Trace(level.Name + " mirrored native wall and tiles ready");
                        return result;
                    });
                if (room != null)
                {
                    room.Queue(renderedScene, channel);
                    queuedChannel = channel;
                    queuedRoom = level;
                }
            }
            else roomSlot.Clear();
            if (!active || !legacyEnabled)
            {
                slot.Clear();
                if (lastQueued != null) Trace("ceiling released: FPS pose inactive, pause, menu, camera/scene changed or geometry disabled");
                lastQueued = null;
                return;
            }
            Magicka.Levels.GameScene scene = state.Level.CurrentScene;
            GraphicsDevice graphics = Magicka.Game.Instance.GraphicsDevice;
            SceneEnclosureGeometry ceiling = slot.Get(scene, graphics, true,
                delegate { return SceneEnclosureGeometry.TryCreate(scene, graphics); });
            if (ceiling != null)
            {
                ceiling.Queue(renderedScene, channel);
                if (!Object.ReferenceEquals(lastQueued, ceiling))
                    Trace("enclosure queued: scene=" + scene.Name + " channel=" + channel + " meshes=" + ceiling.MeshCount + " triangles=" + ceiling.TriangleCount);
                lastQueued = ceiling;
            }
        }
    }
}
