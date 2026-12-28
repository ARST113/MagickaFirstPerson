private const string CheckpointPlay = "Magicka.GameLogic.GameStates.PlayState";
    private static void InstallRuinCheckpoint(AssemblyDefinition game, AssemblyDefinition mod)
    {
        var m = GetMethod(game,CheckpointPlay,"ApplyState",2);
        EnsureUnmodified(m);
        var checkpoint = m.DeclaringType.Fields.Single(f => f.Name == "mCheckpointState");
        var ret = m.Body.Instructions.Single(i => i.OpCode == OpCodes.Ret);
        if (!AimCall(ret.Previous,CheckpointPlay+"/State","ApplyState") ||
            checkpoint.FieldType.FullName != m.Parameters[0].ParameterType.FullName)
            throw new InvalidOperationException("Unexpected checkpoint restore");
        // Only a completed checkpoint load. A level reset uses mLevelStartState
        // and a combat fairy never calls PlayState.ApplyState.
        var il = m.Body.GetILProcessor();
        il.InsertBefore(ret,il.Create(OpCodes.Ldarg_1));
        il.InsertBefore(ret,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(ret,il.Create(OpCodes.Ldfld,checkpoint));
        il.InsertBefore(ret,il.Create(OpCodes.Bne_Un_S,ret));
        il.InsertBefore(ret,il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(ret,il.Create(OpCodes.Call,m.Module.ImportReference(GetHook(mod,"RuinCheckpoint",1))));
    }
