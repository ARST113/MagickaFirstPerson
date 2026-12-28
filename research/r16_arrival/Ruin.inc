// ApplyState restores players in the existing room, without a new
        // ChangeScene. Defer aiming until the first local FPS update.
        private static volatile WeakReference sRuinCheckpoint;
        public static void RuinCheckpoint(PlayState state)
        {
            Magicka.Levels.GameScene hall = !sEnabled || state == null || state.Level == null ||
                state.GameType != GameType.Campaign ? null : state.Level.CurrentScene;
            sRuinCheckpoint = hall != null && (String.Equals(hall.Name,"ru_s2",StringComparison.OrdinalIgnoreCase) ||
                String.Equals(hall.Name,"ru_s3",StringComparison.OrdinalIgnoreCase)) ? new WeakReference(hall) : null;
        }
