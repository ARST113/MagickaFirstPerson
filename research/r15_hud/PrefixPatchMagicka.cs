    private const string ElementHud = "Magicka.GameLogic.UI.KeyboardHUD/RenderData";

    private static void InstallElementKeys(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var draw = GetMethod(game,ElementHud,"Draw",1);
        var icon = GetMethod(game,ElementHud,"DrawIcon",4);
        EnsureUnmodified(draw);
        EnsureUnmodified(icon);
        icon.Body.SimplifyMacros();
        var code = icon.Body.Instructions;
        var color = code.Single(i => AimCall(i,"PolygonHead.Effects.GUIBasicEffect","set_Color"));
        var glyph = code.Single(i => AimField(i,OpCodes.Ldfld,"mKeyTexts")).Next;
        if (draw.Body.Instructions.Count(i => AimCall(i,ElementHud,"DrawIcon")) != 8 ||
            icon.Parameters[1].ParameterType.MetadataType != MetadataType.Int32 ||
            color.Previous.OpCode != OpCodes.Newobj || color.Offset >= glyph.Offset ||
            ((MethodReference)color.Previous.Operand).DeclaringType.FullName != "Microsoft.Xna.Framework.Vector4" ||
            glyph.OpCode != OpCodes.Ldarg || glyph.Operand != icon.Parameters[1] ||
            glyph.Next.OpCode != OpCodes.Ldelem_Ref)
            throw new InvalidOperationException("Unexpected keyboard element HUD");

        var layer = new FieldDefinition("mFpsUpperKeys",FieldAttributes.Private,game.MainModule.TypeSystem.Boolean);
        draw.DeclaringType.Fields.Add(layer);
        var pre = draw.Body.GetILProcessor();
        var at = draw.Body.Instructions.First();
        pre.InsertBefore(at,pre.Create(OpCodes.Ldarg_0));
        pre.InsertBefore(at,pre.Create(OpCodes.Call,game.MainModule.ImportReference(GetHook(mod,"ShowUpperElementKeys",0))));
        pre.InsertBefore(at,pre.Create(OpCodes.Stfld,layer));

        // Keep the original icon, texture and cooldown indices. Only change
        // the transient RGB and the final lookup into the native text cache.
        var text = new VariableDefinition(game.MainModule.TypeSystem.Int32);
        icon.Body.Variables.Add(text);
        var il = icon.Body.GetILProcessor();
        il.InsertBefore(color,il.Create(OpCodes.Ldarg,icon.Parameters[1]));
        il.InsertBefore(color,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(color,il.Create(OpCodes.Ldfld,layer));
        il.InsertBefore(color,il.Create(OpCodes.Ldloca,text));
        il.InsertBefore(color,il.Create(OpCodes.Call,game.MainModule.ImportReference(GetHook(mod,"ElementKeyColor",4))));
        glyph.OpCode = OpCodes.Ldloc;
        glyph.Operand = text;
        icon.Body.OptimizeMacros();
    }


