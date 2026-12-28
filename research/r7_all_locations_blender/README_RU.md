# R7 — все 142 локации Magicka: исходная геометрия, Blender и полнота доказательств (только offline)

Состояние на **10.11.2026**. Магистральная матрица сохранена в `FirstPersonMod/research/r7_all_locations_blender/`. Все действия ограничены **новой исследовательской папкой**: исходные `Content/Levels`, XNB, `Magicka.exe`, `PolygonHead.dll`, имеющиеся `.blend`, `rebuild_all/`, `src/`, `RuntimeHooks.cs`, staged-сборки и `dist/` **не изменялись**. **Игра не запускалась**, Blender запускался только в `--background --factory-startup` с `use_scripts=False`, без сохранения открытых исходных `.blend`. Пакет дополняет, но не изменяет рендер-галерею/`quality_matrix_142.csv` другого исполнителя.

## Главные проверенные показатели

| Критерий | Офлайновый результат | Что этот результат означает |
| --- | ---: | --- |
| XML-сцены в исходном `scene_manifest.json` | **142/142 PASS** | XML прочитаны, исходные `<model>`/`Indoor` сопоставлены с XNB и SHA |
| Уникальные файлы исходных XNB-моделей | **131** | 11 повторных ссылок на XNB; два XML указывают на XNB в другом каталоге через `../` |
| Сцены с доказанным `Indoor=true` | **47** | Строгая выборка только по исходным XML |
| Сцены с `Indoor=false` | **55** | Не нуждаются в автоматическом полном roof-контуре |
| Сцены без исходного Indoor-flag | **40** | Нельзя автоматически называть ни indoor, ни outdoor |
| Source XML/XNB/OBJ/export, исходные и textured Blender SHA и QA reports | **142/142 PASS** | Исходные модельные данные и зафиксированные в отчётах производные совпадают |
| Фактические headless Blender `open_mainfile()` | **290/290 PASS** | 142 source `.blend`, 142 diffuse0-textured `.blend`, 6 отдельных reconstructed `.blend` |
| Совпадение количества исходных треугольников Blender с отчётом source | **142/142 PASS** | Структурная проверка целостности оригинальной геометрии, не GPU QA |
| Отсутствующие PNG/внешние file images в открытых `.blend` | **0** | Не означает, что все нативные shader-слои уже собраны как Blender node materials |
| Original `diffuse0`: проверенные пары XNB/PNG | **9 681 привязка, 329 различных assets** | Оригинальные SHA-256 источника и декодированного изображения совпадают |
| **Все** original native shader/material role references | **21 847/21 847 PASS** | Source SHA 653 XNB assets, 651 PNG, 2 TextureCube/12 оригинальных граней |
| Generated v3 MENC (структура + все float32/треугольники) | **47/47 PASS**, 469 936 треугольников | Серийный контейнер source-pinned и не содержит NaN/Inf или вырожденных generated triangles; не одобрен для game |
| Source root-level записи (включая повторные XNB по XML) | **10 263** | 10 243 `Visible=true`, 20 hidden; 15 анимированных meshpart в `hl_s2` (поза time-zero) |
| Исходная геометрия с нулевыми/почти нулевыми полигонами | **2 920 в 77 сценах** | Оригинальные дефекты/особенности, требующие осторожного review; не удалять массово |
| Native collision verification | **0** | XNB render mesh и статическая геометрия `.blend` не доказывают реальную физику персонажа |
| Native RenderDeferredEffect/depth/opacity verified | **0** | Blender preview не равен исходному deferred renderer |
| FPS gameplay validation/автоматически утверждённые потолки | **0** | Запуск игры запрещён; все добавочные enclosure/roof остаются отключёнными |

**Интерпретация.** Результаты PASS доказывают наличие, читаемость и источник-обоснованность **всех существующих** `.blend` и XNB-экспортов. Они не утверждают, что все 47 внутренних архитектур уже реконструированы с замкнутыми стенами/потолком или что они подходят для FPS. Автоматически утверждать generated MENC на основании успешного Blender geometry scan нельзя.

## Строгая матрица 47 indoor

Отдельная итоговая таблица:

