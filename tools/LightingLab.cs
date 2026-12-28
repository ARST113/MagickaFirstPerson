// Only linked by build.ps1 -LightingLab. Change one variable at a time
// in the running QA copy without restarting the campaign or moving the player.
using System;
using System.IO;
using Microsoft.Xna.Framework.Graphics;

namespace MagickaFirstPerson
{
    internal static class LightingLab
    {
        private static int lastTick;
        // bit 0: old far plane, bit 1: both sides of world, 2/3: reverse point/spot
        // culling, bit 4: disable culling for those lights (diagnostic only).
        private static volatile int mode;
        public static float FarPlane { get { return (mode & 1) != 0 ? 750f : 500f; } }
        public static bool TwoSided { get { return (mode & 2) != 0; } }
        public static bool RoomEnabled { get { return (mode & 32) != 0; } }
        public static float Fill { get { return ((mode >> 6) & 7) * .07f; } }
        public static CullMode Volume(bool spot, CullMode saved)
        {
            if ((mode & 16) != 0) return CullMode.None;
            return (mode & (spot ? 8 : 4)) != 0 ? CullMode.CullClockwiseFace : saved;
        }
        public static void Poll()
        {
            int now = Environment.TickCount;
            if (unchecked((uint)(now-lastTick)) < 250) return;
            lastTick = now;
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lighting-lab.txt");
                int next;
                if (File.Exists(path) && Int32.TryParse(File.ReadAllText(path).Trim(), out next))
                    mode = next;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
