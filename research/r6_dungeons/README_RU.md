# Magicka 1 / r6: продолжение восстановления подземелий (source-pinned runbook)

Дата состояния: **2026-11-10**. Рабочая директория: `/magicka/FirstPersonMod/research/r6_dungeons/`. Это самостоятельный регламент продолжения уже начатой работы, составленный по текущим существующим файлам. Новые игровые ресурсы, бинарные кандидаты и Blender-реконструкции в рамках этого задания **не создавались**. Проверка исходных данных первой очереди реализована в `Validate-NextDungeonBatch.ps1`.

## 1. Фактическое состояние и точное значение статусов

Первичный источник каталога: `rebuild_all/enclosures/rooms_20261109/scene_progress_142.json`, синхронный CSV в той же папке, актуальная копия каталога в offline r3 bundle. На 2026-11-09:

| Состояние каталога | XML-сцены | Что подтверждено |
| --- | ---: | --- |
| `ORIGINAL_TEXTURED_OUTDOOR` | 95 | Исходные текстурированные Blender-модели; в этом статусе есть **40 сцен с `indoor=null`**, поэтому это не 95 доказанно открытых локаций |
| `INTERIOR_RECONSTRUCTION_PENDING` | **32** | Интерьер классифицирован, цельная реконструкция комнаты пока не подтверждена |
| `LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM` | **9** | Выполнялись локальные исправления, остальная комната и маршруты остаются незавершёнными |
| `RECONSTRUCTED_BLENDER_INTERIOR` | **6** | В offline r3 bundle есть редактируемый Blender-результат и связанные MENC для `havindr_s2`, `md_s5S`, `ru_s4s`, `sw_s2S`, `wc_s1`, `wc_s2` |

Всего **142 разных XML-сцены / 131 исходная модель XNB**; `indoor=true` для **47** сцен, `indoor=false` для **55**, `indoor=null` для **40**. Blender-импорт всех 142 исходных сцен был выполнен ранее с контролем геометрии; **готовых восстановленных помещений только шесть**. Ни одна из шести не прошла полноценную FPS QA в игре и не установлена в штатную `Content`. `wc_s1` формально числится среди шести Blender-результатов, однако поздняя интеграционная запись Qoder (2026-11-10, `research/r3_integration/INTEGRATION_NOTE_RU.md`, строки 95–112) отмечает дефект его текущего staged enclosure и принудительное `reconstructed_ceilings=false` до корректного решения.

Источники для работы и их назначение:

| Источник | Что из него допустимо заключать |
| --- | --- |
| `rebuild_all/README_COMPLETE_REBUILD.md`, `README_BLENDER.md` | Проверенная начальная XNB→OBJ→Blender база, оригинальные XYZ в **Y-up**, UV/материалы и исключения импортера |
| `rebuild_all/output/geometry_obj/<scene>.obj`, `.export.json` | Исходная, побитно сопоставленная с XNB visible-only геометрия и доказательство экспорта |
| `rebuild_all/materialized/scenes/**`, `materialized/models_overlay/scenes/**` | Исходные текстурированные Blender-проекты; вторичные native diffuse роли могут быть представлены неполно |
| `rebuild_all/enclosures/coverage_manifest_v3.json`, `generated_v3/*_shell.bin` | Историческое r16-покрытие для анализа, **не готовые проверенные комнаты**; последняя группа — внешний 12-треугольный фон |
| `rebuild_all/enclosures/blender_visual_r16_shader_checked/**` | Образы исходника и r16 для поиска визуальных дефектов; native secondary shader, свет и collision полноценно не воспроизведены |
| `rebuild_all/enclosures/auto_eye_clearance_preflight/results_final/` | **47/47** связок source XNB/OBJ/MENC, **284** исходных affine-локатора, 98 исходных направлений на каждый поддерживаемый глаз; 0 автоматических разрешений на cut volume |
| `rebuild_all/enclosures/native_floor_opacity_47/` | 204 спорных исходных eye, 49 floor roots, 12 комбинаций эффектов, 197 с подтверждённым Color0 и 7 без него; **0** доказанных opaque runtime floor promotion |
| `rebuild_all/enclosures/rooms_20261109/independent_review/` | Независимая offline-проверка шести Blender-комнат, ограниченная сохранёнными файлами и изображениями |