- **`indoor_47_source_blender_matrix.csv`** — 47 строк: исходный XML/XNB/OBJ SHA, source native root counts/visibility, source triangles, source `.blend` и textured `.blend` SHA, доступность реконструированного `.blend`, количество оригинальных вырожденных/микроскопических граней, UV/diffuse0, состояние старой shell/MENC, source affine camera locators, floor-opacity blockers, выпускные запреты.
- **`indoor_47_source_blender_matrix.json`** — те же 47 строк и строгая итоговая статистика, привязанная SHA к исходному `auto_eye_clearance_preflight/results_final/summary.json`, `native_roots_index_142.json` и `coverage_142_blender_verified.json`.

| Категория по существующему статусу `rooms_20261109` | Число indoor | Установленный результат |
| --- | ---: | --- |
| `INTERIOR_RECONSTRUCTION_PENDING` | **32** | Импортирована исходная архитектура и исходные материалы, полного нового интерьера ещё нет |
| `LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM` | **9** | Ранее исследованы локальные дефекты, сплошной годной room reconstruction нет |
| `RECONSTRUCTED_BLENDER_INTERIOR` | **6** | `havindr_s2`, `md_s5S`, `ru_s4s`, `sw_s2S`, `wc_s1`, `wc_s2` действительно открыты в Blender, но не сертифицированы в original native renderer/collision/gameplay |
| **Всего** | **47** | **47/47** исходных и текстурированных Blender-пар проходят source face-count проверку |

Для 47 indoor доказаны **4 074 исходных static BiTree-корня** (4 065 `Visible=true`, 9 скрытых) и **1 349 396 исходных native статических треугольников**. Подтверждены исходные текстурные sidecars/имена материалов, но **339** отдельных `diffuse0` material entries остались не привязаны в консервативном Blender-preview. Исходных граней с нулевой/очень малой площадью **926**; исходный Blender сохранён без удаления, склейки, изменения UV и нормалей.

Офлайновая геометрическая проверка `auto_eye_clearance_preflight` по тем же 47 XNB содержит **284 исходные affine locators**: 44 уже имели строгие исходные критерии source-camera/floor, 36 отвергнуты, **204 geometry-clear eyes имеют неопределённую native opacity**. Для этих 204 нельзя считать `Color0 alpha=1`, отсутствие `AlphaMask0` или непрозрачную текстуру PNG эквивалентом правильно выбранного оригинального shader/depth pass. **0** автоматических cut volumes approved. Полные sphere-swept проходы до дверей и по лестницам, включая native collision из игры, не доказаны ни для одной indoor-сцены.

### Ключевые индивидуальные ограничения

`WizardCastle/wc_s1` — **P0**: предыдущий MENC (3 493 треугольника) вызывал серьёзные ошибки стен, пола и кадра в реальном игровом QA; старый двухтреугольный roof pilot также отвергнут. В отдельном ранее завершённом `research/r7_wc_s1_reconstruction/` установлены 10 замкнутых верхних source rim loops и **0** полностью безопасных roof candidates; 9 source eyes, 1 480 из 1 944 original source rays не нашли перекрытия, все 324 почти вертикально направленных вверх также не нашли геометрию. Четыре start camera preflight eye probes ошибочно использовали мебельный root119 как floor; structural root81 лежит примерно на 0,575 world-unit ниже. FX2 `SingleLayer=0`/`Depth=4` CPU selector подтверждён, но compiled technique→pass→shader/depth и реальный sampler/material pass остаются неопределёнными. До отдельного source+shader+collision+playability доказательства выпуск нового MENC **заблокирован**.

`Swamp/sw_s2S` — **P1**: единственная замкнутая малогабаритная исходная roof-гипотеза (4 вершины, 2 треугольника, площадь 11,2464 исходных единиц², 17/17 геометрических точек пола); статус строго **`REVIEW_REQUIRED`**. Проёмы, native depth/opacity и реальные маршруты не проверены, поэтому кандидат запрещено включать в игру.

`Highlands/hl_s2` — **анимированное исключение**: 0 static BiTree roots, 4 top-level animated entities, 16 nested nodes, 15 восстановленных native animated meshparts с **48 409** треугольниками в статической **time-zero** позе, включая жидкость. Сцена и эти 15 объектов проверены Blender offline, но анимационная траектория и shared native material shader недоказаны; `hl_s2.blend` нельзя рассматривать как полностью воспроизведённый анимированный уровень.

