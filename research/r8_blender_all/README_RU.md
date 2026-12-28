# Magicka 1 FirstPersonMod — сборка и офлайн-проверка всех локаций в Blender (r8)

**10 ноября 2026 г.**  **Состояние: полный каталог исходных сцен и офлайн-отчёты PASS; архитектурная реконструкция и FPS-релиз НЕ ПОДТВЕРЖДЕНЫ.**  Работа выполнялась в отдельном `research/r8_blender_all/`. По действующему распоряжению пользователя `Magicka.exe` не запускался. Оригинальные `Magicka.exe`, `PolygonHead.dll`, XNB, OBJ и исходные `.blend` не изменялись.

## 1. Что реально собрано

Главный каталог: `assembled_142/`.

| Артефакт | Проверенный результат |
|---|---|
| `OriginalTextured/` | 142 текстурированных `.blend` по всем 142 игровым XML, SHA-256 исходника и копии совпадают |
| `ExperimentalInterior/` | 6 изолированных экспериментальных `.blend`, проверены SHA-256; разрешения на установку нет |
| `scene_catalog_142.csv`, `.json` | 142 сцены с исходным XNB/OBJ/Blender provenance и категорией |
| `validation.json`, `validate_catalog_142.csv` | Независимая проверка собранного каталога: 142/142 основных, 6/6 экспериментальных |
| `BlenderQA/` | Все 148 каталогных проектов действительно открыты Blender 4.5.14, missing external images 0 |
| `OverviewGallery/` | 142 PNG, `index.html` с поиском, 12 контактных листов и ссылки на соответствующие `.blend` |
| `ExperimentalOverview/` | Дополнительные 6 автоматических PNG экспериментальных интерьеров, исходные `.blend` не сохранялись заново |
| `ExperimentalMatched/Comparisons/` | Шесть сравнений 1280×404: исходная модель и эксперимент при **строго одинаковой** source orthographic Y-up камере |
| `quality_matrix_142.csv`, `.json` | Первичная матрица source/Blender/materialized по каждой сцене |
| `combined_offline_matrix_142.csv`, `.json` | Единая 142-строчная матрица с независимо сопоставленными XNB/OBJ/Blender/roof/Water/QA-ограничениями |

Контрольная проверка `VerifyAndCombine-R8.ps1` дала:

```
R8_FINAL_OFFLINE_PASS sources=142/142 source_XML_indoor=48true/55false/39absent gallery=142/142 cards=142/142 links=284/284 sheets=12/12 experiments=6/6 matched=6/6 curated_diffuse0=9748(+67) water=54/91/83 no_production_roofs=true
```

Все 142 PNG имеют нужный размер 640×360, проходят SHA-256, а все 12 контактных листов имеют размер 1440×1216. Все 142 HTML-карточки содержат существующую ссылку на PNG и соответствующий файл `.blend`: **284/284 работающих локальных путей**. Дополнительно проверены SHA шести обычных и шести matched-camera экспериментальных PNG, а также шесть парных сравнений размером 1280×404. Статус галереи — **обзор исходного расположения геометрии**, не проверка игрового FPS-рендера.

## 2. Независимые источники и объём проверок

Исходный каталог Magicka содержит **165 XML** в исследованной иерархии: **142 игровые сцены** и 23 XML других типов (катсцены/диалоги). Игровым сценам соответствуют **131 уникальный XNB моделей**. Исторический R7-реестр на основании регистрозависимого поиска содержит 47 сцен `Indoor=true`, 55 `Indoor=false` и 40 без указанного тега. **Эта классификация ошибочно исключила ровно одну сцену.** Новая независимая проверка всех 142 исходных XML с регистронезависимым поиском обнаружила в `Ruins/ru_s6BF.xml` исходный тег `<indoor>true</indoor>`, который старый реестр пропустил. Доказанное исходное распределение: **48 сцен с явно заданным `Indoor=true`, 55 с `Indoor=false` и 39 без тега**. Из-за этого все старые 47-строчные interior review и их статусы сохраняются как исторические, но не являются исчерпывающим списком всех `Indoor=true` сцен.

