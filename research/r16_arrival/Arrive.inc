// Columns: startN, moveN, upperN, uppermoveN, backN, movebackN.
            private static readonly int[,] Marks = {
                { -1584551588, 1245816229, 2087971661, -704490953, -26046273, 1168049843 },
                { -1584486052, 1245816230, 2088037197, -704556489, -26046274, 1168049842 },
                { -1584682660, 1245816231, 2087840589, -704359881, -26046275, 1168049841 },
                { -1584617124, 1245816232, 2087906125, -704425417, -26046276, 1168049840 }
            };
            private static readonly Magicka.Levels.SpawnPoint Lower = new Magicka.Levels.SpawnPoint("ru_s2","start",true);
            private static readonly Magicka.Levels.SpawnPoint Upper = new Magicka.Levels.SpawnPoint("ru_s2","upper",true);
            private static readonly Magicka.Levels.SpawnPoint Bridge = new Magicka.Levels.SpawnPoint("ru_s3","start",true);
            private static readonly Magicka.Levels.SpawnPoint Back = new Magicka.Levels.SpawnPoint("ru_s3","back",true);
            private static readonly WeakReference seen = new WeakReference(null);

            // A frame can precede the first input tick. Consume the entry
            // once, before applying any mouse delta.
            internal static void Arrive(PlayState state, Avatar avatar)
            {
                if (state == null || state.GameType != GameType.Campaign || state.Level == null) return;
                Magicka.Levels.GameScene hall = state.Level.CurrentScene;
                Magicka.Levels.GameScene previous = seen.Target as Magicka.Levels.GameScene;
                if (hall == null) return;
                WeakReference pending = sRuinCheckpoint;
                bool restored = pending != null && Object.ReferenceEquals(pending.Target,hall);
                if (pending != null && !restored) sRuinCheckpoint = null;
                if (!restored && Object.ReferenceEquals(hall,previous)) return;
                bool bridge = String.Equals(hall.Name,"ru_s3",StringComparison.OrdinalIgnoreCase);
                if (!bridge && !String.Equals(hall.Name,"ru_s2",StringComparison.OrdinalIgnoreCase))
                {
                    seen.Target = hall;
                    return;
                }
                if (avatar == null || avatar.Player == null || hall.LevelModel == null) return;
                int row = avatar.Player.ID, col = 0;
                string origin = bridge ? "ru_s2" : "ru_s1";
                if (restored)
                {
                    // A checkpoint restores moveN, even if the last entry was
                    // upper or back. Never infer a restart from death alone.
                    sRuinCheckpoint = null;
                    seen.Target = hall;
                }
                else
                {
                    Magicka.Levels.SpawnPoint entry = state.Level.NextSceneSpawnPoint;
                    if (bridge && entry.Equals(Back)) { col = 4; origin = "ru_s3s"; }
                    else if (!bridge && entry.Equals(Upper)) { col = 2; origin = "ru_s3"; }
                    else if (!entry.Equals(bridge ? Bridge : Lower)) { seen.Target = hall; return; }
                }
                Matrix start, move;
                if (row < 0 || row >= 4 || !hall.TryGetLocator(Marks[row,col],out start) ||
                    !hall.TryGetLocator(Marks[row,col+1],out move)) return;
                Vector3 path = move.Translation - start.Translation;
                Vector3 p = avatar.Position - (restored ? move.Translation : start.Translation);
                // ChangeScene publishes its room before placing the party.
                if (!(Math.Abs(p.Y) < 3f && p.X*p.X+p.Z*p.Z < (restored ? .25f : 81f) &&
                    path.X*path.X+path.Z*path.Z > 1f)) return;
                seen.Target = hall;
                if (!restored && !avatar.IsInAEvent && (previous == null || !Object.ReferenceEquals(previous.Level,state.Level) ||
                    !String.Equals(previous.Name,origin,StringComparison.OrdinalIgnoreCase))) return;
                sYaw = (float)Math.Atan2(path.X,path.Z);
                sPitch = -.07f;
                sHaveYaw = true;
            }
