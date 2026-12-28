    private const string WorldBars = "Magicka.GameLogic.UI.Healthbars/RenderData";
    private const string WorldNumbers = "Magicka.GameLogic.UI.FloatingTextManager/RenderData";

    private static void InstallWorldIndicators(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var hook = game.MainModule.ImportReference(GetHook(mod,"VisibleWorldIndicators",10));
        foreach (string type in new[] { WorldBars, WorldNumbers })
        {
            bool bars = type == WorldBars;
            var prepare = GetMethod(game,type,"PreRenderUpdate",5);
            var draw = GetMethod(game,type,"Draw",1);
            EnsureUnmodified(prepare);
            EnsureUnmodified(draw);
            var owner = draw.DeclaringType;
            var vp = prepare.Parameters[2];
            if (vp.ParameterType.FullName != "Microsoft.Xna.Framework.Matrix&" ||
                owner.Fields.Any(f => f.Name == "mFpsIndicatorProjection"))
                throw new InvalidOperationException("Unexpected indicator projection in " + type);

            // Each render-data channel owns its own camera matrix. Do not query
            // the next logic frame's camera or read back an EffectParameter.
            var matrix = new FieldDefinition("mFpsIndicatorProjection", FieldAttributes.Private,
                ((ByReferenceType)vp.ParameterType).ElementType);
            owner.Fields.Add(matrix);
            var save = prepare.Body.GetILProcessor();
            var entry = prepare.Body.Instructions.First();
            save.InsertBefore(entry,save.Create(OpCodes.Ldarg_0));
            save.InsertBefore(entry,save.Create(OpCodes.Ldarg,vp));
            save.InsertBefore(entry,save.Create(OpCodes.Ldobj,matrix.FieldType));
            save.InsertBefore(entry,save.Create(OpCodes.Stfld,matrix));

            draw.Body.SimplifyMacros();
            var il = draw.Body.GetILProcessor();
            var code = draw.Body.Instructions;
            var index = draw.Body.Variables[0];
            var count = draw.Body.Variables[1];
            var copies = code.Where(i => AimCall(i,"System.Array","Copy")).ToArray();
            var advance = code.Single(i => i.OpCode == OpCodes.Ldloc && i.Operand == index &&
                i.Next.OpCode == OpCodes.Ldc_I4 && (int)i.Next.Operand == 40 &&
                i.Next.Next.OpCode == OpCodes.Add && i.Next.Next.Next.OpCode == OpCodes.Stloc &&
                i.Next.Next.Next.Operand == index);
            if (copies.Length != 4 || copies.Any(i => i.Previous.OpCode != OpCodes.Ldloc ||
                i.Previous.Operand != count) || copies[3].Offset >= advance.Offset ||
                !AimField(copies[3].Next.Next,OpCodes.Ldfld,"mEffect") ||
                count.VariableType.MetadataType != MetadataType.Int32 ||
                index.VariableType.MetadataType != MetadataType.Int32)
                throw new InvalidOperationException("Unexpected indicator batch in " + type);

            // Compact the four temporary arrays after Array.Copy and before
            // uploading the effect. Skip empty batches via the native increment.
            var at = copies[3].Next;
            il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(at,il.Create(OpCodes.Ldflda,matrix));
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,count));
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,index));
            string[] fields = { bars ? "mHealthbarsToDraw" : "mNrOfNumbers",
                "mWorldPositions","mBatchScales","mBatchColors",
                bars ? "mBatchOffsets" : "mBatchValues",
                bars ? "mBatchPositions" : null, bars ? null : "mBatchPositions" };
            for (int j = 0; j < fields.Length; ++j)
            {
                if (fields[j] == null) { il.InsertBefore(at,il.Create(OpCodes.Ldnull)); continue; }
                var field = owner.Fields.Single(f => f.Name == fields[j]);
                if (field.FieldType.FullName != hook.Parameters[j + 3].ParameterType.FullName)
                    throw new InvalidOperationException("Unexpected indicator field " + field.FullName);
                il.InsertBefore(at,il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(at,il.Create(OpCodes.Ldfld,field));
            }
            il.InsertBefore(at,il.Create(OpCodes.Call,hook));
            il.InsertBefore(at,il.Create(OpCodes.Stloc,count));
            il.InsertBefore(at,il.Create(OpCodes.Ldloc,count));
            il.InsertBefore(at,il.Create(OpCodes.Brfalse,advance));
            draw.Body.OptimizeMacros();
        }
    }


