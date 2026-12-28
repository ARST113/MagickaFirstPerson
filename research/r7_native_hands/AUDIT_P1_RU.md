# P1 read-only аудит native viewmodel

## Вердикт

**Кандидат не готов к интеграции как production viewmodel.** Найдено 4 блокера: world-item может быть скрыт без нативного рендера, viewmodel не использует реальную camera-view матрицу, ошибки оставляют GPU-ресурсы и навсегда включают `ProbeOnly`, а device reset не имеет lifecycle-инвалидирования.

Аудит выполнен только по снимку до параллельных правок:

- `S = D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\backups\pre_r8_subagents_20261124_001015\src`
- `T = D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\tools\PatchMagicka.cs`
- `R = D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\r7_native_hands\REPORT_RENDER_BUILD_RU.md`

Игра не запускалась, сборка и тестовые exe не запускались, `src/tools/dist`, оригиналы и `SaveData` не изменялись. Строки ниже относятся к указанному снимку, а не к текущему `src`.

Степени: **Blocker** — нельзя выпускать/интегрировать; **High** — существенный дефект; **Medium** — дефект надёжности, состояния или hot path; **Low** — ограничение/неоптимальность.

## Блокеры

### P1-01 — Blocker: подавление world-item не синхронизировано с F9, готовностью и конкретным viewmodel-item

**Места:**

- `S\RuntimeHooks.cs:438-458`, особенно `:440-452`;
- `S\NativeHandsCandidate.cs:74-89`, `:105-139`, `:186-213`;
- `T:313-344` — установка hook на обе очереди `Pickable.Update`;
- `R:38`, `:57-59`, `:70` — штатная конфигурация `show_hands=false` и то, что подавление world-item вживую не проверено.

**Почему это дефект:**

`HideEquippedWorldItem` возвращает `true` по условиям `sEnabled && sRemapped && sRenderActive && sAvatar != null`, то есть по FPS-режиму. Нативный рендер требует другой набор условий: `RuntimeHooks.HandsEnabled` (`sEnabled && sShowHands && sDrawActive`, `S\RuntimeHooks.cs:80`), `RenderActive`, `!ProbeOnly`, успешный `Prepare` и `sReady` (`S\NativeHandsCandidate.cs:74-89`, `:137-139`).

Следствия:

- при выключенном F9 world-оружие/посох скрываются, а native viewmodel не рисуется — получается пустой FPS-вид;
- в катсцене/диалоге `sDrawActive=false`, но `sRenderActive` может оставаться `true` (`S\RuntimeHooks.cs:887-899`, `:1131-1185`) — предмет снова скрыт без viewmodel;
- если `Prepare` не удался или staff/weapon пропущены как неподдерживаемые, world-item всё равно скрывается;
- предикаты выбора предмета различаются: candidate берёт `avatar.Equipment[slot].Item` (`S\NativeGeometryProbe.cs:179-185`), а world-gate дополнительно требует `item.Owner == sAvatar` (`S\RuntimeHooks.cs:450-451`). При рассинхронизации equipment/owner возможен дубль.

Постоянного дублирования в штатном пути статически не найдено: IL-patcher действительно перехватывает обе `AddRenderable*` очереди, а detached/thrown items проходят мимо. Но строгой гарантии «либо world, либо viewmodel» нет.

**Минимальный патч:**

1. Ввести один предикат видимости, например `NativeHandsCandidate.ShouldRenderItem(Item item)`, который проверяет `HandsEnabled`, `RenderActive`, `!ProbeOnly`, `RenderEnabled`, `sReady`, допустимый viewport, attached/detached состояние и наличие именно `sStaff`/`sWeapon` для этого item.
2. `HideEquippedWorldItem` должен вызывать этот же предикат, а не независимое условие по `sRenderActive`.
3. Состояние предиката, читаемое logic/render threads, сделать volatile либо публиковать атомарный snapshot; иначе возможен кадр рассинхронизации.

### P1-02 — Blocker: это actor-space overlay, а не гарантированная camera-space ориентация

**Места:**

- `S\NativeHandsCandidate.cs:239-266`;
- `S\NativeViewmodelAnchor.cs:23-55`;
- `S\RuntimeHooks.cs:1174-1184` — реальная FPS-камера имеет yaw и pitch;
- `research\r7_native_hands\NativeViewmodelAnchor.Tests.cs:20-27` — тест anchor использует только translation и `yaw=0`.

