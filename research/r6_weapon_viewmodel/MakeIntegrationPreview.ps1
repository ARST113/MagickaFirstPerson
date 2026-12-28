param()
$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$srcRoot = Join-Path $workspace 'FirstPersonMod/src'
$toolsRoot = Join-Path $workspace 'FirstPersonMod/tools'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function ReplaceOnce([string]$content, [string]$find, [string]$replace) {
    $first = $content.IndexOf($find, [StringComparison]::Ordinal)
    if ($first -lt 0 -or $content.IndexOf($find, $first + $find.Length, [StringComparison]::Ordinal) -ge 0) {
        throw "Expected exactly one integration anchor: $find"
    }
    return $content.Substring(0,$first) + $replace + $content.Substring($first+$find.Length)
}

$runtimeOrig = Join-Path $srcRoot 'RuntimeHooks.cs'
$runtimePreview = Join-Path $PSScriptRoot 'RuntimeHooks.integration.preview.cs'
$runtime = [IO.File]::ReadAllText($runtimeOrig)
$hook = @'
        // Integration adapter: no native world-item suppression until the
        // original-mesh viewmodel explicitly validates itself.
        public static bool HideEquippedWorldItem(object item)
        {
            return FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.SuppressWorldMesh(item);
        }

'@
$runtime = ReplaceOnce $runtime '        // Suppress only the local avatar' ($hook + '        // Suppress only the local avatar')
$runtime = ReplaceOnce $runtime '                PlayState current = GameStateManager.Instance.CurrentState as PlayState;' (@'
                PlayState current = GameStateManager.Instance.CurrentState as PlayState;
                // The current scene identity owns any retained death render gate.
                object itemScene = current == null || current.Level == null
                    ? null : (object)current.Level.CurrentScene;
                FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.ObserveFrame(
                    itemScene, null, sEnabled);
'@)
$runtime = ReplaceOnce $runtime '                sAvatar = avatar;' (@'
                sAvatar = avatar;
                FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.ObserveFrame(
                    itemScene, avatar, sEnabled);
'@)
$runtime = ReplaceOnce $runtime '                if (!sEnabled)' (@'
                if (!sEnabled)
                {
                    FirstPersonMod.Research.WeaponViewmodel.WeaponWorldRenderGate.Reset();
                }
                if (!sEnabled)
'@)
[IO.File]::WriteAllText($runtimePreview,$runtime,$utf8)

$patcherOrig = Join-Path $toolsRoot 'PatchMagicka.cs'
$patcherPreview = Join-Path $PSScriptRoot 'PatchMagicka.integration.preview.cs'
$patcher = [IO.File]::ReadAllText($patcherOrig)
$injectMethod = @'
    // Original equipped Item mesh is queued independently of Character body.
    // Never skip Item.Update: spell attachment, cooldown and effects need it.
    private static void InstallItemWorldRenderHook(MethodDefinition method, MethodReference hook)
    {
        EnsureUnmodified(method);
        method.Body.SimplifyMacros();
        var calls = method.Body.Instructions.Where(i =>
        {
            var invoked = i.Operand as MethodReference;
            return invoked != null && invoked.DeclaringType.FullName == "PolygonHead.Scene" &&
                (invoked.Name == "AddRenderableObject" ||
                 invoked.Name == "AddRenderableAdditiveObject");
        }).ToList();
        if (calls.Count != 2 ||
            calls.Count(i => ((MethodReference)i.Operand).Name == "AddRenderableObject") != 1 ||
            calls.Count(i => ((MethodReference)i.Operand).Name == "AddRenderableAdditiveObject") != 1)
            throw new InvalidOperationException("Unexpected native Pickable.Update item queues");
        var il = method.Body.GetILProcessor();
        foreach (var call in calls)
        {
            var after = call.Next;
            // Stack before Scene.AddRenderable*: Scene, Channel, RenderData.
            il.InsertBefore(call, il.Create(OpCodes.Ldarg_0));
            il.InsertBefore(call, il.Create(OpCodes.Call, hook));
            il.InsertBefore(call, il.Create(OpCodes.Brfalse, call));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Pop));
            il.InsertBefore(call, il.Create(OpCodes.Br, after));
        }
        method.Body.OptimizeMacros();
        Console.WriteLine("Pickable.Update: local equipped native world/outline suppression hooks=2");
    }

'@
$patcher = ReplaceOnce $patcher '    private static void InstallHandsDrawHook' ($injectMethod + '    private static void InstallHandsDrawHook')
$patcher = ReplaceOnce $patcher '                var hideBody = original.MainModule.ImportReference(GetHook(mod, "HideThirdPersonBody", 1));' (@'
                var hideBody = original.MainModule.ImportReference(GetHook(mod, "HideThirdPersonBody", 1));
                var hideItem = original.MainModule.ImportReference(GetHook(mod, "HideEquippedWorldItem", 1));
'@)
$patcher = ReplaceOnce $patcher '                InstallHandsDrawHook(GetMethod(original, "Magicka.Game", "Draw", 1), hands);' (@'
                InstallItemWorldRenderHook(GetMethod(original,
                    "Magicka.GameLogic.Entities.Items.Pickable", "Update", 2), hideItem);
                InstallHandsDrawHook(GetMethod(original, "Magicka.Game", "Draw", 1), hands);
'@)
$patcher = ReplaceOnce $patcher '                var draw = GetMethod(verified, "Magicka.Game", "Draw", 1);' (@'
                var draw = GetMethod(verified, "Magicka.Game", "Draw", 1);
                var pickable = GetMethod(verified,
                    "Magicka.GameLogic.Entities.Items.Pickable", "Update", 2);
'@)
$patcher = ReplaceOnce $patcher '                    character.Body.Instructions.Count(i => i.Operand is MethodReference &&' (@'
                    pickable.Body.Instructions.Count(i => i.Operand is MethodReference &&
                        ((MethodReference)i.Operand).Name == "HideEquippedWorldItem") != 2 ||
                    character.Body.Instructions.Count(i => i.Operand is MethodReference &&
'@)
[IO.File]::WriteAllText($patcherPreview,$patcher,$utf8)
Write-Output "PASS PREVIEW regenerated in $PSScriptRoot; no shared src/tools written"