`Challenges/chs_vulcanus.xml` и `Versus/vs_havindrarena.xml` указывают через `../` на XNB в других каталогах; матрица проверяет фактические native paths и SHA, поэтому модели не дублируются и не теряются. `WizardCastle/wc_s1` — ещё одно исключение: исторические source OBJ/export лежат в `rebuild_all/exports`, где их SHA валидны, а не в типовом `output/geometry_obj`. Это настоящая особенность исходного workflow, **не отсутствие исходной геометрии**.

## Материалы и эффекты

`material_assets_142.json` содержит source-pinned verification **9 681** attached `diffuse0`, 329 уникальных original XNB texture assets и 329 PNG, а также **565** unlinked material entries: **498** не имеют исходного `diffuse0`; остальные **67** имеют `diffuse0` из `Content/Models`, который не включали в первую консервативную Blender materialization. Их PNG уже были выделены ранее, однако автоматическая перезапись verified source `.blend` ради дополнения материалов запрещена.

`native_texture_roles_21847.json` охватывает **все оригинальные роли**: 21 566 native role references на `Levels/Textures` PNG, 115 на `Content/Models` PNG и 166 native cubemap references. **Все 653 XNB source texture assets SHA подтверждены**; 651 декодированный PNG SHA и **две TextureCube XNB** с 12 исходными PNG-гранями также подтверждены. Нативные кубы оставлены в исходной ориентации XNA Direct3D (six-face native raster): из них не синтезирована ложная environment-панорама.

В историческом `FINAL_material_roles.csv` осталось два **устаревших статуса** `PENDING_OR_UNSUPPORTED` для `wurstmacher_diffuse_0` и `wurstmacher_spg_0`; оба assets по итоговой `FINAL_unique_assets_sha256.csv` уже `PNG_VERIFIED`, с работающими source XNB/PNG SHA. Старый CSV намеренно не редактировался; расхождение зафиксировано по каждой роли в новом отчёте. Приоритет следующего безопасного material/Blender этапа — дополнительный isolated preview с корректными `Content/Models` diffuse0, а затем review native normal/material/SPG/reflection/cube/alpha/depth. Ни одного original native render/depth shader pass binding это исследование не устанавливает.

## Почему 47 MENC PASS не являются готовыми потолками

`menc_payload_47.json`, полученный независимым `MencPayloadAudit.cs`/`Run-MencPayloadAudit.ps1`, повторно извлекает и проверяет **все 469 936** треугольников из 47 оригинальных сгенерированных v3 MENC: `MENC` v1 header, embedded original XNB path/SHA, донорские корни, размеры, отсутствие NaN/Inf во всех позициях/UV/цветах/нормалях и геометрически вырожденных generated triangles. **47/47** проходят только контейнерную/геометрическую проверку. У каждого из 47 последний group содержит 12 треугольников background outer shell; это **не source-verified roof или безопасная gameplay оболочка**. Native depth/alpha/stencil/scene collision и проходные aperture topology не подтверждены. В source runtime остался fail-closed gate, поэтому данные файлы не являются включёнными игровыми assets.

## Окончательные файлы

Все пути ниже относительно **`FirstPersonMod/research/r7_all_locations_blender/`**:

| Файл | Содержание |
| --- | --- |
| `validation_report.json` | Финальный независимый FAIL-CLOSED валидатор, общий PASS со строгими ограничениями релиза |
| `Validate-AllLocations.ps1` | Повторная проверка original native SHA, 142 source и 290 Blender jobs, 10 263 roots, 21 847 roles, 47 MENC, все 47 indoor |
| `Test-FailClosed.ps1` | Отрицательный тест: подменённый SHA исходного XNB должен вызвать отказ `FAIL_CLOSED` |
| `indoor_47_source_blender_matrix.csv` и `.json` | **Строгий приоритетный отчёт по 47 indoor**, source XNB SHA и per-scene blockers |
| `coverage_142_blender_verified.csv` и `.json` | Все 142 source XML/Blender scenes, фактические 290 Blender open/scan, материализация и rebuild QA |
| `coverage_142.csv` и `.json` | 142 XML и 131 source XNB, явные original SHA, hidden/visible roots, stage-independent coverage |
| `native_roots_142.csv` | 10 263 source-pinned оригинальные корни/animated parts: native visible/shadow/material/UV/tris и collider status |
| `native_roots_index_142.json` | Root registry по 142 scene и SHA native root CSV |
| `material_assets_142.csv` и `.json` | По всем 142 сценам проверенные XNB+PNG SHA основной `diffuse0` |
| `native_texture_roles_21847.json` | Оригинальные texture roles (normal/material/SPG/reflection), все source XNB/PNG/cube SHA, два старых статусных расхождения |
| `menc_payload_47.json` | Бинарная структура и per-triangle проверка 47 generated v3 MENC |
| `review_queue_142.csv` и `.json` | 142 сцены с категорией, приоритетом, конкретными препятствиями и следующим допустимым offline действием |
| `blender_jobs.json`, `blender_batches/batch_*.jsonl` | Воспроизводимые 290 source `.blend` попыток и полный per-file audit |
| `Build-Coverage.ps1`, `Make-BlenderJobs.ps1`, `Invoke-BlenderAll.ps1`, `BlenderScan.py`, `Finalize-BlenderAudit.ps1`, `Finalize-Indoor47.ps1`, `Build-NativeRootInventory.ps1`, `Build-ReviewQueue.ps1`, `Audit-AllMaterials.ps1`, `Audit-AllTextureRoles.ps1`, `MencPayloadAudit.cs`, `Run-MencPayloadAudit.ps1` | Все инструменты **только офлайн**, ограниченные собственной research-директорией |

