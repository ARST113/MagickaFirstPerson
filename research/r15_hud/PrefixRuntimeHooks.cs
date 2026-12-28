        // Snapshot once for the eight native draws so a Shift edge cannot
        // change labels half way through a frame on another render channel.
        public static bool ShowUpperElementKeys()
        {
            return HudEnabled && sRemapped && LayeredSpells && SecondSpellLayer;
        }

        public static Vector4 ElementKeyColor(Vector4 color, int icon, bool upper, out int glyph)
        {
            glyph = icon;
            if (!upper) return color;
            // HUD atlas indices differ from KeyboardBindings. Borrow the
            // existing Q E R F texts below, leaving both rows of icons intact.
            switch (icon)
            {
                case 1: glyph = 4; break; // Water     <- Lightning
                case 6: glyph = 5; break; // Life      <- Arcane
                case 7: glyph = 0; break; // Shield    <- Earth
                case 2: glyph = 3; break; // Cold      <- Fire
                case 4: case 5: case 0: case 3: break;
                default: return color;
            }
            float gain = glyph == icon ? .50f : 1.12f;
            color.X *= gain;
            color.Y *= gain;
            color.Z *= gain;
            return color;
        }


