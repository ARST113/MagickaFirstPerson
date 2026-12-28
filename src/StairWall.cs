namespace MagickaFirstPerson
{
    internal static class StairWall
    {
        // sw_s6, root 1, stride 60. The top of the original bevel has a
        // continuous U along the curve. Directly above, every narrow quad
        // was given its own square 0..1 UV despite its 10.3 m height.
        internal static int Retile(float[] data)
        {
            if (data == null || data.Length != 1010*15) return 0;
            int changed = 0;
            // Only triangles 323..408 (vertices 641..812). Other surfaces
            // share the same positions, including the horizontal cap.
            for (int i=641*15; i<813*15; i+=15)
            {
                float y = data[i+1];
                if (!((y >= 11.22f && y <= 11.24f) || (y >= 21.51f && y <= 21.54f)) ||
                    (data[i+6] != 0f && data[i+6] != 1f) ||
                    (data[i+7] != 0f && data[i+7] != 1f)) continue;
                // The two courses share exactly the same 44 pairs of X and Z.
                // Match by position across the UV split, preserving each
                // course's slight slope, the wall normals and tangent frame.
                for (int j=0; j<data.Length; j+=15)
                {
                    if (j>=641*15 && j<813*15) continue;
                    if (data[j+1] < 11.22f || data[j+1] > 11.24f ||
                        data[j+7] < -.91f || data[j+7] > -.88f ||
                        data[i] != data[j] || data[i+2] != data[j+2]) continue;
                    data[i+6] = data[j+6];
                    data[i+7] = data[j+7] - (y-data[j+1])*.1931f;
                    ++changed;
                    break;
                }
            }
            return changed;
        }
    }
}