**Почему это дефект:**

`TryBuild` инвертирует только `avatar.GetOrientation()`, центрирует руки в actor-space и умножает на фиксированный yaw/offset. Реальные `camera.Position`, `camera.Direction` и `camera.GetViewMatrix(...)` не передаются. Поэтому совпадение с экраном держится лишь на том, что orientation аватара случайно совпадает с camera yaw. Pitch камеры, camera shake, положение камеры и любое расхождение actor/camera orientation не учитываются. Диагностика `NativePoseDiagnostics.Describe` проверяет тот же overlay и не сравнивает его с реальной camera-view.

**Минимальный патч:**

Передать в anchor реальную `Matrix cameraView` текущего канала. Считать midpoint рук уже в camera-space:

`leftCamera = Transform(leftWorld, cameraView)`, аналогично right;

`worldToCamera = cameraView * Translation(-midCamera) * RotationY(viewmodelYaw) * Translation(viewmodelOffset)`.

Для row-vector XNA это сохраняет реальные camera basis/position и позволяет применить camera-space offsets. Добавить CPU-тесты с ненулевыми camera position, yaw и pitch: midpoint должен проецироваться в заданный NDC независимо от actorWorld.

### P1-03 — Blocker: ошибки/resolve failure оставляют ресурсы и навсегда выключают кандидат

**Места:**

- `S\NativeHandsCandidate.cs:87-90` — `TryResolve` failure возвращается без cleanup;
- `S\NativeHandsCandidate.cs:105-109` — dead/null/disposed avatar/device возвращается без cleanup;
- `S\NativeHandsCandidate.cs:92-100` — catch выставляет `ProbeOnly=true`, но не вызывает `ReleasePrepared`;
- `S\NativeHandsCandidate.cs:363-377` — `Fail` также не освобождает ресурсы;
- `S\NativeHandsCandidate.cs:379-393` — `Reset` не сбрасывает `ProbeOnly`.

**Почему это дефект:**

После исключения в `RenderNative` или ошибки placement `sLeft/sRight/sStaff/sWeapon` остаются статически привязанными, `sReady=false`, а `ProbeOnly=true`. Следующие кадры выходят на `S\NativeHandsCandidate.cs:83` и не достигают ни очистки, ни повторного `Prepare`. Даже цикл F9 off/on вызывает `Reset`, но `ProbeOnly` остаётся `true`; восстановление возможно только перезапуском или внешней записью поля. При этом world-gate продолжает скрывать предметы (P1-01).

Публичный overload `Draw(Avatar, GraphicsDevice)` также не имеет внешнего catch: его direct-интегратор получает исключение из `RenderNative`.

**Минимальный патч:**

- на `TryResolve` failure, dead/null/disposed и viewport/lifecycle failure вызывать идемпотентный cleanup;
- в catch и `Fail` освобождать prepared resources, очищать identity-кэш и выставлять `sAttempted=false`;
- не использовать глобальный `ProbeOnly` как латч для recoverable per-avatar/device ошибок; если fail-closed latch оставляется, сбрасывать его на явном F9 off/on или новой avatar/device generation;
- сделать общий core `Draw` приватным и оставить единственную публичную exception-boundary точку.

### P1-04 — Blocker: device reset не инвалидирует кэш; lifecycle-hook для `Reset` отсутствует

**Места:**

- `S\NativeHandsCandidate.cs:123-137` — инвалидирование только по `ReferenceEquals` avatar/device/model;
- `S\NativeHandsCandidate.cs:379-393` — комментарий требует явного integrator вызова `Reset`;
- `T:347-371`, `T:455-459` — в `Game.Draw` внедряются только `Draw`-вызовы, `Reset` не импортируется и не вызывается;
- `S\RuntimeHooks.cs:672-698` — `RestoreBindings` очищает avatar/FPS state, но не native GPU state.

**Почему это дефект:**

При обычном device reset объект `GraphicsDevice` часто остаётся тем же reference, поэтому условие `:123-127` не срабатывает. `IsDisposed` не является надёжным признаком device lost/reset. Если XNA инвалидирует созданные `IndexBuffer`/`Effect`, следующий кадр использует старый `sReady`-кэш, получает исключение и попадает в permanent `ProbeOnly` из P1-03. conversely, при явно disposed device `TryResolve` возвращает failure без освобождения старых ресурсов.

