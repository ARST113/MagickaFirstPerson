        // Project a continuous strip of this mine's cliff, retaining the lateral
        // relief, UVs and stone blend from the original render buffers. The X
        // coordinate is the residual from the local wall plane. Y and Z cover
        // the measured unbroken part of the strip, normalized to [-1,1].
        private sealed class MineBand
        {
            private readonly BiTreeRootNode cliff;
            private readonly int[] spans;
            private readonly Matrix local;
            private readonly Vector3 extent;
            internal readonly System.Collections.Generic.List<Surface> Pieces =
                new System.Collections.Generic.List<Surface>();

            internal MineBand(GameScene scene, int tree, int[] ranges, Vector3 radius,
                float slopeY, float slopeZ, float offset, float y, float halfY, float z, float halfZ)
            {
                cliff = (BiTreeRootNode)scene.Model.Trees[tree];
                spans = ranges;
                extent = radius;
                local = new Matrix(1,0,0,0,
                    -slopeY,1 / halfY,0,0,
                    -slopeZ,0,1 / halfZ,0,
                    -offset,-y / halfY,-z / halfZ,1);
            }

            internal void Place(Vector3 center, Vector3 across, Vector3 relief, Vector3 along)
            {
                Matrix place = new Matrix(
                    relief.X,relief.Y,relief.Z,0,
                    across.X,across.Y,across.Z,0,
                    along.X,along.Y,along.Z,0,
                    center.X,center.Y,center.Z,1);
                Vector3 pad = Vector3.Max(relief,-relief) * extent.X +
                    Vector3.Max(across,-across) * extent.Y +
                    Vector3.Max(along,-along) * extent.Z + new Vector3(.05f);
                Pieces.Add(new Surface(cliff,spans,local * place,
                    new BoundingBox(center-pad,center+pad)).WithoutVertexTint());
            }
        }

