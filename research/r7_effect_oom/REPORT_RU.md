# P0: XNA Effect.CloneEffect OOM после Chapter 2 → меню → Chapter 1

**Дата:** 2026-11-10. **Итог:** обнаружено и офлайн проверено одно точечное изменение жизненного цикла D3DX shader clones: освобождать корневой `Effect` непосредственно после создания трёх `RenderData` material snapshots, **до чтения следующего BiTree root**. Реальная игровая успешность данного кандидата ещё не подтверждена; оригинальные данные, EXE/DLL, общий `src`, `stage_preview.ps1` и активные `dist` не модифицировались. Игра worker-4 не запускалась.

## 1. Наблюдаемый отказ и пределы измерений

Лог: `dist/rooms_integration_20261110_r7_refcount_candidate/game_test/errorReport_2026.11.10-09.11.59_(1).txt:1-38`. Реальный `PID=13036`, выход после Chapter2 → menu → Chapter1, в 2026-11-10 **21:11:59** (UTC+3). `LoaderThread`: `Microsoft.Xna.Framework.Graphics.Effect..ctor(GraphicsDevice, Effect cloneSource)` → `PolygonHead.Effects.RenderDeferredEffect.Read` → `BiTreeRootNode..ctor` → `BiTreeModel.Read` → `LevelModel..ctor` → `SharedContentManager.Load` → `GameScene.LoadLevel` → `PlayState.Initialize`. Это ошибка создания очередного **клона** Direct3D эффекта; полная компиляция шейдера уже не происходит на каждом root.

`research/r7_release/r7_refcount_live_memory.csv`: 545 измерений с 18:02:35.368 UTC до **18:11:58.826 UTC**, за ~0.2 секунды до timestamp записи crash. Последние: `VirtualBytes=1,976,205,312` (≈1.840 GiB), `PrivateBytes=1,148,616,704` (≈1.070 GiB), `WorkingSet=596,520,960`, 1611 дескрипторов. За последние четыре записи `VirtualBytes` увеличились на **166,588,416 байт**, `PrivateBytes` на **205,238,272 байта**. Эти процессы мониторинга показывают рост при загрузке сцены, но не конкретный native allocation, в результате которого D3DX вернул ошибку. Игра исполнялась на Windows 11 x64, Magicka staged COFF `Characteristics=0x0122` (`LAA=true`). LAA и отдельный SharedContentManager refcount fix оба **не решили** воспроизведённый P0.

`Xna31Effect.native.cs:302-328`: защищённый `Effect(GraphicsDevice, Effect cloneSource)` вызывает нативный `ID3DXEffect::CloneEffect` и преобразует отрицательный HRESULT. `Xna31Helpers.native.cs:208-214`: именно `0x8007000E` (`E_OUTOFMEMORY`) выбрасывает `System.OutOfMemoryException`; `:165-166` явный `0x8876017C` (`D3DERR_OUTOFVIDEOMEMORY`) соответствовал бы `OutOfVideoMemoryException`. Таким образом, удалось отличить **наблюдаемый E_OUTOFMEMORY** от явного DX9 `OUTOFVIDEOMEMORY`; это не исключает влияния видеодрайвера или внутренних native allocations. В crash-report отсутствует исходный числовой HRESULT, но соответствие определяется по коду exact XNA 3.1 для этого stack frame.

Для работающего изолированного `PID=2572` prime получил read-only VirtualQueryEx CSV `research/r7_release/r7_native_draw_vad.csv`: ~3028 областей, `VirtualBytes≈1,808,064,512`, свободных low-2GiB `342,749,184` байт, largest contiguous low-free **64,655,360** байт; high-2GiB free ~**2,144,088,064** байт, largest contiguous ~**2,142,633,984** байт, high committed `1,650,688` байт. Это **другой PID, до ошибки**, а не карта VA в момент аварии PID 13036. Она доказывает, что после LAA процесс может использовать высокую область и не ограничен глобальным потолком 2 ГиБ, но нижняя область уже фрагментирована. Требования `D3DXEffect::CloneEffect` к диапазону адресов и его largest allocation пока неизвестны.

## 2. Почему обычный EffectPool или принудительный GC не дают проверенного решения