Смена reference устройства и смена avatar/model обрабатываются корректно, но это не покрывает reset того же устройства.

**Минимальный патч:**

Добавить render-thread lifecycle-инвалидирование: `NativeHandsCandidate.Reset()` на transition graphics-device generation/Deactivated-Activated/reset-событии либо эквивалентный hook в `Game`/`GraphicsDeviceManager`. Дополнительно проверять `IsValid` owned resources и пересоздавать их при потере device. Сам `Reset` сделать exception-safe (P1-10), чтобы очистка старого device не помешала очистить статические ссылки.

## Остальные находки

### P1-05 — Medium: восстановление texture state ограничено sampler 0/1

**Места:** `S\NativeHandsCandidate.cs:296-297`, `:347-352`; `S\NativeArmSubsetTrial.cs:306-307`; `S\SkyBackground.cs:121-122`.

**Почему:** candidate сохраняет только `Textures[0]` и `[1]`, тогда как skin effect копирует `DiffuseMap0`, `DiffuseMap1` и `NormalMap`. `SaveStateMode.SaveState` в этом проекте уже отмечен как не восстанавливающий bound textures. Sampler normal map (и любой другой использованный skin sampler) может остаться привязанным после native pass и испортить последующий HUD/additive/native state.

**Минимальный патч:** сохранять и восстанавливать все sampler slots, реально используемые `SkinnedModelBasicEffect`, включая `normalMap0`; точный register подтвердить offline по эффекту. Не выделять новый массив каждый кадр — использовать reusable storage. Stream 0, declaration и index buffer уже сохраняются/восстанавливаются.

### P1-06 — Medium: утечка `BasicEffect` при исключении между созданием и добавлением в список

**Место:** `S\NativeStaffTrial.cs:78-89`, catch `:101-105`.

**Почему:** `part.Effect = new BasicEffect(...)` выполняется до `trial.parts.Add(part)`. Если любой из setter `:82-88` выбрасывает исключение, `trial.Dispose()` видит только ранее добавленные parts и не освобождает текущий effect.

**Минимальный патч:** добавить `part` в `trial.parts` сразу после создания effect либо обернуть инициализацию part в `try/catch` с `part.Dispose()`.

### P1-07 — Medium: `NativeStaffTrial` не проверяет null/disposed/bounds source GPU resources

**Места:** `S\NativeStaffTrial.cs:45-50`, `:53-89`, `:112-136`.

**Почему:** проверяются только item/model/graphics на null. Нет проверок `graphics.IsDisposed`, `sourceEffect.IsDisposed`, null/disposed `VertexBuffer`/`IndexBuffer`/`VertexDeclaration`, корректности `StreamOffset`, `VertexStride`, `BaseVertex`, `NumVertices`, `StartIndex`, `PrimitiveCount` и index bounds. Ошибка проявляется позже на `DrawIndexedPrimitives`, то есть после того как world-item уже мог быть скрыт.

**Минимальный патч:** выполнить preflight по образцу `research\runtime_mesh\ReviewedNativeMeshProbe.cs:90-138`: проверять disposed/null, stride/offset/counts и buffer bounds с `long`-арифметикой; при ошибке освобождать trial и возвращать `false`. Проверять disposed textures перед копированием материала.

### P1-08 — Medium: hot path выделяет два `Matrix[]` на кадр

**Место:** `S\NativeArmSubsetTrial.cs:398-406`; вызовы `S\NativeHandsCandidate.cs:329-330`.

**Почему:** каждая рука каждый кадр создаёт `new Matrix[gameBones.Length]`. Для 80 костей это 2 × 80 × 64 = 10 240 байт на кадр, около 0,6 МиБ/с при 60 FPS только под массивы, плюс GC pressure. Это постоянный hot path, а не prepare.

**Минимальный патч:** хранить reusable `Matrix[]` в каждом `NativeArmSubsetTrial`, выделять только при изменении bone count и заполнять по индексу на месте.

### P1-09 — Medium: синхронный файловый diagnostics I/O выполняется на render thread

**Места:** `S\NativeHandsCandidate.cs:270-277`; `S\NativeGeometryProbe.cs:41-46`.

**Почему:** каждые 1,5 секунды строятся строки pose diagnostics и вызывается `File.AppendAllText` непосредственно после `RenderScene`. Это allocations и потенциальный disk stall в кадре. Логирование не привязано к release/debug режиму.

