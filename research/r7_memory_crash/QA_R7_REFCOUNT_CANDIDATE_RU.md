# QA: r7_refcount_candidate, 10.11.2026

**Статус:** изолированная сборка и полный офлайн QA пройдены. **Игровой тест этой комбинации ещё не выполнялся**, а устранение реального `OutOfMemoryException` в переходе Chapter2→menu→Chapter1 не подтверждено.

Сборка: `FirstPersonMod/dist/rooms_integration_20261110_r7_refcount_candidate/`, с явно заданным `-FixSharedRefs`. Без этого параметра новая ветка `stage_preview.ps1` остаётся выключенной (`[switch]$FixSharedRefs`, по умолчанию `false`). `PatchSharedContentReferences.exe` и `CompareSharedRefIL.exe` скомпилированы в каталог новой сборки .NET Framework 4 `csc.exe`; `Mono.Cecil.dll` присутствует там от `build.ps1`. Существующая `dist/rooms_integration_20261110_r7_integrated/` не менялась.

Прошли следующие проверки:

1. Штатный `PatchMagicka`, `PatchPolygonHead` и `VerifyInputIL` успешно отработали; `PatchSharedContentReferences.exe` изменил одну нативную IL-инструкцию `brtrue.s → pop` в `CommonContentManager.Load<T>`. Второй `VerifyInputIL` прошёл. До и после установки LAA независимый `CompareRuntimeIL` подтвердил **36 220 проверенных элементов и ровно один изменённый метод**, `method:T Magicka.SharedContentManager/CommonContentManager::Load(System.String)`.
2. `FinalizeR6Preview.ps1`: `R6_PREVIEW_PACKAGED_SIX_ROOMS`, шесть проверенных `.bin` и `enclosures.index`, `reconstructed_ceilings=false`, тестовые SaveData в отдельном `game_test`; реальный SaveData не редактировался.
3. Полный `research/ValidateOffline.ps1`: **`OFFLINE_CHECKS_PASSED`**, включая мышиный ввод, прыжок и CLR2 JIT, сохранение 18 spell/action путей, геометрию, sky, сцену, катсцены и проверки жизненного цикла.
4. `research/r7_memory/Verify-StagedLargeAddressAware.ps1`: **`STAGED_LAA_PE32_CLR2_PASS`**. У staged/game_test EXE флаг LAA установлен (`COFF Characteristics=0x0122`), CLR runtime 2.5, CLR flags `0x00000003`, import RVA `0x0034F6B0`, PE checksum `0x00362E4F`; контрольная сумма независимо подтверждена Windows ImageHlp.
5. Семантическое сравнение уже **итогового LAA EXE** — `FINAL_STAGED_SEMANTIC_IL_EXACT_ONE_METHOD_PASS`, файл `research/r7_memory_crash/r7_refcount_final_semantic_il_diff.txt` и расширенный `.details.txt`.

| Объект | SHA256 |
|---|---|
| Original `/magicka/Magicka.exe` и резервная копия | `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3` |
| Original `/magicka/PolygonHead.dll` и резервная копия | `AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8` |
| Новый stage, `Magicka.FPS.refcount.before.exe` | `6C3D61210A16FFF69CAE8E10C4402C01D6A1B65441DAB58B47C3573B1C6D2B89` |
| Новый stage, `Magicka.FPS.staged.exe` | `3693DE59F923C411E5598D9C41E9F079E0BBDD011A3BF2138A24098E1335C018` |
| Новый stage, `game_test/Magicka.exe` | `3693DE59F923C411E5598D9C41E9F079E0BBDD011A3BF2138A24098E1335C018` |
| Существующий `r7_integrated/game_test/Magicka.exe` | `6C276EE4454EA8375B15B4A40B6F4D6FF4AB13FF8B9293C6E3EBC29F926B855B` |

**Риск:** изменение решает установленное несоответствие счётчиков `References` и массива `Children`, добавляя повторяющиеся записи зависимых объектов для каждого вложенного `Load`. До выгрузки сцены список `Children` несколько больше; корректно балансируемое освобождение может снять удержание текстуры, на которое ранее ошибочно полагался другой компонент, либо выявить дефекты внешнего владения. Точный вклад в падение `Effect..ctor` и расход VRAM/VA неизвестны. Перед интеграцией в релиз требуется реальное QA с повторяемыми переходами Chapter2→menu→Chapter1→menu→Chapter2, проверкой сохранений, катсцен, корректности текстур и непрерывными PrivateBytes/VirtualBytes + VRAM/VMMap измерениями. Верифицированные офлайн тесты не эквивалентны этому QA.