На практике исходный геометрический `ray hit` и `alpha=1` у вершины не устанавливают, виден ли соответствующий треугольник в нативном shader/depth pass. В `native_floor_opacity_47/README.md` все **204** спорных глаз имеют окончательный статус `FAIL_CLOSED_UNVERIFIED` (197 — pass/alpha, 7 — native Color0 declaration). Нельзя переносить логику `ps_006` на другие native pass и объявлять геометрию opaque только по `AlphaMask0`, `AlphaMask1` или изображению Blender.

## 2. Точная следующая партия: главы 1, сцены s2 → s3 → s4

Первая последовательная партия построена по трём ещё не восстановленным интерьерным XML сценам и фиксируется в **`next_batch.json`**. Они используют разные исходные XNB. В отличие от уже исследованных частичных дефектов `ch1_s1`/`ch1_s7`, здесь нет отдельной текущей ручной reconstruction-папки; можно создавать отдельную папку для каждой будущей сцены только после проверки SHA.

| XML сцена | Native модель | Original OBJ triangles | r16 MENC triangles / groups | Source XNB локаторы | Native floor opacity unverified | Source rejected eyes |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `Challenges/chs_dungeons_ch1_s2.xml` | `ch_dungeons_ch1_s2` | 32 454 | 3 540 / 6 | 4 | 3 | 1 |
| `Challenges/chs_dungeons_ch1_s3.xml` | `ch_dungeons_ch1_s3` | 27 418 | 1 556 / 5 | 4 | 3 | 1 |
| `Challenges/chs_dungeons_ch1_s4.xml` | `ch_dungeons_ch1_s4` | 80 511 | 6 664 / 6 | 4 | 4 | 0 |

Суммарно **140 383** исходных треугольника (сумма по трём distinct model), **11 760** треугольников исторических r16, **12** source affine локаторов, **10** условных floor eyes и **2** отклонённых. Согласно 47-сценному preflight, ни одна из этих 12 исходных позиций пока не получила строго доказанного opaque floor; в пределах 98 направлений и двух метров **не выявлены подтверждённые r16 camera blockers**. Это ограничение локальной выборки, а не гарантия свободного прохода сквозь все арки и шахты. В каждом текущем MENC присутствует внешний shell из 12 треугольников; нельзя считать его настоящим потолком или авторизованным кандидатом.

Точная очередность: **s2**, затем проверка перехода s2↔s3; **s3**, затем переход s3↔s4; **s4** с расширенной проверкой маршрутов в более крупной сцене. Для следующей итерации после этой тройки подойдут `ch1_s5`, `ch1_s6`, `ch1_s9`, с повторной оценкой шейдерной непрозрачности и локаторов. Особые случаи `ch1_s7` и `ch1_s1` сначала следует сопоставить с `manual_review_ch1_s7_native` и `manual_review_ch1_s1_*`, чтобы не продублировать чужие исследования.

## 3. Первый обязательный gate — PowerShell 5.1, без Blender и игры