**Минимальный патч:** отключить pose/file diagnostics по умолчанию в render-сборке (`#if`/config), либо накапливать сообщения и писать вне render thread. Счётчик частоты можно оставить, если он не создаёт строки.

### P1-10 — Medium: `Dispose`/`ReleasePrepared` не exception-safe

**Места:** `S\NativeArmSubsetTrial.cs:25-30`, `:439-444`; `S\NativeStaffTrial.cs:19-22`, `:145-150`; `S\NativeHandsCandidate.cs:370-376`.

**Почему:** если `SubsetIndices.Dispose()` бросит, `ForwardEffect.Dispose()` не выполнится; если один section/part бросит, остальные не освободятся. В candidate первый выброс прерывает весь `ReleasePrepared`, а `Reset` не очищает identity-поля. Особенно важно при device reset/disposed device.

**Минимальный патч:** сначала обнулять ссылку, затем dispose в `try/finally`; продолжать очистку остальных ресурсов после исключения и логировать ошибки. `Reset` должен очистить статические поля даже при ошибке освобождения.

### P1-11 — Medium: terminal `sAttempted` выставляется до preflight, повторной попытки нет

**Место:** `S\NativeHandsCandidate.cs:137`, `:145-163`.

**Почему:** `sAttempted=true` выполняется до проверки hand joints. Транзиентное неготовое состояние (unbound joint, временно недоступные source buffers) приводит к отказу на всю текущую avatar/model/device identity. Для `GetData`/unsupported format намеренный fail-closed понятен, но для transient preflight он блокирует восстановление без смены identity.

**Минимальный патч:** отделить transient preflight failure от terminal unsupported-format failure. Для transient ошибок использовать `sAttempted=false` и ограниченный backoff; terminal отказ кэшировать до явной смены avatar/model/device или F9 cycle.

### P1-12 — Low: depth полностью отключён, взаимное occlusion не реализовано

**Места:** `S\NativeHandsCandidate.cs:280-283`, `:310-330`.

**Почему:** руки всегда рисуются поверх staff/weapon и world geometry; порядок «staff перед руками» не создаёт occlusion без depth test/write. Это признано в комментарии, но остаётся визуальным дефектом кандидата.

**Минимальный патч:** отдельный viewmodel depth pass/target с корректным near/far и очисткой/сохранением depth; простого включения scene depth недостаточно, если world geometry не должна перекрывать near-camera viewmodel.

## Что проверено и признано корректным

- **Ownership/Dispose в штатном пути:** candidate освобождает только созданные им `IndexBuffer` и private effects; исходные `Model`, `Mesh`, `VertexBuffer`, `IndexBuffer` и textures не dispose-ятся (`S\NativeArmSubsetTrial.cs:262-310`, `S\NativeStaffTrial.cs:37-39`).
- **Смена avatar/model/item/device reference:** `S\NativeHandsCandidate.cs:123-136` вызывает `ReleasePrepared` и сбрасывает `sAttempted`.
- **F8/F9 candidate gate:** `RuntimeHooks.HandsEnabled` учитывает F8 (`sEnabled`) и F9 (`sShowHands`); при выключенном candidate вызывает `Reset` (`S\NativeHandsCandidate.cs:74-77`). Дефект P1-01 находится в world-item gate, а не в самом candidate gate.
- **Смерть в обычном порядке updates:** `TryGetPlayer` отвергает dead avatar, `RestoreBindings` выключает FPS state, следующий `Draw` должен очистить candidate. Однако явного death/reset hook нет, а resolve-failure/direct overload пути остаются дефектными (P1-03).
- **GetData у arm subset:** есть cap 8 МиБ, проверка stride/source bounds, проверка `StartIndex + count`, поддержка только явных `Byte4`/`Vector4`, zero-weight padding допускается, неверные weighted bone indices и nonfinite weights отвергаются; исключения `GetData` ловятся и приводят к fail-closed (`S\NativeArmSubsetTrial.cs:183-219`, `:320-390`). Явных `IsDisposed`-проверок нет, но проброс исключения наружу отсутствует.
- **IL-стек world/body suppression:** обе вставки `Pickable.Update` потребляют bool hook и при `true` снимают ровно `RenderData`, `DataChannel`, `Scene`; штатный стек сбалансирован (`T:329-342`). Обе world/additive queue проверяются patcher-ом (`T:479-490`).
- **Render target:** native candidate сам не переключает render target (`S\NativeHandsCandidate.cs:280-283`).
- **Предыдущий `ProbeOnly` build-дефект:** текущий `build.ps1:21` передаёт `/define:R7_NATIVE_RENDER_PROBE`; `R:16-19` фиксирует исправление. Это не устраняет runtime latch из P1-03.

