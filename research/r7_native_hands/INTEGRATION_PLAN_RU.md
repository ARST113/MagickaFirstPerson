# P1 viewmodel: находки и план интеграции (11.11.2026)

## Находки

1. **Эксперимент native hands уже работает в игре.** Живой прогон 10.11 21:30–21:35 (sandbox `stage_anchor`, независимая копия Content) подтвердил:
   - проба читает оригинальный скелет аватара (28 костей) и выделяет подмножество рук из меша `polySurface147`: 2732 треугольника → по 146 на левую и правую руку (порог весов 0.55);
   - оригинальные модели оружия и посоха читаются с нативными материалами (`RenderDeferredEffect`, DXT1/DXT5);
   - кадры `stage_anchor/06_anchor_F9_live.jpg` и `07_anchor_RMB_cast.jpg` показывают золотой посох и серые рукавицы, привязанные к камере, поверх сцены; прицел рисуется после них.
   - журнал `stage_anchor/game_test/NativeHandsProbe.log`: `POSE LEFT … ndc=(-0.42,-0.90)` / `RIGHT … ndc=(0.27,-0.50)` — руки стабильно в кадре.

2. **Тюнинг ещё не проверен.** `stage_tuned/MagickaFirstPerson.dll` (21:41, SHA256 `08C317A1…7703D49D`) содержит поля `LeftRigOffset`, `RightRigOffset`, `StaffVisualScale=0.70`, `WeaponVisualScale=0.83` (уменьшение и разведение рук), но sandbox для него не создавался и в игре он не запускался. Собран он поверх **refcount**-кандидата, а не поверх текущего earlydispose-релиза, поэтому в текущем виде не переносится.

3. **В действующем релиз-кандидате viewmodel отсутствует.** `HandsOverlay` — только прицел; тело скрыто (`HideThirdPersonBody`), но нативный предмет по-прежнему ставится в мировую очередь и висит в world-space у невидимой руки — отсюда «оружие остаётся на месте» и дух после смерти.

4. **Найдена чистая точка подавления мировой модели.** `Pickable.Update` (`Pickable.decompiled.cs:532–566`) добавляет renderable только при `(mVisible & !mIsInvisible) && !HideModel`. Прототип r6 (`PatchMagicka.world_item_integration.patch`) вставляет проверку хука перед двумя вызовами `Scene.AddRenderable*` и при `true` снимает три значения со стека. `Character.Equipment` и `Attachment.Item` публичные (проверено Cecil по оригинальному `Magicka.exe`), значит фильтровать можно по ссылке на предметы слота 0/1 локального аватара, не трогая чужие предметы и не меняя `Item.Update`.

## План правок

1. **src:** добавить в сборку шесть проверенных файлов из `research/r7_native_hands` (namespace `FirstPersonMod.Research.Hands`):
   - `NativeHandsCandidate.cs`, `NativeArmSubsetTrial.cs`, `NativeStaffTrial.cs`, `NativeGeometryProbe.cs`, `NativePoseDiagnostics.cs`, `NativeViewmodelAnchor.cs`.
2. **build.ps1:** добавить эти файлы в список компиляции и `/reference` на `XNAnimation.dll` из папки игры.
3. **tools/PatchMagicka.cs:**
   - в `Game.Draw` после `RenderManager.RenderScene` вставить `NativeHandsCandidate.Draw(object)` **перед** `HandsOverlay.Draw`, чтобы прицел рисовался поверх рук;
   - добавить `InstallItemWorldRenderHook` для `Pickable.Update` (2 очереди), как в проверенном r6-прототипе;
   - расширить итоговую проверку: ровно 1 вызов viewmodel, ровно 1 вызов HUD, ровно 2 вызова подавления предмета, все остальные методы EXE побайтно-семантически неизменны.
4. **src/RuntimeHooks.cs:** `HideEquippedWorldItem(object)` — возвращает `true` только когда FPS-профиль активен и объект совпадает с `Equipment[0].Item` или `Equipment[1].Item` текущего аватара. Логика предмета, привязка, каст и физика не меняются — только постановка в очередь рендера.
5. **Гейтинг:** поведение по умолчанию не меняется — `show_hands=false`, viewmodel рисуется только при F9 и активном FPS. Подавление мировой модели действует при активном FPS (как и скрытие тела), поэтому «дух» оружия исчезает и без F9, а сам посох/оружие появляются по F9.
6. **Сборка/стенд:** новый кандидат `dist/rooms_integration_20261111_qoder_r7_viewmodel` (LAA + early dispose + native viewmodel + подавление item), офлайн-верификаторы `VerifyInputIL`, проверки патчера, сверка хешей оригинала. **Игра не запускается** до отдельной фразы «Внимание: запускаю игру».

## Риски и откат

- Viewmodel — отдельные GPU-буферы на подмножество рук и нативные шейдеры; любая ошибка ловится и переводит кандидат в `ProbeOnly` (рисуется только прицел), игра не падает.
- Подавление item не затрагивает `Item.Update`, каст, кулдауны и подбор; при выключенном FPS (F8) оригинал рисуется как раньше.
- Тюнинг позы (смещения/масштабы) — стартовые значения из `stage_tuned`; финальные подбираются по живым скриншотам.

## Проверка ночной сборки 12.11 (00:10) и её исправление

Сборка `dist/rooms_integration_20261111_qoder_r7_viewmodel_preview` прошла офлайн-проверки частично:

- `Game.Draw`: 1 вызов `NativeHandsCandidate.Draw`, 1 вызов `HandsOverlay.Draw`; `Pickable.Update`: 2 вызова `HideEquippedWorldItem`; LAA 0x122 — **корректно**;
- но `ProbeOnly` в IL инициализируется `true` (в `build.ps1` нет `/define:R7_NATIVE_RENDER_PROBE`), поэтому живой прогон 01:08–01:27 снял только геометрическую пробу и **ни разу не нарисовал руки** (в `NativeHandsProbe.log` нет строк `NATIVE_ARM_SUBSET`/`PREPARED`);
- `PolygonHead.dll` в этом стенде = `51ADA1A0…` (refcount-база), то есть **патч early dispose потерян**; в рабочем релизе стоял `B9593B7F…`.

Исправление: добавить define в `build.ps1`, собрать новый стенд `rooms_integration_20261112_qoder_r7_viewmodel_render` (`stage_preview.ps1 -FixSharedRefs`), затем применить к нему уже проверенный `PolygonHead.FPS.earlydispose.finally.candidate.dll` (`B9593B7F…`) через `VerifyEarlyEffectReleaseIL.exe`, сохранив базовый DLL, и повторить `ValidateOffline.ps1`.

## Живой QA после разрешения

1. F9 on: посох и рукавицы в кадре, не перекрывают центр, двигаются с камерой; ходьба/стрейф/прыжок.
2. Каст ПКМ и Shift+ПКМ, атака Shift+ЛКМ, подбор ЛКМ — эффекты не ломаются, в мире нет второй копии оружия.
3. Смерть и возрождение: нет «духа» оружия на месте гибели.
4. F9 off / F8 off: прицел без рук; полный возврат ванильного рендера.
5. Диалог/катсцена/смена главы: руки не залипают, память не растёт.
