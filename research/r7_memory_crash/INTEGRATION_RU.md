# Опциональный `-FixSharedRefs` интегрирован в `stage_preview.ps1`

Патч применяется **после** основного Mono.Cecil `PatchMagicka.exe` + `VerifyInputIL.exe`, **до** установки PE-флага LAA (`Set-StagedLargeAddressAware.ps1`) и **до** копирования `Magicka.FPS.staged.exe` в `game_test/Magicka.exe`. Не изменять original `/magicka/Magicka.exe`, оригинальные DLL, `src`, `tools` и действующие/уже протестированные каталоги `dist`.

В `stage_preview.ps1` добавлен параметр `[switch]$FixSharedRefs`. Без `-FixSharedRefs` новый stage собирается со штатным исходным управлением ссылками; с ним включаются компиляция Cecil-патчера через `csc4`, сохранение базового FPS EXE, проверка semantic IL diff **ровно одного метода** и дополнительный `VerifyInputIL`, затем существующий LAA и копирование в `game_test`. Следующие строки — исторический пример, фактически реализованный инструмент использует дополнительные проверки и сохраняет `sharedrefs_semantic_il_diff.txt` непосредственно в новом каталоге сборки:

```powershell
$csc4 = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$patchShared = Join-Path $out 'PatchSharedContentReferences.exe'
$sharedCandidate = Join-Path $out 'Magicka.FPS.refcount.candidate.exe'
& $csc4 /nologo /target:exe /platform:x86 "/out:$patchShared" `
    "/reference:$(Join-Path $m 'tools\Mono.Cecil.dll')" `
    (Join-Path $m 'research\r7_memory_crash\PatchSharedContentReferences.cs')
if ($LASTEXITCODE -ne 0) { throw 'SharedContent refcount patcher compile failed' }
if (Test-Path -LiteralPath $sharedCandidate) { throw 'Refusing existing shared candidate' }
& $patchShared (Join-Path $out 'Magicka.FPS.staged.exe') $sharedCandidate
if ($LASTEXITCODE -ne 0) { throw 'SharedContent refcount patch failed' }
& (Join-Path $m 'research\input_fix\VerifyInputIL.exe') `
    (Join-Path $g 'Magicka.exe') $sharedCandidate
if ($LASTEXITCODE -ne 0) { throw 'SharedContent IL invalidated input hooks' }
Move-Item -LiteralPath $sharedCandidate -Destination (Join-Path $out 'Magicka.FPS.staged.exe') -Force
# continue with Set-StagedLargeAddressAware.ps1 and copy to game_test
```

У данного патчера запрещено изменение входного файла на месте, а `Mono.Cecil.Write` пересериализует PE. Поэтому **LAA всегда выставляется после него**, повторно сверяя заголовки и хеш `game_test/Magicka.exe`. Команда реального создания кандидата: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\stage_preview.ps1 -Name rooms_integration_20261110_r7_refcount_candidate -Enclosures .\dist\rooms_blender_20261109_r3\FirstPersonEnclosures -FixSharedRefs`. Имя теперь занято; для новой сборки выбрать новый уникальный `-Name`. Проверки `ValidateOffline.ps1`, `Verify-StagedLargeAddressAware.ps1` и результат создания описаны в `QA_R7_REFCOUNT_CANDIDATE_RU.md`.