## Сводка по категориям

| Категория | Результат |
|---|---|
| GPU resource lifecycle/Dispose | Blocker: P1-03, P1-04, P1-06, P1-10 |
| Смерть/смена аватара/устройства | Смена reference — pass; смерть косвенно; device reset — Blocker P1-04 |
| F9/F8 gating | Candidate gate — pass; world-item F9 gating — Blocker P1-01 |
| Camera-space ориентация | Blocker P1-02 |
| XNA stack/state restore | Стек queue hooks — pass; texture samplers — Medium P1-05 |
| Дублирование world-item | Штатный путь подавлен; строгой взаимной гарантии нет из-за разных предикатов P1-01 |
| GetData/null/disposed | Arm subset — fail-closed; staff trial — Medium P1-07 |
| Hot path allocations/leaks | Matrix arrays и render-thread log I/O — Medium P1-08/P1-09 |

## Ограничения аудита

- Не проверялись реальное device-reset поведение XNA, FPS, memory soak и визуальный результат; это требует отдельного live QA.
- Точный register `normalMap0` в compiled effect не измерялся; P1-05 фиксирует отсутствие полного restore контракта для всех использованных samplers.
- Чек-лист живого QA в `R:53-62` остаётся невыполненным; статический IL-аудит не доказывает runtime gating/lifecycle.

## Итог P1-интеграции — 24 ноября 2026

P1-01…P1-11 закрыты офлайн-правками. `RuntimeHooks.HideEquippedWorldItem` и native renderer используют один `ShouldRenderItem`; production hook передаёт реальные `Scene.Camera`/`DataChannel`, якорь строится через `Camera.GetViewMatrix` + `TryBuildFromCamera`. Ошибки подготовки/рендера освобождают ресурсы, сохраняют identity для retry с 1-секундным backoff и больше не выставляют вечный `ProbeOnly=true`. Добавлен `Game.mGraphics_DeviceResetting → NativeHandsCandidate.Reset()`.

Дополнительно закрыты полный restore sampler slots, утечка `BasicEffect`, staff GPU/bounds/texture preflight, reusable bone matrices, отключённые по умолчанию render-thread file diagnostics и exception-safe Dispose. P1-12 (отдельный viewmodel depth pass и взаимное occlusion рук/оружия/мира) остаётся открытым.

Обнаруженный CLR2-дефект patcher-а устранён: geometry- и native-hooks теперь используют один набор локальных аргументов `RenderScene`; прежние два набора давали `InvalidProgramException` при JIT `Game.Draw`, несмотря на корректный статический IL.

Финальный staged-кандидат: `dist/p1_integrated_20261124_005720/game_test`. SHA256 staged `Magicka.exe`: `47F8545BB2B8966F4D0B8A6A509DB1D750D22CF0F7B3F05F1713BFE43D176CBB`. Early-dispose renderer: проверенный B959-кандидат, SHA256 `B9593B7F528E1AE36327FD0D8B9C6FAF015269ACE86A103F0E2E8F36DCA64A05`. LAA/PE32/CLR2 metadata прошли проверку; оригинальные `Magicka.exe`/`PolygonHead.dll` не изменены.

Проверки финального stage:

- `ValidateOffline.ps1`: `OFFLINE_CHECKS_PASSED`, включая CLR2 JIT `Game.Draw` и geometry hooks.
- Camera-space anchor: 21/21.
- Отдельный FP animation layer: 4266/4266.
- FPS-5Button input profile: 144/144.
- Интеграционный Cecil IL: camera-space=1, shared item predicate=1, device reset=1, probe latch=0.
- P3 collision decoder: независимый повторный прогон 131/131 XNB, 142/142 сцены, 1441 mesh records, три sequential root-to-EOF proofs; Blender QA 131/131 OBJ и 434/434 объекта.

Игра не запускалась. Визуальный QA, реальный device-reset, depth occlusion и memory soak остаются отдельными live-проверками.
