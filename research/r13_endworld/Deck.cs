            if (model == Scaffold)
            {
                // startd3 is over the open slot between planks on arena D.
                // Keep the existing collision deck and the gaps at its edges.
                surfaces = new Surface[] {
                    new Surface((BiTreeRootNode)scene.Model.Trees[55],new int[]{180,12},
                        Matrix.CreateTranslation(0,0,-1.74f),new BoundingBox(
                        new Vector3(19.95f,.24f,-13.84f),new Vector3(24.50f,.40f,-12.56f)),true)
                };
                return;
            }