### Проверенные повторные команды

Из `FirstPersonMod`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_all_locations_blender\Validate-AllLocations.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_all_locations_blender\Test-FailClosed.ps1
```

В этой сессии контрольная проверка завершилась статусом:

`PASS_ALL_142_NATIVE_SOURCE_290_BLENDER_9681_TEXTURES_47_MENC_OFFLINE_ONLY`.

Отрицательная проверка завершилась статусом:

`PASS_FAIL_CLOSED_TAMPERED_NATIVE_XNB_HASH_REJECTED`.

Валидатор заново сверяет оригинальные `Magicka.exe`/`PolygonHead.dll` SHA, original XML/XNB/OBJ и source report hashes, file hashes исходных и texturized Blender, valid source 47 MENC, 329 `diffuse0` XNB/PNG и полный native all-assets source catalog, фактические результаты Blender 290/290, 142 scene rows, 47 indoor и native-root inventory. Он создаёт/обновляет только собственный `validation_report.json`; на подделанных данных прерывается с `FAIL_CLOSED` и **не публикует** новый game-ready artifact. Исходная игра не запускается.

## Следующие специализированные блокеры перед реальными исправлениями

1. **32 incomplete interiors**: требуется реконструкция исходно поддержанных стен/перекрытий с непрерывными source-bound wall rims, нативными дверными/лестничными apertures, несколькими уровнями Y и BVH/swept sphere route tests; нельзя закрывать все эвристические дыры сплошными крышами.
2. **9 partial repairs**: локальные candidate files не дают полноценную архитектуру room; нужно доказать source root/triangle anchoring и отсутствие пересечения проходов.
3. **6 offline Blender reconstructed rooms**: геометрическая читаемость и source losslessness оригинала подтверждены, но authored additions пока не прошли нативные shader/depth, коллизию, проходы или FPS/isometric live QA. `wc_s1` с прежним overlay уже продемонстрировала регрессию.
4. **204 неопределённых source floor-opacity camera eyes**: требуется точное native FX2 technique→shader→depth/stencil pass mapping, Color0/UV/alpha sampling, а также исходные проходы и настоящие collision contacts. Нельзя повышать эти случаи до сертифицированных, исходя из цвета PNG или Blender node material.
5. **40 неизвестных indoor-флагов**: определить из исходного уровня фактический характер сцен до геометрической roof классификации; ни один автоматический `Indoor=true` не предполагался.
6. **2920 tiny/degenerate source polygons**: в 77 сценах встречаются малые/нулевые площади; проверять по исходному XNB и shader/visibility, не удалять автоматически, так как это нарушит source identity и может задеть UV/animated geometry.
7. **Материалы и вода**: 565 отсутствующих в preview diffuse0 привязок (498 без исходного слоя, 67 вне первого Levels-only этапа), native texture cube orientation, нормали, material maps, additive/WaterMesh depth/collision не прошли функциональную проверку. Статические XNB/BiTree mesh не удостоверяют коллизию и поведение воды.

Результат может использоваться prime для выбора безопасных Blender-only задач и independent QA, **не для включения новых крыш в игру**. Удаление или изменение оригинальной геометрии, подмена текстурного альфа-теста и автоматическое MENC integration не разрешены.