Дополнительный source-pinned IL-аудит `research/r8_indoor_semantics/native_indoor_il.json` выявил, что исходный `Magicka.Levels.GameScene` использует `System.Boolean mIndoor`: конструктор присваивает `Boolean.Parse` при обнаружении XML-тега `Indoor` **без учёта регистра**; при его отсутствии поле остаётся инициализированным CLR-значением `false`. Поэтому для **39** сцен без этого тега эффективный native `GameScene.Indoors=false`, а `Ruins/ru_s6BF.xml` имеет native true. В новой `combined_offline_matrix_142.csv` исходная XML-классификация исправлена; старый `UNCLASSIFIED` и исходный статус реконструкции сохранены в отдельных полях `original_R7_legacy_indoor_class` и `legacy_reconstruction_status`. Для 39 сцен класс `XML_ABSENT_EFFECTIVE_FALSE` не доказывает открытой архитектуры, а лишь фиксирует исходное отсутствие тега и штатное булево значение.

Подтверждённые офлайн-проверки:

1. `rebuild_all/verification/VerifyAllScenes.ps1` — **142/142 PASS** по исходным XML/XNB, проверяемым экспортированным OBJ и отчётам геометрии Blender, включая сохранность оригинальных EXE/DLL.
2. `rebuild_all/validation/VerifyTexturedScenes.ps1` — **142/142 PASS**, **9 681** связанный diffuse0 в первоначальной материализации, **329** задействованных PNG; отсутствующих внешних файлов 0. Из **565** изначально оставшихся без привязки entries **498** не имеют исходного diffuse0, а **67** используют оригинальные изображения `Content/Models` за пределами первого Levels-only этапа. **В собранный r8-каталог включены 36 ранее независимо проверенных overlay `.blend`, которые восстанавливают эти 67 связок. Фактическая gallery/render node count по 142 curated сценам = 9 748, непривязанными остаются 498 записей без исходного diffuse0.** Эти записи не следует считать потерянными XNB.
3. `research/r8_blender_all/Run-AllSceneOpenAudit.ps1` — реальный headless Blender-open **142 исходных + 142 материализованных `.blend` = 284/284 PASS**, без изменений исходников.
4. `research/r8_blender_all/Run-CatalogBlenderOpenAudit.ps1` — реальный headless Blender-open **148/148 PASS** после сборки отдельного каталога.
5. Независимый анализ `research/r7_all_locations_blender/` — **290 Blender-open jobs** (142 оригинальных + 142 текстурированных + 6 реконструированных), финальный отчёт `validation_report.json`: **12 617 проверок**, 142 игровых XNB-source entries, идентификаторы 47 indoor и source-grounded review queue по всем 142 сценам. Его отрицательный тест `Test-FailClosed.ps1` подтвердил отказ на подменённом XNB SHA.
6. Тот же анализ сохранил **21 847 нативных материальных ссылок/ролей** из source XNB, SHA-256 для **653 исходных texture XNB**, **651 декодированного 2D PNG**, **2 cubemap** и **12 decoded cubemap-face PNG**. Сохранение ссылок и хешей не означает воспроизведение нативных FX2/deferred материалов Blender-рендером.
7. Новый `VerifyAndCombine-R8.ps1` независимо соединяет 142 строки `quality_matrix`, 142 `review_queue`, 142 `coverage_142_blender_verified`, 142 `scene_shore_matrix`, 142 `scene_overview`, повторно читает все **142 оригинальных XML** с регистронезависимым `Indoor` и сопоставляет старые 40 кандидатов с независимыми `native_indoor_il.json`/`indoor_semantics_40.csv`. Для каждой строки сверяет имя сцены, исходные XNB SHA между четырьмя реестрами, OBJ SHA, исходный XML SHA для старой группы 40, статус и SHA PNG, 0 missing textures, запрет MENC, а также разницу preview nodes между base и selected models-overlay. Верифицированы **ровно 36 overlay сцен и 67 дополнительных оригинальных `Content/Models` diffuse0 links**, итоговые **9 748** материалов превью. Результат **142/142 PASS**, corrected original XML classification **48/55/39**.

