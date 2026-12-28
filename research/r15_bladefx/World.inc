    // Only the two visual submissions from Item.Update and the initial
    // chant burst in TryAddToQueue. Never skip adding or resolving a spell.
    private static void BladeGuard(MethodDefinition m, MethodReference test,
        Instruction before, Instruction after)
    {
        var il = m.Body.GetILProcessor();
        il.InsertBefore(before,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(before,il.Create(OpCodes.Call,test));
        il.InsertBefore(before,il.Create(OpCodes.Brtrue,after));
    }

    private static void InstallBladeGuard(AssemblyDefinition game, AssemblyDefinition mod, MethodDefinition tick)
    {
        var test = game.MainModule.ImportReference(GetHook(mod,"HideHandCharge",1));
        var code = tick.Body.Instructions;
        var chant = code.Single(i => AimField(i,OpCodes.Ldsfld,"ChantEffects"));
        var gate = code.TakeWhile(i => i != chant).Last(i => i.OpCode == OpCodes.Bne_Un);
        var stop = gate.Operand as Instruction;
        var submit = code.Single(i => AimCall(i,"PolygonHead.Scene","AddRenderableAdditiveObject"));
        var draw = code[code.IndexOf(submit)-5];
        if (gate.Next.Operand != tick.Body.ThisParameter || stop == null || stop.Operand != tick.Body.ThisParameter ||
            !AimField(gate.Next.Next,OpCodes.Ldfld,"mSpellEffects") ||
            !AimField(stop.Next,OpCodes.Ldfld,"mSpellEffects") ||
            draw.Operand != tick.Body.ThisParameter || !AimField(draw.Previous,OpCodes.Stfld,"Color") ||
            ((FieldReference)draw.Previous.Operand).DeclaringType.Name != "ElementRenderData" ||
            submit.Next.OpCode != OpCodes.Br) throw new InvalidOperationException("Item charge layout");
        BladeGuard(tick,test,gate.Next,stop); // native inactive-element cleanup
        BladeGuard(tick,test,draw,submit.Next);

        var add = GetMethod(game,AimItemType,"TryAddToQueue",2);
        EnsureUnmodified(add);
        add.Body.SimplifyMacros();
        var begin = add.Body.Instructions.Single(i => AimCall(i,"Magicka.Graphics.EffectManager","StartEffect"));
        var clear = add.Body.Instructions.TakeWhile(i => i != begin)
            .Last(i => AimCall(i,"Magicka.Graphics.EffectManager","Stop"));
        if (clear.Next.Operand != add.Body.ThisParameter || begin.Next.OpCode != OpCodes.Pop ||
            !AimField(begin.Previous.Previous.Previous, OpCodes.Ldfld,"mSpellEffects"))
            throw new InvalidOperationException("Item chant layout");
        BladeGuard(add,test,clear.Next,begin.Next.Next);
        add.Body.OptimizeMacros();
    }

