private static class RuinGate
        {
            // The authored shot points at the threshold. During AvatarMove it
            // passes behind the eye, so continue down the same aisle instead.
            internal static void Passage(Magicka.Levels.GameScene hall, Vector3 eye, ref Vector3 focus)
            {
                Magicka.Levels.Triggers.Trigger opened;
                Matrix door, exit;
                if (!hall.Triggers.TryGetValue(-2074639088, out opened) || !opened.HasTriggered || // open_door
                    hall.LevelModel == null || !hall.TryGetLocator(1138417840, out door) || // camera_door
                    !hall.TryGetLocator(-1158854136, out exit)) return;
                Vector3 path = exit.Translation - door.Translation;
                path.Y = 0f;
                float length = path.Length();
                if (length > 4f && Vector3.Dot(eye - door.Translation, path) > -4f * length)
                    focus = eye + path - Vector3.Up * (.07f * length);
            }

            // Columns: startN, moveN, upperN, uppermoveN. Use the actual path
            // for each wizard rather than aiming at a waypoint we can overrun.
            private static readonly int[,] Marks = {
                { -1584551588, 1245816229, 2087971661, -704490953 },
                { -1584486052, 1245816230, 2088037197, -704556489 },
                { -1584682660, 1245816231, 2087840589, -704359881 },
                { -1584617124, 1245816232, 2087906125, -704425417 }
            };
            private static readonly Magicka.Levels.SpawnPoint Lower = new Magicka.Levels.SpawnPoint("ru_s2","start",true);
            private static readonly Magicka.Levels.SpawnPoint Upper = new Magicka.Levels.SpawnPoint("ru_s2","upper",true);
            private static readonly WeakReference seen = new WeakReference(null);

            // A frame can precede the first input tick. Consume the entry
            // once, before applying any mouse delta.
            internal static void Arrive(PlayState state, Avatar avatar)
            {
                if (state == null || state.GameType != GameType.Campaign || state.Level == null) return;
                Magicka.Levels.GameScene hall = state.Level.CurrentScene;
                Magicka.Levels.GameScene previous = seen.Target as Magicka.Levels.GameScene;
                if (hall == null || Object.ReferenceEquals(hall,previous)) return;
                if (!String.Equals(hall.Name,"ru_s2",StringComparison.OrdinalIgnoreCase))
                {
                    seen.Target = hall;
                    return;
                }
                if (avatar == null || avatar.Player == null || hall.LevelModel == null) return;
                Magicka.Levels.SpawnPoint entry = state.Level.NextSceneSpawnPoint;
                bool upper = entry.Equals(Upper);
                if (!upper && !entry.Equals(Lower)) { seen.Target = hall; return; } // checkpoint "move"
                int row = avatar.Player.ID, col = upper ? 2 : 0;
                Matrix start, move;
                if (row < 0 || row >= 4 || !hall.TryGetLocator(Marks[row,col],out start) ||
                    !hall.TryGetLocator(Marks[row,col+1],out move)) return;
                Vector3 path = move.Translation - start.Translation;
                Vector3 p = avatar.Position - start.Translation;
                // ChangeScene publishes its room before placing the party.
                if (!(Math.Abs(p.Y) < 3f && p.X*p.X+p.Z*p.Z < 81f &&
                    path.X*path.X+path.Z*path.Z > 1f)) return;
                seen.Target = hall;
                if (!avatar.IsInAEvent && (previous == null || !Object.ReferenceEquals(previous.Level,state.Level) ||
                    !String.Equals(previous.Name,upper ? "ru_s3" : "ru_s1",StringComparison.OrdinalIgnoreCase))) return;
                sYaw = (float)Math.Atan2(path.X,path.Z);
                sPitch = -.07f;
                sHaveYaw = true;
            }
        }