`SharedEffect.native.cs:6-38`: `SharedEffect` уже хранит shared **base Effect** в статическом словаре по `byte[] CODE`, а каждый материал наследует `Effect` clone. `RenderDeferredEffectWVTCode.CODE` — один `static readonly byte[32736]`, WOVT — один `static readonly byte[34032]`; повторной полной компиляции для каждого материала нет. `RenderManager.decompiled.cs:312-327` создаёт общий `EffectPool`, применяемый к оригинальному базовому шейдеру. Повторное создание пула или изменение ClonePool здесь не обосновано.

`PlayState.decompiled.cs:1385-1394` освобождает прошлый `sRecentPlayState` при инициализации нового, а `PlayState.Dispose:2484-2594` вызывает `mLevel.Dispose`, `mContent.Unload/Dispose` и **GC.Collect → WaitForPendingFinalizers → GC.Collect** после очистки. Второй дополнительный GC в этом месте уже выполняется в оригинальной логике. `Level.ChangeScene:797-805` и `Level.State.ApplyState:121-133` загружают новую сцену до выгрузки старой; менять порядок без сохранения гарантий при сбоях и при одновременном использовании данных опасно.

## 3. Точное найденное место избыточного пика памяти

`BiTreeModel.native.cs:184-203` сначала последовательно создаёт все `mBiTrees[i] = new BiTreeRootNode(...)`. `BiTreeRootNode` читает для каждого root `mEffect = ReadObject<Effect>()`, который создаёт отдельный **XNA/D3DX clone** (`RenderDeferredEffect.Read:658-692`). Только **после завершения всех roots** `BiTreeModel.Read` создаёт `mRenderData[3][N]` и три `RenderData` для каждого root. `BiTreeModel.Dispose:227-245` обычно освобождает `mBiTrees[i].Effect` лишь при выгрузке всей модели. Для `wc_s1` исходная инвентаризация содержит **120 BiTree roots**, для `wc_s2` — **53**; в нагрузке одновременно удерживаются O(N) clone-объектов и растёт давление на нативный allocator.

`BiTreeModel.RenderData::.ctor:53-103` использует root effect только для hash типа, расчёта техники и `mAdditiveMaterial.FetchFromEffect` либо `mRenderDeferredMaterial.FetchFromEffect`. `RenderDeferredMaterial.native.cs:8-94` и `AdditiveMaterial.native.cs:6-45` — **value structs**, явно копируют scalar flags, цвета, трансформации и managed ссылки на `Texture2D`/`TextureCube`; поле самого `Effect` у них отсутствует. При рендеринге `RenderData.Draw` и `DrawShadow` применяют snapshot к **аргументу iEffect**, предоставленному `RenderManager`, и используют корневые vertex/index buffers, без обращения к `root.Effect`. Read-only кроссреференс-скан полного оригинального `Magicka.exe` и `PolygonHead.dll` (`Scan-BiTreeEffectUses.cs`, `bi_tree_effect_crossrefs.txt`) обнаружил **только** `RenderData::.ctor` и `BiTreeModel.Dispose` как читателей `BiTreeRootNode.Effect` (и технический `get_Effect`). `Dispose` уже проверяет `!Effect.IsDisposed`.

`Xna31Effect.native.cs:604-610,653-694` доказывает, что `Effect.Dispose()` освобождает нативный объект через `GraphicsDevice.Resources.ReleaseAllReferences`, идемпотентно и с `GC.SuppressFinalize`. Следовательно, после **трёх успешных снимков** на root больше не требуется живой `ID3DXEffect` clone. Текстурные XNB остаются под учётом SharedContentManager и удерживаются managed material snapshots. Базовый общий `Effect` и рендерные эффекты RenderManager сохраняются.

## 4. Узкий кандидат: streaming snapshot + immediate Effect.Dispose

Изолированный `PatchEarlyEffectRelease.cs` (Mono.Cecil, принимает только `PolygonHead.FPS.staged.dll` и создаёт **новый** результат) переписывает ровно один метод `PolygonHead.Models.BiTreeModel.Read(ContentReader)`:

- Сразу выделяет `mBiTrees[N]` и три `mRenderData[channel][N]`, сохраняя оригинальное количество и типы массивов.
- Для каждого root читает XNB через **оригинальный** `BiTreeRootNode` constructor, затем создаёт **все три** `RenderData` snapshots с исходным `root`, после чего в `finally` вызывает `root.Effect.Dispose()` и только потом читает следующий root.
- В `finally` освобождение выполняется и при исключении во время формирования snapshots. При исключении *внутри* самого `BiTreeRootNode` constructor нет построенного объекта, и очистку его частично созданных ресурсов кандидат не гарантирует (то же ограничение имеет оригинальный reader).
- `mBiTrees`/`mRenderData`, их поля, рендерные методы, vertex buffers, index buffers, материалы, XNA read patterns и обработка сцен больше нигде не меняются.

Цель — уменьшить число **одновременно активных D3DX effect clones во время чтения одной модели** с максимум N до максимум 1 (не считая общих базовых и других shader effects), тем самым снизить пик использования native memory. **Уменьшение реального VA и устранение P0 ещё не измерены в игре.** Корректность source-level подкреплена ссылочными сканами; сторонние модификации, использующие `Root.Effect` после загрузки, могли бы несовместимо обращаться к уже disposed wrapper (в штатных Magicka+PolygonHead прямых ссылок нет).

## 5. Файлы, доказательство и проверка

| Проверка | Результат |
|---|---|
| Compile isolated Mono.Cecil patcher | `PASS` |
| `PatchEarlyEffectRelease.exe` на копии r7_refcount staged PolygonHead | `BI_TREE_EARLY_EFFECT_RELEASE_CANDIDATE_PASS` |
| Semantic IL compare исходного и кандидата (весь PolygonHead) | **2 979 элементов, ровно один изменённый метод: `BiTreeModel.Read`** |
| JIT в реальном CLR2, без запуска game/device | `BI_TREE_EARLY_EFFECT_RELEASE_CLR2_JIT_PASS`, метод `Read` + `RenderData::.ctor` |
| Независимый structural verifier: снимки, finally, доступы к effect, material snapshots | `EARLY_EFFECT_RELEASE_STATIC_PROOF_PASS` |
| Целостность оригиналов Magicka/PolygonHead | исходные контрольные SHA256 не изменены |

| Артефакт | SHA256 |
|---|---|
| Входной `dist/rooms_integration_20261110_r7_refcount_candidate/PolygonHead.FPS.staged.dll` | `51ADA1A0A5E3964DD4D722423841FCADCF26748F5D1DCBF2351EE2BB3C144CC7` |
| **Готовый изолированный кандидат** `research/r7_effect_oom/PolygonHead.FPS.earlydispose.finally.candidate.dll` | `B9593B7F528E1AE36327FD0D8B9C6FAF015269ACE86A103F0E2E8F36DCA64A05` |
| Оригинальный `/magicka/PolygonHead.dll` | `AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8` |
| Оригинальный `/magicka/Magicka.exe` | `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3` |

`earlydispose_finally_semantic_il_diff.txt` и `.details.txt` содержат исчерпывающее сравнение методов. `bi_tree_effect_crossrefs.txt` содержит использование `Root.Effect`. `Inspect-ProcessVAD.ps1` — отдельный **только читающий** VirtualQueryEx-зонд, тест PowerShell syntax и на стороннем PowerShell PID прошёл; запускает только процесс диагностики, никогда игру, и запрашивает `PROCESS_QUERY_INFORMATION` (без `VM_READ/VM_WRITE/VM_OPERATION`).

**Статус для prime:** кандидат готов к сборке в НОВОМ изолированном stage и игровому QA. Он не включён ни в одну действующую сборку. Точные команды — `INTEGRATION_RU.md`. Если memory pressure/ошибка повторятся, нужны два read-only VAD снимка на одном PID перед новым `PlayState.Initialize` и в момент загрузки следующего BiTree; дополнительно native allocator stack/ETW D3DX/UMDH для конкретного `E_OUTOFMEMORY`, статистика D3D resource memory/VRAM и число живых Effect clones. Нельзя интерпретировать `VirtualBytes≈1.98 GB` как доказательство 2-ГиБ глобального лимита LAA-процесса.