Из папки корня игры `/magicka`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\research\r6_dungeons\Validate-NextDungeonBatch.ps1 -WriteReport
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\FirstPersonMod\research\r6_dungeons\Test-FailClosed.ps1
```

`Validate-NextDungeonBatch.ps1` проверяет 142 JSON + CSV записи, 47 preflight связок, SHA исходных файлов, 204 opacity-случая, полную source-привязку каждого выбранного `XNB`, `OBJ`, `.export.json`, исходного shader-checked render report, r16 MENC, его embedded original XNB path/SHA, версию, байтовую длину всех групп и количество треугольников. Изменение любого закреплённого SHA, числа исходных локаторов, размера/структуры MENC, статуса pending или данных native shader приводит к `FAIL_CLOSED`. При `-WriteReport` меняется только **собственный** `research/r6_dungeons/validation_report.json`. Обычный вызов без параметра `-WriteReport` работает в read-only. Для альтернативного расположения игры предусмотрен `-GameRoot`.

Отрицательный тест создаёт временный JSON **только в этом research-каталоге**, заменяет один ожидаемый XNB SHA на нули, требует ненулевой код и сообщение `FAIL_CLOSED`, затем удаляет только свой временный файл. Ни Blender-импорт, ни re-export 142 сцен, ни изменение XNB/MENC, ни запуск игры не производятся.

Проверенный запуск 2026-11-10: `PASS_SOURCE_PINS_REVIEW_REQUIRED`, **3/3**, отрицательный тест `PASS_NEGATIVE`. Это **прохождение контрольных сумм, схемы и сохранённой provenance-инвентаризации**, а не разрешение использовать r16-оболочку в игре.

## 4. Подготовка индивидуального изолированного исследования

Работать по **одной** сцене. До работы скопировать исходную текстурированную Blender-модель в новую личную папку. Пример для `s2` (если папка уже существует, **не перезаписывать** её; вместо этого выбрать новое имя с суффиксом):

```powershell
$game = (Resolve-Path '.').Path
$mod = Join-Path $game 'FirstPersonMod'
$src = Join-Path $mod 'rebuild_all/materialized/scenes/Challenges/chs_dungeons_ch1_s2.blend'
$case = Join-Path $mod 'research/r6_dungeons/work_ch1_s2_20261110'
if (Test-Path -LiteralPath $case) { throw "Candidate directory already exists: $case" }
New-Item -ItemType Directory -Path $case -ErrorAction Stop | Out-Null
Copy-Item -LiteralPath $src -Destination (Join-Path $case 'source_textured_reference.blend') -ErrorAction Stop
Get-FileHash -Algorithm SHA256 -LiteralPath $src, (Join-Path $case 'source_textured_reference.blend')
```

Затем открыть именно `source_textured_reference.blend` в Blender, проверить координаты native **Y-up**, оригинальную геометрию и видимость объектов. Известные исходные `start0/start1/start2/start3` и floor-root/triangle брать из соответствующего файла `results_final/Challenges/chs_dungeons_ch1_s2.json`; для s3/s4 сменить только имя файла. Пример консольного просмотра этих исходных координат:

```powershell
$d = Get-Content -LiteralPath '.\FirstPersonMod\rebuild_all\enclosures\auto_eye_clearance_preflight\results_final\Challenges\chs_dungeons_ch1_s2.json' -Raw | ConvertFrom-Json
$d.original_xnb_affine_marker_inventory | Select-Object name,signature_offset,source_original_xyz
$d.source_locator_evidence | Select-Object locator,status,source_floor_root,source_floor_triangle,floor_shader_classification
```

При необходимости перепроверить **ровно один** исходный OBJ-импорт в новую папку можно штатным `blender_import.py` (Blender 4.5.14 LTS, путь из `rebuild_all/README_BLENDER.md`):

```powershell
$blender = 'F:\CODEX\Terraria mod\tools\blender\blender-4.5.14-windows-x64\blender.exe'
if (-not (Test-Path -LiteralPath $blender)) { throw 'Set path to installed Blender 4.5.14' }
& $blender -b -t 1 --factory-startup --python-exit-code 1 --python '.\FirstPersonMod\rebuild_all\blender_import.py' -- `
  '.\FirstPersonMod\rebuild_all\output\geometry_obj\Challenges\chs_dungeons_ch1_s2.obj' `
  '.\FirstPersonMod\research\r6_dungeons\work_ch1_s2_20261110\reimport_diagnostic.blend' `
  '.\FirstPersonMod\research\r6_dungeons\work_ch1_s2_20261110\reimport_diagnostic.json'
if ($LASTEXITCODE -ne 0) { throw 'Single-scene Blender import diagnostic failed' }
```

