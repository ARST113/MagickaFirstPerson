# Отчёт: сборка кандидата P1 viewmodel (12.11.2026)

## Что собрано

Стенд: `FirstPersonMod\dist\rooms_integration_20261112_qoder_r7_viewmodel_render`

Цель: первый корректный кандидат с нативным viewmodel (руки, посох, оружие в camera-space)
и подавлением world-рендера надетых предметов. Игра ещё НЕ запускалась этим стендом
(`game_test\MagickaFirstPerson.log` отсутствует).

## Дефекты ночной сборки 11–12.11 и исправления

Ночной предпросмотр `rooms_integration_20261111_qoder_r7_viewmodel_preview` (запускался
01:08–01:27) содержал два тихих дефекта:

1. **ProbeOnly=true** — `build.ps1` не передавал `/define:R7_NATIVE_RENDER_PROBE`,
   поэтому компилировалась probe-ветка: F9-проба геометрии писала лог, но руки/оружие
   не рисовались (в `NativeHandsProbe.log` нет `PREPARED`).
   Исправлено: define добавлен в `$gameCompilerArgs`; в новой DLL `ProbeOnly=ldc.i4.0`.
2. **Потерян early-dispose** — `stage_preview.ps1` применяет только общий
   `PatchPolygonHead`, поэтому `PolygonHead.dll` остался на refcount-базе `51AD…`.
   Исправлено: создан `Apply-ViewmodelStageEarlyDispose.ps1` (сохраняет базу в `qa/`,
   ставит проверенный B959-кандидат, пишет манифест, отказывается работать на
   запускавшемся стенде).

## Состав стенда и контрольные SHA256

| Файл | SHA256 |
|---|---|
| `MagickaFirstPerson.dll` (= `game_test\`) | `6c87dfacb14f2d6ae65e870becc389431a895347ca630718f2ec84c16ae1ebfd` |
| `PolygonHead.FPS.staged.dll` (= `game_test\PolygonHead.dll`) | `b9593b7f528e1ae36327fd0d8b9c6faf015269ace86a103f0e2e8f36dca64a05` |
| `Magicka.FPS.staged.exe` (= `game_test\Magicka.exe`) | `42f561e5705b1ee28466ac40a4e4435db2eb786bcf0598b5a4164fe83e687334` |

- `PolygonHead` = ранний early-dispose кандидат (B959), база `51AD…` сохранена в
  `qa/PolygonHead.FPS.before_earlydispose.dll`; манифест `early_effect_release_manifest.json`.
- EXE: LAA (Characteristics `0x122`), sharedrefs-патч — семантический diff ровно 1 метод
  (`SharedContentManager/CommonContentManager::Load(System.String)`).
- `game_test\MagickaFirstPerson.ini`: `enabled=true`, **`show_hands=false`** (нужен F9),
  `reconstructed_ceilings=false`, fov 78, `skip_paradox_notice=true`.
- `Content` и `Cursors` — симлинки на оригинальную установку; `SaveData` собственный.

## Офлайн-проверки

- `research\ValidateOffline.ps1` → `OFFLINE_CHECKS_PASSED; game was not started`
  (InputPolicy, SpaceJumpLanding, GeometryLifecycle, OwnershipAndSource, VertexLayout,
  SkyBackground, ReleaseCommand, CutsceneOwnership, VerifyInputIL, VerifyGeometryHook,
  VerifyMouseOwnership, JIT-хуки).
- `Verify-StagedLargeAddressAware.ps1` → `STAGED_LAA_PE32_CLR2_PASS`.
- IL-аудит новой DLL: `Game.Draw` — 1 вызов нативного Draw + 1 HUD Draw;
  `Pickable.Update` — 2 сайта подавления (`HideEquippedWorldItem`), стек выровнен.
- Оригиналы `Magicka.exe` / `PolygonHead.dll` сверены с `.before_firstperson_v11042`.

## Чек-лист живого QA (после фразы «Внимание: запускаю игру»)

1. Запуск через `game_test\Launch-Preview.ps1` (SteamAppId=42910, `-window`).
2. В игре нажать **F9** (в ini `show_hands=false`) — включить руки.
3. F9 вкл: видны обе руки с посохом/оружием, привязаны к камере, каст и атака
   анимируются, предметы не дублируются в мире.
4. F9 выкл: возврат к ванильному виду без артефактов.
5. Смерть/воскрешение: «призрак» оружия на месте смерти не остаётся.
6. Диалог/катсцена/взаимодействие: небо и текстуры не пропадают, руки не ломают кадр.
7. Память: сэмплер как в r7-live (переходы глав — без OOM, пик VA в пределах ~1.8 ГиБ).

## Оговорки

- Смещения/масштабы рига (`LeftRigOffset=(-0.18,-0.06,-0.06)`,
  `RightRigOffset=(0.12,-0.08,-0.06)`, `StaffVisualScale=0.70`,
  `WeaponVisualScale=0.83`, `ViewmodelOffset=(0,-0.55,-1.15)`, FOV 72°) — подобраны
  офлайн, вживую не проверены; возможна подстройка по скриншотам.
- Подавление world-рендера надетых предметов реализовано, но вживую не наблюдалось.
- Переходы глав в этом стенде не гонялись; атрибуция LAA vs early-dispose по-прежнему
  требует A/B или soak 5+ циклов.
