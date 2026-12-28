# P0: r7 LAA OutOfMemoryException / нативный SharedContentManager

Дата: **10 ноября 2026 года**. Впоследствии добавлен необязательный режим `-FixSharedRefs` в `stage_preview.ps1`, по умолчанию выключенный. Оригинальные EXE/DLL, `src/`, Content/XNB и реальные SaveData не менялись. Изолированный опциональный вариант собран в `dist/rooms_integration_20261110_r7_refcount_candidate`. Игра не запускалась.

## Что реально произошло

Повторный игровой тест LAA (`PID 56776`) успешно открыл главу 2, затем после возврата в меню открыл главу 1, но процесс упал с `System.OutOfMemoryException` в **20:27:06 местного времени**. Источник: `dist/rooms_integration_20261110_r7_memory_laa_offline/game_test/errorReport_2026.11.10-08.27.06_(1).txt:1-39`. Стек: **LoaderThread → XNA Graphics.Effect..ctor → PolygonHead.RenderDeferredEffect.Read → BiTreeRootNode → BiTreeModel → LevelModel → SharedContentManager.Load → GameScene.LoadLevel**. Механизм непосредственного отказа — создание Direct3D/XNA эффекта при загрузке новой сцены. Размер свободного непрерывного диапазона VA, состояние D3D9 и конкретная ошибка native allocation в отчёт не записаны.

Мониторинг `research/r7_release/laa_live_memory.csv` содержит **120** отсчётов, с 17:21:27 до 17:23:30 UTC, и **НЕ захватывает момент вылета** 17:27:06 UTC (последняя строка за ~3 мин 36 сек до исключения). Диапазоны за время выборки: `VirtualBytes` **1.738–1.850 GiB** (1 866 473 472–1 986 113 536 байт), `PrivateBytes` **0.947–1.121 GiB** (1 017 348 096–1 203 392 512 байт). В 17:22:20 UTC в рамках загрузки/выгрузки наблюдается уменьшение ~**114.10 MiB** `VirtualBytes` и ~**159.88 MiB** `PrivateBytes`; часть ресурсов действительно освобождается. Значения непосредственно перед аварией и largest-free-region неизвестны. LAA действительно установлен по офлайн-проверке staged EXE, но сам по себе не предотвращает отказ native D3D allocations.

## Обнаружен независимый воспроизводимый дефект счётчиков ссылок в нативном коде

В **оригинальном** `Magicka.exe` v1.10.4.2 `SharedContentManager.CommonContentManager.Load<T>`:

1. `SharedContentManager.decompiled.cs:90-125`: при каждом вложенном вызове `Load<T>(assetName)` вызывается `ReferencedAsset.References++`, однако `parent.Children` пополняется **только при отсутствии данного ReferencedAsset** (`!Children.Contains(...)`).
2. `SharedContentManager.decompiled.cs:144-173`: при `Dec(parent)` и обнулении счётчика **каждый уникальный** child получает `Dec(child, 1)` один раз, независимо от числа фактических вложенных `Load` этого child.
3. `research/map/Xna3_ContentReader_reference.cs:301-310`: `ReadExternalReference<T>()` вызывает `contentManager.Load<T>` для каждой непустой внешней ссылки.
4. `research/map/Magicka_Levels_LevelModel.cs:90-93` + `research/map/PolygonHead_Models_BiTreeRootNode.cs:44-65` + `research/map/PolygonHead_Effects_RenderDeferredEffect.cs:658-690`: объект `LevelModel` читает `BiTreeModel`, каждый root читает `RenderDeferredEffect`, а тот повторно загружает внешние `Texture2D`/`TextureCube`. Вложенные чтения происходят во время одной загрузки общего родительского `LevelModel`.
5. Из реального декодированного XNB `INVENTORY_wc_s1.json`: **120** BiTree-root, **167** непустых внешних текстурных ссылок и **25** уникальных путей; `castle_props_0` и `castle_props_SPG_0` встречаются **по 44 раза**. `wc_s2`: **53** root, **57** ссылок и **23** уникальных пути. При одной загрузке такого родителя и последующем единственном `Dec(parent)`, без иных владельцев, существующий алгоритм оставляет **142** лишних удержания зависимых текстур `wc_s1` и **34** — `wc_s2` (`Proof-ContentReferenceCounts.ps1`). Это оценка дисбаланса **reference counters по конкретным XNB**, а не измеренные объекты GPU или объём утечки.

