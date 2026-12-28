# Изолированное применение к новому staged PolygonHead

**Сборку создаёт только prime в новом уникальном `dist/<new-stage>`**. Этот worker не менял и не запускает исходную игру, старые r7 staging-копии, `stage_preview.ps1`, src или tools.

После обычного `stage_preview.ps1 -Name <new-stage> -FixSharedRefs` и **до первого игрового запуска**, при наличии уже staged `PolygonHead.FPS.staged.dll` и скопированного `game_test/PolygonHead.dll`, prime может выполнить следующие офлайн шаги. `<new-stage>` необходимо заменить именем нового, неиспользованного каталога; команды **не предназначены для активного** `rooms_integration_20261110_r7_integrated` либо `r7_refcount_candidate`.

```powershell
$stage = '.\dist\<new-stage>'
$baseline = Join-Path $stage 'PolygonHead.FPS.staged.dll'
$candidate = Join-Path $stage 'PolygonHead.FPS.earlydispose.candidate.dll'
$diff = Join-Path $stage 'earlydispose_semantic_il_diff.txt'

if (Test-Path $candidate) { throw 'Candidate already exists' }
if (Test-Path $diff) { throw 'Diff already exists' }
if ((Get-FileHash $baseline -Algorithm SHA256).Hash -ne `
    '51ADA1A0A5E3964DD4D722423841FCADCF26748F5D1DCBF2351EE2BB3C144CC7') {
    throw 'Unknown staged PolygonHead: do not apply this version of the patch'
}

& .\research\r7_effect_oom\PatchEarlyEffectRelease.exe $baseline $candidate
if ($LASTEXITCODE -ne 0) { throw 'Effect patch failed' }

& .\research\r7_memory_crash\build\CompareRuntimeIL.exe $baseline $candidate $diff
if ($LASTEXITCODE -ne 2) { throw 'Unexpected semantic comparison' }
$lines = @(Get-Content -LiteralPath $diff)
if ($lines.Count -ne 5 -or $lines[3] -ne 'changed_items=1' -or
    $lines[4] -ne 'method:PolygonHead.Models.BiTreeModel PolygonHead.Models.BiTreeModel::Read(Microsoft.Xna.Framework.Content.ContentReader)') {
    throw 'More than the single verified method changed'
}

& .\research\r7_effect_oom\VerifyEarlyEffectReleaseIL.exe $baseline $candidate ..\Magicka.exe
if ($LASTEXITCODE -ne 0) { throw 'Early effect structural proof failed' }

# Move verified candidate only after all tests; back up baseline inside NEW stage.
Copy-Item $baseline (Join-Path $stage 'PolygonHead.FPS.before_earlydispose.dll')
Copy-Item $candidate $baseline -Force
Copy-Item $candidate (Join-Path $stage 'game_test\PolygonHead.dll') -Force
if ((Get-FileHash $baseline -Algorithm SHA256).Hash -ne `
    (Get-FileHash (Join-Path $stage 'game_test\PolygonHead.dll') -Algorithm SHA256).Hash) {
    throw 'Stage/game_test mismatch'
}

powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\ValidateOffline.ps1 -StageDir $stage
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_memory\Verify-StagedLargeAddressAware.ps1 -StageDir $stage
```

`VerifyEarlyEffectReleaseIL.exe` и `PatchEarlyEffectRelease.exe` — уже скомпилированные автономные утилиты внутри `research/r7_effect_oom`; в той же папке лежит `Mono.Cecil.dll`. **LAA относится к Magicka.exe, не к PolygonHead.dll**; не требуется повторная правка COFF флага. Исходные геометрические double-sided/sky hooks сохранены, поскольку semantic IL diff включает только `BiTreeModel.Read`.

Скрипт `Inspect-ProcessVAD.ps1` (read-only) допускается применять к живому изолированному PID исключительно после согласования с владельцем теста:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_effect_oom\Inspect-ProcessVAD.ps1 `
    -TargetProcessId <PID> -Samples 3 | Export-Csv -NoTypeInformation `
    -Path .\research\r7_effect_oom\fresh_stage_vad.csv
```

Игровой тест должен повторить Chapter2→menu→Chapter1→menu→Chapter2 несколько раз, включая рендер геометрии, authored materials (отражения, alpha mask, additive) и scene unload, с непрерывным memory sampler до выхода либо сбоя. Офлайн source/JIT proof подтверждает корректное устройство IL, но **не подтверждает отсутствие визуальных регрессий и фактическое устранение D3DX E_OUTOFMEMORY**.