Из **5 112 448** экспортированных оригинальных OBJ-треугольников **5 064 039** относятся к статической BiTree-геометрии, **48 409** — к снимку первого кадра исходной анимации `Highlands/hl_s2.xml`. Специальные случаи: `Highlands/hl_s2.xml` не содержит полноценной статической BiTree-модели для доказательства всей анимации; `Tsar/Tsar_Rlyeh/tr_s3.xml` содержит лишь **2** треугольника статической экспортированной модели. Полнота динамического мира по этим статическим OBJ не установлена.

Два XML (`Challenges/chs_vulcanus.xml`, `Versus/vs_havindrarena.xml`) ссылаются на оригинальные XNB через `../` в соседних папках. Исходный OBJ/export для `WizardCastle/wc_s1` находится в историческом `rebuild_all/exports/`, а не в стандартном `output/geometry_obj/`. Во всех трёх случаях валидаторы используют подтверждённые фактические пути и исходные SHA; ошибочная реконструкция пути по имени XML не допускается.

Контроль исходных нативных root-объектов по 142 сценам охватывает **10 263** записей root/animated mesh, включая **10 243 видимые** и **20** вхождений скрытых root-объектов. **2 920** нулевых/очень малых исходных полигонов обнаружены в 77 сценах: их нельзя массово удалять, сохраняя source integrity. `Visible=false` в оригинале не разрешает насильно делать скрытую геометрию видимой; рендер Blender и исследование XNB необходимо различать.

## 3. Состояние 48 исходных `Indoor=true` сцен и 47 ранее обследованных интерьеров

| Текущее положение | Сцены | Проверенное содержание |
|---|---:|---|
| `INTERIOR_RECONSTRUCTION_PENDING` | 32 | Полная архитектурная реконструкция отсутствует |
| `LOCAL_GEOMETRY_REPAIR_ONLY_NOT_FULL_ROOM` | 9 | Отдельные исправления существуют, объём помещения не восстановлен полностью |
| `RECONSTRUCTED_BLENDER_INTERIOR` | 6 | Экспериментальные `.blend` сохранены, открыты и дополнительно отрендерены; нативный shader/collision/gameplay не одобрен |
| `Ruins/ru_s6BF.xml`: исходный `<indoor>true</indoor>` | 1 | Новый 48-й интерьер: до исправления XML-парсинга исключён из source-review 47 помещений, собственные roof/rim/portal проверки не проводились |
| **Итого** | **48** | **0** новых крыш разрешено к использованию в релизе; **47/48** интерьеров имели историческую source roof/rim инвентаризацию |

Отдельная доказательная таблица worker-3 — `research/r7_all_locations_blender/indoor_47_source_blender_matrix.csv` / `.json`. По ней все 47 интерьерных проектов исходной и материализованной геометрии открыты, оригинальные 4074 статических root-объекта (из них 9 скрытых) дают 1 349 396 нативных треугольников. Blender обнаруживает 926 малых/вырожденных полигонов, для ручной проверки остаётся 339 потенциально непривязанных diffuse0. Исторические MENC-заголовки проверены по источникам для всех 47 сцен, но **их игровая допустимость не установлена**.

Обход по source roof/rim дал **46 исторически классифицированных интерьерных сцен со статусом `SCANNED_NO_SAFE_RIM`** и **1 `REVIEW_REQUIRED` (`Swamp/sw_s2S.xml`)**. `Ruins/ru_s6BF.xml` получает в новой R8-матрице **`NOT_YET_REVIEWED_AS_INTERIOR`** и **`INTERIOR_NEW_SOURCE_XML_TRUE_ROOF_UNREVIEWED`**: ни одна крыша для неё не утверждена, а старый статус `ORIGINAL_TEXTURED_OUTDOOR` остаётся только как legacy provenance. Сам по себе открытый контур и результат геометрического ray test могут происходить из UV seams, намеренно открытого прохода, лестницы, арки, эффектов depth pass или иной геометрии.

Оригинальный floor/eye preflight: **284** исходных affine-маркера, 44 строго прошедших и 36 отклонённых предварительных eye-проверок, **204 наблюдения с недоказанной native opacity пола**; автоматически разрешённых cut-volumes **0**. Перед закрытием помещений требуется проверить исходные дверные порталы, арки, лестницы, мосты, колодцы, материалы, маски и физическую проходимость в конкретных местах.

