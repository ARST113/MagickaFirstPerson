        // Native bars and floating numbers project their anchors even when W is
        // negative. Filter only this draw's scratch batch. Retain the source
        // channel so turning around or leaving FPS can reveal it immediately.
        public static int VisibleWorldIndicators(ref Matrix viewProjection, int requested,
            int first, int total, Vector3[] world, Vector3[] scales, Vector4[] colors,
            Vector2[] details, Vector3[] bars, Vector2[] numbers)
        {
            if (!RenderActive || !sRemapped || (viewProjection.M14 == 0f &&
                viewProjection.M24 == 0f && viewProjection.M34 == 0f)) return requested;

            // The native last batch can copy inactive slots past the live count.
            int count = Math.Min(requested, total - first);
            int visible = 0;
            for (int i = 0; i < count; ++i)
            {
                Vector4 clip;
                Vector4.Transform(ref world[first + i], ref viewProjection, out clip);
                // XNA depth is [0, W]. Keep labels that straddle a screen edge.
                if (!(clip.W > 0f && clip.Z >= 0f && clip.Z <= clip.W)) continue;
                if (visible != i)
                {
                    if (bars != null) bars[visible] = bars[i];
                    else numbers[visible] = numbers[i];
                    scales[visible] = scales[i];
                    colors[visible] = colors[i];
                    details[visible] = details[i];
                }
                ++visible;
            }
            return visible;
        }