Это установленное арифметическое несоответствие между добавлением зависимостей и инкрементом/декрементом refcount. Оно способно оставлять ассеты в `CommonContentManager.mReferences` после выгрузки и удерживать D3D-текстуры, однако **не доказано, что именно оно вызвало OOM 20:27:06**. Вероятен вклад и других типов D3D ресурсов либо ограничений видеопамяти; отдельный непосредственный отказ `Effect..ctor` не называет удержанные текстуры.

## Интеграционный IL-патч (кандидат)

`PatchSharedContentReferences.cs` — автономный инструмент Mono.Cecil 0.11.x; принимает **только** уже IL-патченный `Magicka.FPS.staged.exe` и пишет **новый** output. Он изменяет одну инструкцию `brtrue.s after_Add` сразу после `List<ReferencedAsset>.Contains` на `pop`, сохраняя стек IL и заставляя `Children.Add(referencedAsset)` выполняться **на каждый вложенный Load**. `ReferencedAsset.References++`, `Dec`, контракты `IDisposable`, XNA assets и все прочие методы остаются неизменными. Теперь каждому вложенному `References++` соответствует одна запись в `Children`, а `Dec(parent)` производит соответствующее количество декрементов. Патчер строго валидирует сигнатуру, тип, версию Magicka и целевой IL-рисунок и отказывается работать повторно или перезаписывать входной файл. `INTEGRATION_RU.md` содержит точное место применения.

Тест на **копии** предыдущего r6b staged EXE (не игровом процессе):

- `PatchSharedContentReferences.exe`: **`SHARED_CONTENT_REFCOUNT_PATCH_PASS`**, входной SHA256 `6C3D61210A16FFF69CAE8E10C4402C01D6A1B65441DAB58B47C3573B1C6D2B89`.
- Исходная и изменённая семантика сравнивались через `CompareRuntimeIL.cs`: **36 220** проверенных типов/полей/методов/ссылок, ровно **ОДНО** изменение — `Magicka.SharedContentManager/CommonContentManager::Load(System.String)`. Доказательство: `semantic_il_diff.txt`, `.details.txt`. В других методах нет semantic IL изменений.
- Исходный/патченный IL: прежний `[120] brtrue.s IL_01b8` → новый `[120] pop`, остальной участок с `Children.Add`/`References++` сохранён (данные `InspectSharedRefs.exe`).
- `VerifyInputIL.exe` — **PASS**, исходные 18 нативных spell/action путей, хуки ввода и сцены не изменились.
- `JitGeometryHook.exe` — **PASS**, CLR2 JIT `Game.Draw`, `FirstPersonJumpState` и geometry hooks выполнен офлайн, без создания Game/GraphicsDevice. `AssemblyName.GetAssemblyName` подтверждает `Magicka, Version=1.10.4.2`.
- Оригинальный `Magicka.exe` остался с SHA256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`; `PolygonHead.dll` и все игровые `Content/XNB` не изменялись.

## Риски, приёмка и границы

Кандидат добавляет повторяющиеся элементы в `parent.Children` (пропорционально фактическому числу вложенных `Load`, прежде список содержал только уникальные объекты). Это увеличивает небольшие управляемые списки на время жизни сцены, но восстанавливает инвариант счётчиков. Действующие сцены могут удерживать дочерние ассеты через другие владельцы, поэтому более ранняя очистка после разгрузки родителя должна проверяться на совместимость с переходами, загрузкой сохранений, катсценами и повторным использованием текстур.

**Не следует менять порядок `Level.State.ApplyState`/`Level.ChangeScene` на `UnloadContent → LoadLevel` без отдельного игрового QA.** Нативный код в `Level.decompiled.cs:121-133,797-805` загружает новую сцену до выгрузки старой; однако воспроизведённый P0 относится к запуску главы из меню и не доказано, что здесь сохраняется предыдущая сцена. Существует риск разрушить данные старой сцены при неудачной загрузке новой. Изолированный патч счётчиков значительно уже по области воздействия.

После сборки **только нового staged EXE**, применения патча **до LAA** и офлайн-тестов необходим санкционированный игровой тест на свежем процессе: одинаковая последовательность глава 2 → меню → глава 1 → меню → глава 2 и несколько повторов, без изменения SaveData оригинала; мониторинг PrivateBytes/VirtualBytes на всей длительности и запись GC/native GPU состояния. Убедиться, что каждый ресурс остаётся валидным при возврате в старую сцену, исчезают ли повторные OOM и сокращается ли накопление памяти. Пока реальная исправность LAA + refcount-патча **не подтверждена**. Результаты завершённой изолированной staged-сборки приведены в `QA_R7_REFCOUNT_CANDIDATE_RU.md`.