Предыдущая массовая r16-генерация MENC (469 936 экспериментальных треугольников, 47 структурно сверенных payload) отклонена при визуальной проверке: ошибочное перекрытие арок и лестниц, зависшие потолки, неправильные коробки и атласы. `reconstructed_ceilings=false` необходимо сохранять до настоящих визуальных и игровых доказательств. Источник: `rebuild_all/enclosures/visual_review_20261108.json`.

## 4. Отдельный source-backed аудит WaterMesh и берегов

Актуальные результаты: `research/r7_all_shore_geometry/results/all142_final_20261110/`.

| Параметр | Доказанное количество |
|---|---:|
| Уникальные исходные XNB с декодированной Water-схемой | 53/131 |
| Уникальные Water render meshes | 90 |
| Из них с исходным native collision-enabled switch | 82 |
| Уникальные Water render-only meshes без такого switch | 8 |
| Локации, использующие native Water | 54/142 |
| Water render mesh instances с учётом переиспользования XNB | 91 |
| Из них collision-enabled instances | 83 |
| Render water triangles по инстансам | 358 054 |
| Исходные water index-boundary edges по инстансам | 20 068 |

Флаг `collision_enabled` исходного Water-reader подтверждает, что оригинальный код создаёт соответствующие `WaterMesh`/`IceMesh`, переключаемые состоянием замерзания. Однако **геометрия дополнительных десяти слотов `LevelModel.CollisionSkin` для конкретных сцен пока не декодирована**. Из Water source flags невозможно определить, где именно возникает невидимая стена на берегу. Индексные boundary edges водных и OBJ-моделей не являются подсчитанными отверстиями или доказательством стен.

В исходных сценах `Tsar/Tsar_Rlyeh/tr_s2.xml`, `tr_s7.xml` имеются render-only water-сетки; в `tr_s6.xml` и `Challenges/chs_dungeons_ch1_s6.xml` — одновременно render-only и collision-enabled water patches. В любом случае наличие других коллизий не исключается.

Скрипт `research/r7_all_shore_geometry/Verify-AllShore.ps1` повторно подтвердил **131 исходный XNB SHA, 142 OBJ SHA, 165 XML, 90 Water meshes и 82 collision-enabled Water meshes**. Он не изменяет физику, оригинальные ресурсы или общий мод.

## 5. Галерея и пределы визуальной проверки

Открыть с локального компьютера:

```
FirstPersonMod\research\r8_blender_all\assembled_142\OverviewGallery\index.html
```

В `OverviewGallery/ContactSheets/` расположены 12 JPEG-листов по 12 сцен, последний — по 10. Обзорные PNG получены **Blender Cycles CPU, emission из diffuse0, 1 sample, фиксированная ортографическая камера с осью Y вверх**. Просмотрены первый и последний листы; представлены исходные поверхности, в том числе большие белые плоскости и чёрный фон, что **само по себе не указывает на неисправность**. Галерея пригодна для инвентаризации расположения объектов и выбора локаций для дальнейшей инженерной работы.

В `ExperimentalOverview/` лежат шесть дополнительных PNG из шести *других*, экспериментальных `.blend`. Для более строгого сопоставления создан `ExperimentalMatched/Comparisons/`: у каждого из шести парных изображений исходная и экспериментальная модель отрендерены с **одной и той же source-derived Y-up orthographic камерой**, а не с независимо подобранными bounding-box камерами. Визуально осмотрены пары `WizardCastle__wc_s1.png` и `Swamp__sw_s2S.png`: новые поверхности закрывают часть исходного интерьера при виде сверху, что само по себе не доказывает закрытость игровых объёмов, сохранение проходов или правильность native FPS. Blender-проекты экспериментов намеренно не добавлены в игровой runtime.

Парные материалы для ручной проверки: Havindr/s2 (`assembled_142/ExperimentalMatched/Comparisons/Havindr__havindr_s2.png`), MountainDale/s5S (`assembled_142/ExperimentalMatched/Comparisons/MountainDale__md_s5S.png`), Ruins/s4s (`assembled_142/ExperimentalMatched/Comparisons/Ruins__ru_s4s.png`), Swamp/s2S (`assembled_142/ExperimentalMatched/Comparisons/Swamp__sw_s2S.png`), WizardCastle/s1 (`assembled_142/ExperimentalMatched/Comparisons/WizardCastle__wc_s1.png`), WizardCastle/s2 (`assembled_142/ExperimentalMatched/Comparisons/WizardCastle__wc_s2.png`). Все шесть PNG находятся в отдельном read-only QA-наборе, не в игровых ресурсах.

