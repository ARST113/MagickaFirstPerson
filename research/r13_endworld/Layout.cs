        // Keep the XML name distinct from the model path. Several campaign
        // scenes can refer to one XNB, with different geometry active in each.
        private sealed class SceneLayout
        {
            internal readonly string Name, Model, Sha256;
            internal readonly bool Indoors;

            internal SceneLayout(string name, bool indoors, string model, string sha256)
            {
                Name = name;
                Indoors = indoors;
                Model = model;
                Sha256 = sha256;
            }
        }

        private static readonly SceneLayout[] Layouts = {
            new SceneLayout("wc_s1",true,Classroom,ClassroomDigest),
            new SceneLayout("wc_s2",true,Hall,HallDigest),
            new SceneLayout("wc_s3",true,Source,Digest),
            new SceneLayout("md_s5s",true,Hideout,HideoutDigest),
            new SceneLayout("havindr_s1",false,Gate,GateDigest),
            new SceneLayout("havindr_s2",true,Inn,InnDigest),
            new SceneLayout("havindr_s3",false,Square,SquareDigest),
            new SceneLayout("havindr_s4",false,Block,BlockDigest),
            new SceneLayout("havindr_s5",true,House,HouseDigest),
            new SceneLayout("havindr_s6",false,Siege,SiegeDigest),
            new SceneLayout("havindr_s7BF",true,Palace,PalaceDigest),
            new SceneLayout("bf_s4BF",true,Warlord,WarlordDigest),
            new SceneLayout("ew_s4",false,Scaffold,ScaffoldDigest)
        };

        private static SceneLayout FindLayout(GameScene scene)
        {
            if (scene == null) return null;
            foreach (SceneLayout entry in Layouts)
                if (entry.Indoors == scene.Indoors &&
                    String.Equals(scene.Name,entry.Name,StringComparison.OrdinalIgnoreCase))
                    return entry;
            return null;
        }

        internal static bool Matches(GameScene scene)
        {
            return FindLayout(scene) != null;
        }

        internal static CastleDungeon Create(GameScene scene)
        {
            SceneLayout layout = FindLayout(scene);
            string root = AppDomain.CurrentDomain.BaseDirectory;
            FieldInfo field = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            if (layout == null || field == null || !SceneEnclosureSource.Matches(root,
                scene.Content.RootDirectory, field.GetValue(scene) as string, layout.Model))
                throw new InvalidDataException("Unexpected scene model path");
            using (SHA256 hash = SHA256.Create())
            using (Stream stream = File.OpenRead(Path.Combine(root,layout.Model)))
                if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") != layout.Sha256)
                    throw new InvalidDataException("Unexpected scene model version");
            if (layout.Model == Gate) return new CastleDungeon(scene);
            return new CastleDungeon(scene,layout.Model);
        }