Эта последняя команда **не требуется при успешном source gate**: полноценная исходная `.blend` уже существует. Она разрешена только для повторной диагностики в новом индивидуальном каталоге, не создаёт XNB и не перезаписывает объекты в `rebuild_all/output`.

## 5. Как обоснованно восстанавливать каждое помещение

1. **Снимок источника и карта архитектуры.** Задокументировать пять первичных SHA из `next_batch.json`; из исходных OBJ и Blender выделить по `xnb_root_N` стены, полы, лестницы, закрытые и открытые арки, переходы к соседней сцене, отдельные ловушки и секции; фиксировать world XYZ, материал, UV и оригинальные треугольники. Уровень высоты — **Y**, план помещения — **XZ**. Исторический r16 MENC изучать как гипотезу, включая 12-треугольную внешнюю оболочку, без автоматического принятия её границ.
2. **Подтверждение каждого пути камеры.** Найти все четыре оригинальных XNB affine-маркера; учитывать `REJECTED` и условные `FLOOR_OPACITY_UNVERIFIED` отдельно. Для разрешённых геометрией глаз записывать source floor root/triangle/Y, eye на высоте +1,6, оригинальные sphere r=0,45, cube half=0,4 и source-clear 98 направлений 2 м. Дополнительные дальние лучи и ручные маршрутные сегменты через зал/лестницу/портал обязательны, потому что 2 м недостаточно для доказательства проходимости комнаты. Не конструировать фиктивные spawn из Blender fallback-view.
3. **Поиск замкнутых настоящих контуров.** Для каждого отсутствующего свода или стены установить опорные source faces с обеих сторон, геометрию проёма и допустимую высоту над исходными полами/перекрытиями. Проверять, что ни новая стенка, ни декоративный потолок не пересекают вход, выход, винтовую лестницу, телепорт, шахту или линию видимости. Если исходный контур не установлен, отчёт `FAIL_CLOSED_NO_CANDIDATE` для соответствующего элемента. Никакого заполнения всех heuristic boundary loops.
4. **Материалы и прозрачность.** Каждому новому полигону назначить исходный конкретный donor root из source XNB и родные UV. Доказательства `RenderDeferredEffect` хранить с обеими слоями: `AlphaMask0`, `Diffuse0AlphaDisabled`, `AlphaMask1`, `Diffuse1AlphaDisabled`, `secondLayer`, `Sharpness`, `Color0`, `additive` и source diffuse0/diffuse1 SHA. Для shader pass, где opacity не доказана, держать отдельную классификацию `NATIVE_OPACITY_UNVERIFIED`; контрольных картинок Blender недостаточно для повышения статуса.
5. **Локальная Blender-реконструкция.** Сохранять оригинальные объекты, матрицы и UV/материалы, создавать собственную отдельно названную коллекцию дополнительных сегментов и явные source-owned face IDs. Предпросмотр делать из первоначального и реконструированного файла в одинаковых камерах и настройках, с отдельным сравнением full-height/низкого пола, входа, выхода и лестниц. Записи и рендеры — только `research/r6_dungeons/work_<scene>_...`; запрещается пересохранять чужие исходные `.blend`, старые `rooms_20261109`, `generated_v3`, `output` или `dist`.
6. **Изолированный MENC-кандидат.** Если и только если контур полностью ограничен источником и donor подтверждён, сохранять дополнительную MENC v1 в своей `work_...` папке. Формат: magic `MENC`, version 1, UTF-8 original level XNB path, **32 исходных SHA байта**, группы с donor root и 60 байт на вершину (15 float32, 3 вершины на треугольник). Отсутствие недостающего native pixel/depth pass оформлять как условие приёмки рендера; не удалять целые MENC-группы из-за нескольких ray hits. Для геометрических cut необходимо точное подмножество original MENC group/triangle IDs, source-clear SAT cube и проверка соседних отверстий/архитектурных опор. Удаление глобальных background groups само по себе не считается локальным ремонтом.
7. **Вторичная независимая проверка.** Отдельный валидатор перечитывает сохранённый BIN и BLEND: native original XNB/path SHA, donor/groups/triangle payload и конечность float, идентичность всех source faces и UV, текстуры/упаковку, совпадение XYZ/UV каждого added triangle с MENC (включая backface, если специально добавлен), маршруты, BVH-лучи и сохранённые рендеры. Скрипт проверки должен быть отличен от конструктора и фиксировать SHA своих выводов. Видимость реального XNA/depth/collision и отсутствие gameplay regression останутся непроверенными до отдельного, санкционированного игрового QA.