**Не воспроизведено/не подтверждено:** native XNA/FX2 techniques/passes, deferred light, normal/specular/mask/cubemap composition, Color0 alpha/depth/stencil, native geometry animation вне T0, физический solver, камеры и квестовые переходы, FPS walkthrough, безопасное размещение крыш и MENC. До снятия блокеров нельзя включать автоматические кровли или считать все помещения готовыми.

## 6. Повторяемые офлайн-команды

Команды выполняются PowerShell 5.1 из `D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod`:

```powershell
# Исходные ресурсы (read-only verification)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\rebuild_all\verification\VerifyAllScenes.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\rebuild_all\validation\VerifyTexturedScenes.ps1

# Независимые source + water proof validators
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_all_locations_blender\Validate-AllLocations.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r7_all_shore_geometry\Verify-AllShore.ps1

# Проверка готового каталога и его source SHA (не повторяет сборку)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_blender_all\VerifyAssembledCatalog.ps1

# Проверка 142 PNG, 12 contact sheets, 284 локальных ссылок, XNB/OBJ SHA,
# сборка 142-строчной matrix с source-grounded roof/Water ограничениями
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_blender_all\VerifyAndCombine-R8.ps1
```

`RenderAllOverview.ps1`, `BuildOverviewGallery.ps1` и `RenderExperimentalOverview.ps1` **не предназначены для повторного запуска поверх существующих результатов**: у них явные защиты от перезаписи. Их первоначальные прогоны завершились успешно. При необходимости нового исследования выводы следует размещать в отдельном новом каталоге.

Отдельный контроль исходных исполняемых ресурсов на рабочем компьютере (SHA-256):

```
Content-путь игры: D:\SteamLibrary\steamapps\common\Magicka
Magicka.exe:       D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3
PolygonHead.dll:   AA564D61585B413CE4AB3EDA2585F61568A07377F013274B3B790D3ED0A0D4B8
```

Это исходные, не stage-патченные бинарники. Экспериментальные версии FPS-мода лежат в других каталогах `dist/` и в указанном аудите не применяются.

## 7. Оставшиеся инженерные блокеры

1. **48 native `Indoor=true` сцен:** 47 исторически обследованных исходных интерьеров состоят из 32 незавершённых, 9 с частичным ремонтом и 6 экспериментально восстановленных в Blender. **48-я сцена `Ruins/ru_s6BF.xml` ранее была ошибочно исключена из interior source-review**, требует отдельного анализа порталов, потолков, материалов и коллизий. Разрешённых automatic roofs сейчас 0.
2. **Нативный рендер:** требуется фактический разбор FX2/technique/pass и native Color0/alpha/depth, особенно для 204 сомнительных floor/eye-проверок. Привязка diffuse0 не доказывает непрозрачность или фактическое освещение.
3. **Невидимые берега:** требуется read-only декодер исходных десяти `LevelModel.CollisionSkin` mesh slots по сценам с координатной привязкой к исходным Water triangles. Изменение физических коллизий сейчас не обосновано.
4. **Динамическая геометрия:** одна исходная animated сцена доступна как первый кадр, а отдельные XML имеют очень малый статический экспорт. Необходимо разбирать нативные animated LevelParts для полноценной визуальной реплики.
5. **FPS/runtime:** ветки OOM, native hands/weapon, sky и HUD сохранены отдельно. Падение при Chapter2→menu→Chapter1 не устранено подтверждённым игровым тестом, а кандидат раннего Dispose не завершил live QA из-за действующего запрета запускать Magicka.

Подтверждение отсутствия запуска игры относится ко всем операциям текущей r8-сборки и данного офлайн-аудита. Никакая часть r8 не активирует экспериментальные MENC, не меняет `src/RuntimeHooks.cs` и не изменяет оригинальные исполняемые файлы.
