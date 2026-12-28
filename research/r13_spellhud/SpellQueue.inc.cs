        // IconRenderer already owns the live HUD atlas. Never load, copy or dispose it.
        private static readonly System.Reflection.FieldInfo QueueAtlasField =
            typeof(Magicka.GameLogic.UI.IconRenderer).GetField("mHUDTexture",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        private static readonly int[] queuePulseAt = new int[5];
        private static int queuePrevious;

        private static void DrawSpellQueue(GraphicsDevice device, SpriteBatch sprites,
            Magicka.GameLogic.Entities.Avatar avatar)
        {
            if (avatar == null || avatar.Dead || QueueAtlasField == null) return;
            Magicka.GameLogic.Player player = avatar.Player;
            if (player == null || player.IsNetworkGamer ||
                !Object.ReferenceEquals(player.Avatar, avatar) || player.IconRenderer == null) return;

            // Read the resolved slots, including repeats, Ice and Steam. Each
            // nibble stores one atlas index plus one. Zero means no queued slot.
            Magicka.StaticList<Magicka.GameLogic.Spells.Spell> queue = avatar.SpellQueue;
            int count = queue == null ? 0 : queue.Count;
            if (count < 1 || count > 5) { queuePrevious = 0; return; }
            int packed = 0;
            try
            {
                for (int i = 0; i < count; ++i)
                {
                    Magicka.Elements element = queue[i].Element;
                    int bits = (int)element;
                    // All is a transient token for a committed magick.
                    // Only the first two atlas rows contain castable elements.
                    if (bits <= 0 || bits > (int)Magicka.Elements.Steam ||
                        (bits & (bits - 1)) != 0) { queuePrevious = 0; return; }
                    packed |= (Magicka.Defines.ElementIndex(element) + 1) << (4 * i);
                }
                // A cast or merge can race this render-thread snapshot.
                if (queue.Count != count) return;
                for (int j = 0; j < count; ++j)
                    if ((int)queue[j].Element != (1 << (((packed >> (4*j)) & 15) - 1))) return;
            }
            catch (IndexOutOfRangeException) { return; }

            Texture2D atlas = QueueAtlasField.GetValue(null) as Texture2D;
            if (atlas == null || atlas.IsDisposed || atlas.GraphicsDevice != device ||
                atlas.Width < 250 || atlas.Height < 254) return;
            int w = device.Viewport.Width, h = device.Viewport.Height;
            if (w < 1 || h < 1) return;
            int side = Math.Max(1, (int)(Math.Min(w * .039f, h * .056f) + .5f));
            int step = side + Math.Max(1, (side + 6) / 12);
            // Leave room for non-blocking fairy dialogue at the bottom.
            int centerY = (int)(h * .785f + .5f);
            int now = Environment.TickCount;
            for (int i = 0; i < count; ++i)
            {
                int offset = 4 * i;
                int tile = ((packed >> offset) & 15) - 1;
                if (((packed ^ queuePrevious) & (15 << offset)) != 0) queuePulseAt[i] = now;
                uint age = unchecked((uint)(now - queuePulseAt[i]));
                int size = side;
                if (age < 140u) size += (int)(side * .08f * (1f - age / 140f) + .5f);
                int x = (w - (count - 1) * step - size) / 2 + i * step;
                Rectangle dest = new Rectangle(x, centerY - size / 2, size, size);
                Rectangle src = new Rectangle(50 * (tile % 5), 156 + 49 * (tile / 5), 50, 49);
                sprites.Draw(atlas, dest, src, Color.White);
            }
            queuePrevious = packed;
        }