**Критерий статуса `RECONSTRUCTED_BLENDER_INTERIOR`:** завершённая архитектурная оболочка и понятная топология проходов, исходные объекты/материалы и координаты сохранены, локальный MENC точно соответствует editable mesh, рендеры всех основных секций приняты независимым обзором, в маршруте нет доказанного нового blocker. Если это достигнуто только для входного тамбура, статус остаётся `LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM`. Нельзя переносить Blender approval на `ENGINE_INSTALLED` или `FPS_GAMEPLAY_QA_PASSED` без настоящих проверок.

## 6. Очередь и уже занятые исследования

После s2/s3/s4 отдельно разобрать сцены `ch1_s5`, `ch1_s6` и `ch1_s9`; затем pending `ch2_s3`, `ch2_s5`, `ch2_s7`, `ch2_s9`. `ch1_s9_c1` и `ch2_s2` требуют первичного решения отклонённых native floor eyes, так как в all47 у них все четыре исходные позиции отклонены; `chs_grimlab_build`, `ru_s3s` и `sw_s3` не имеют подтверждённых сериализованных affine-локаторов. Для `chs_dungeons_ch2_s1`, `ch2_s8`, `ch2_s10` уже существуют специализированные локальные исследования; использовать `manual_review_ch2_s1_stairs`, `manual_review_ch2_s8_route`, `manual_review_ch2_s10_platform` как исходную доказательную базу, не дублировать и не считать их полной комнатой. Также существуют отдельные исследования `mi_s2`, `mi_s3`, `havindr_s5`, `havindr_s7BF`, `bf_s4BF`, `tr_s6` и несколько `ru_*`; их `FAIL_CLOSED` решения менять только при появлении нового source-proof. Для `wc_s3` уже восстановлен **только вход** (`rooms_20261109/wc_s3/`), статус каталога остаётся `INTERIOR_RECONSTRUCTION_PENDING`.

Соблюдать принцип **одна сцена — одна новая папка — одна версия candidate — собственные SHA и независимое validation**. Между соседними сценами повторно проверять переходную геометрию, особенно если двум XML соответствует один и тот же native model или локатор находится за пределами основной видимой комнаты. `AGENTS.md` в `FirstPersonMod` и вложенных каталогах на дату составления не обнаружен; если появится новый файл инструкций, прочитать его перед изменениями. Все изменения runtime `src`, общих `tools`, `build`, `dist` и штатных игровых файлов выполняет только координирующий prime после согласования отдельного внедрения.

## 7. Состав проверяемого результата

`next_batch.json` закрепляет ожидаемые первичные SHA и размеры для трёх XML; `Validate-NextDungeonBatch.ps1` выполняет read-only source gate; `Test-FailClosed.ps1` делает отрицательную проверку SHA; `validation_report.json` содержит итог полного успешного прохода. Успех теста фиксирует именно неизменность и согласованность доказательной базы перед первой Blender-сборкой. Следующий исполнитель начинает с нового `work_ch1_s2_...` и оформляет в нём свои `source_map.json`, `geometry_decision.json`, `candidate.blend`/`candidate.bin` только после завершения соответствующих этапов 4–6.
