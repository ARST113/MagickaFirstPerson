# R7: независимое исследование одной безопасной локальной реконструкции `wc_s1`

Дата: 10 ноября 2026 года. Сцена `Content/Levels/WizardCastle/wc_s1.xnb`, исходные координаты XNA **Y-up**, изолированная директория `FirstPersonMod/research/r7_wc_s1_reconstruction/`. Данный этап ограничен исходной геометрией, материалами, CPU-выбором техники, DX9 FX2 shader bytecode и офлайновыми пробами из девяти исходных точек. **Ни игра, ни оригинальные `Magicka.exe`, `PolygonHead.dll`, XNB, ни действующие staged-сборки, ни общие `src/`, `build`, `tools`, `RuntimeHooks.cs` не изменялись.** Blender запускался только в headless-режиме для чтения существующей исходной `.blend`; вывод всех проверок размещён здесь.

## Статус архитектурного исправления

**`FAIL_CLOSED_NO_VERIFIED_SOURCE_BOUNDED_RENDER_DEPTH_ROOF`**. Файл готового MENC отсутствует преднамеренно: независимая геометрическая проверка не нашла допустимых исходных верхних кромок для локальной заплатки над стартовыми точками, а связь нативного `RenderDeferredEffect` с фактически выполняемыми pixel/depth shader pass не доказана. Выдача плоскости без этих двух условий повторила бы ранее наблюдавшиеся дополнительные стены через арки, чёрные вставки, ошибки UV и z-fighting. Снятие существующего runtime-блокирования MENC не разрешено этим исследованием. Визуальные чёрные пустоты не исправлены.

### Подтверждённые исходные данные

| Источник | SHA-256 |
| --- | --- |
| `Content/Levels/WizardCastle/wc_s1.xnb` | `68e8024872ecec93353e63788ba239cd3f54e565de5a3151ec34f0ede76e3d50` |
| `FirstPersonMod/rebuild_all/exports/wc_s1.obj` | `d986382011f91d8bd6164fdd9997319453c38f1c1b2e300006a146bb1b744683` |
| `FirstPersonMod/rebuild_all/materialized/scenes/WizardCastle/wc_s1.blend` | `d340ff350b4de201220fc431313fa5b19c114328d20c132b531559934f4796a0` |
| Исходный `PolygonHead.dll` | `aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8` |
| Отклонённый 2-треугольный `manual_review_wc_s1/wc_s1_local_ceiling_review.bin` | `97598601d508d55f05ccf4d995f43cc4da3e3cfe4935b936a2f16e6b16192d17` |

`rebuild_all/ceilings/all142_complete_blender/roof_candidate_manifest.json` содержит для `wc_s1` 230 исходных верхних рёбер стен, 10 замкнутых rim cycles, **ноль** контуров, прошедших совместную проверку геометрии/размера/плоскостности, и **ноль** approved roof candidates. Старый пилотный потолок в предыдущем независимом `manual_review_wc_s1_roof_validation/` уже признан `REJECTED_AS_SOURCE_UNSUPPORTED`.

## Новая независимая геометрическая проверка

`AuditSourceApertures.py` загрузил исходную Blender-сцену с проверенным SHA и отдельно исключил native `root69` из render BVH: этот root фактически **`Visible=false`** в original XNB, хотя импортированный Blender-объект существует и не имеет `hide_render=true`. Объект содержит 232 вертикальных треугольника в области X=[52.78,75.32], Z=[-13.75,8.71]; он не является потерянным перекрытием стартового зала. Строить рендерный вывод из одного Blender-флага видимости было бы ошибочно.

В BVH включены 119 исходно видимых root mesh и 49 632 доступные треугольные грани. Исходный XNB/OBJ manifest отдельно содержит 49 633 исходных треугольника; происхождение расхождения в одну грань между сохранённым Blender-представлением и исходным счётчиком здесь дополнительно не доказано, поэтому оно не используется для утверждения о конкретной дыре. Проверка не выполняла повторный экспорт и не изменяла исходные поверхности.

Из `auto_eye_clearance_preflight/results_final/WizardCastle/wc_s1.json` взяты **именно сохранённые `source_eye_xyz`**, а не расчёт `marker_y+1.55` (он давал бы ошибочные координаты). Для каждого из 9 исходных start/move/exit probes выполнено 216 BVH ray casts (6 высотных углов 0°, 10°, 25°, 45°, 65°, 85° × 36 азимутов с шагом 10°), длина луча 150 единиц:

| Оригинальный locator | Лучей без исходной геометрии / 216 | 85° вверх, без исходной геометрии / 36 |
| --- | ---: | ---: |
| `start0` | 174 | 36 |
| `start1` | 181 | 36 |
| `start2` | 151 | 36 |
| `start3` | 169 | 36 |
| `move3` | 174 | 36 |
| `move1` | 171 | 36 |
| `move2` | 155 | 36 |
| `move0` | 158 | 36 |
| `exit` | 147 | 36 |

Итого **1 480 / 1 944** направлений не нашли ни одного треугольника исходно видимой сцены, в том числе **324 / 324** направлений с высотным углом 85°. Это прямое доказательство отсутствия достаточной геометрической оболочки в исследованном верхнем полупространстве. Такие лучи ничего не говорят о том, был ли конкретный встреченный пиксель затем отброшен shader pass; они также не заменяют depth/G-buffer capture в игре. При ray cast не применялись native culling, GPU depth или occlusion queries.

Дальше старый двухтреугольный pilot source roof разобран на четыре истинных внешних ребра, на каждом взято по 9 точек. Истинное расстояние до **каменных исходных стен root49..57** в 36 точках имеет минимум **4,36543 world units** (в отдельных точках в радиусе 10 единиц опора отсутствует). Ранее доказанная близость к *любой* геометрии 3,72759 единицы не являлась проверкой опоры на несущие стены. Значит прежний pilot нельзя использовать даже как безопасную минимальную заплатку.

## Критическое уточнение по четырём стартовым eye probes

Проверка исходного XNB выявила, что `source_floor_root=119` для `start0..start3` в старом preflight относится к **`Object/Structure/table_chair00_0.xnb`**, у которого 960 треугольников и границы Y от -3,736 до -1,179. Это импортированная нативная мебель, а не сертифицированная поверхность физического пола. `TraceSourceFloorUV.py` независимо сопоставил preflight face ID **170, 650, 890, 570** с XNB→OBJ исходной геометрией в `root119`: все четыре точки лежат внутри соответствующего треугольника, расстояние до его плоскости 0 в доступной точности, барицентрические UV реконструированы без перемещения полигонов.

Отдельный вертикальный BVH-поиск среди архитектурных корней 80..91 обнаружил непосредственно ниже всех четырёх точек **`root81`**, то есть поверхность исходного архитектурного пола, следующую внизу под мебелью:

| Locator | Старый preflight floor Y, root119 | Архитектурный floor Y, root81 | Разность высот |
| --- | ---: | ---: | ---: |
| `start0` | −3,12961 | −3,70254 | +0,57293 |
| `start1` | −2,64685 | −3,22119 | +0,57433 |
| `start2` | −3,12629 | −3,70380 | +0,57752 |
| `start3` | −2,18642 | −2,76200 | +0,57558 |

Следовательно, прежний расчёт eye Y через `source_floor_y+1.6` для стартовых точек использовал поверхность мебели примерно на 0,575 единицы **выше архитектурного пола**. Это не обосновывает немедленную автоматическую коррекцию камеры на указанную величину: source marker, фактическое положение аватара и контакты его native физического тела должны быть отдельно сопоставлены с игровыми данными. Для `move0` original floor root88 (лестницы), для `move1..move3` root91, для `exit` root89; все эти положения остались неизменёнными в сравнении с исходным preflight.

## Пиксельная alpha и Color0: что удалось проверить

`AuditTextureAlpha.ps1` сверил original native `wc_s1.xnb`, `native_effect_flags.json`, 16 отдельных donor/floor roots с `wc_s1.materials.json`, и для каждого root проверил оригинальную texture XNB SHA и SHA декодированного PNG со статусом `PROVEN_EXACT_SOURCE_AND_PNG`. На 8 уникальных native diffuse0 текстурах декодированная alpha распределяется следующим образом:

| Материал | Диапазон alpha PNG | Пикселей alpha ниже 128 |
| --- | --- | ---: |
| `table_chair00_0` (root119) | **0..255** | **15 140 из 65 536** |
| `marblefloor00_0` (root81) | 255..255 | 0 |
| `wizard_carpet00_0` (roots89,91) | 255..255 | 0 |
| `stairs00_0` (root88) | 255..255 | 0 |
| `stoneedge01_0` (roots53..57) | 255..255 | 0 |
| `wall_stone02_0` (roots49..52) | 255..255 | 0 |
| `wood00_0` (root47) | 255..255 | 0 |
| `woodboards00_0` (root44) | 255..255 | 0 |

Это убедительное доказательство свойств **декодированных оригинальных diffuse0 текстур**, включая полностью заполненную текстурную альфу стен и архитектурных частей. Точный факт покрытия пикселя в игре всё ещё зависит от выбранного native pixel/depth pass, интерполированной vertex alpha, эффекта `Sharpness`, sampler, разрешённости второй текстуры и других состояния рендеринга. `DiffuseTexture0AlphaDisabled=true` для root53..57 и `AlphaMask0=false` сами по себе не дают лицензии использовать произвольную generated MENC-геометрию.

Native `root119` имеет layout без исходного `Color0` (vertex stride 44: Position, Normal, UV, Tangent), а `root89` и `root91` имеют исходный `Color0` Vector4 в stride60, у которого previous source-XNB-native check проверил alpha=1 на всех соответствующих вершинах. У generated MENC установленная константа `Color.a=1` не может исправить видимость нативного стола при отсутствии достоверного pass и не превращает мебель в физический пол.

Для исходных face170/650/890/570 интерполированные UV дают `u≈0.6457–0.6891`, `v≈0.8314–0.8754`. При двух независимых вариантах ориентации V диагностическая выборка PNG дала соответственно alpha **0 и 255** в каждой из четырёх точек (`floor_uv_alpha_diagnostic.json`). Это зафиксировано как **неоднозначность**: оригинальная orientation/sampler addressing/filtering конвенция не доказана, поэтому ни «прозрачный пол», ни «непрозрачный пол» по этим пробам не утверждается.

## FX2 compile-time shader analysis: точное место оставшегося пробела

`AuditNativeShaderBindings.ps1` повторно проверил SHA **оригинального** `PolygonHead.dll`, обоих нативных `RenderDeferredEffectWVTCode.bin` и `RenderDeferredEffectWOVTCode.bin`, а также каждого из **14** встроенных `ps_3_0` байт-кодных payload и их дисассемблированных ASM-файлов. В оригинальных CODE обнаружены стандартная сигнатура DX9 `fx_2_0`, имена семи compiled techniques (`SingleLayer`, `DualLayer`, `SingleLayerReflection`, `DualLayerReflection`, `Depth`, `Shadow`, `AdditiveFresnel`) и строки `Pass1`. Это совпадает с доказанной нативным IL программой CPU selector, где обычный однослойный BiTree использует `Technique=0`, а depth prepass — `Technique=4`.

Важное ограничение: семь обнаруженных последовательно в `.bin` программных payload в каждом варианте (`ps_000`–`ps_006`) **нельзя механически связать** с индексами этих compiled techniques. Не доказано, что `Depth=4` обязательно вызывает `ps_001`, а `SingleLayer=0` обязательно `ps_006`: требуются настоящие compiled FX2 pass-state/PixelShader assignment metadata. Старый read-only `codex_native_pass_mapping_20261109` независимо дошёл до того же ограничения. Пробный `fxc.exe /dumpbin` от текущего Windows SDK не смог дизассемблировать legacy FX2-контейнер целиком; дизассемблирование отдельных `ps_3_0` исходно подтверждено D3DX и проверяется по SHA. В частности, предположения по одной `ps_006` не заменяют разбор `ps_000..005` и реальный выбор WVT/WOVT по аппаратной ветке `SupportsVertexTexturing(Vector4)`.

## Требования для разрешения конкретного MENC

Для нового действительно минимального roof/wall candidate нужны **следующие специализированные результаты**, после получения которых возможен безопасный повторный review:

1. Для выбранного самого маленького участка, прежде всего над `start0..start3`, извлечь из неизменённого native XNB **точные root/face IDs, XYZ, UV, normal и верхние edge-to-edge стыки** обеих стен, доказать замкнутый, геометрически допустимый контур, отдельно исключить все дверные и лестничные проёмы и учесть двухуровневую архитектуру. Проверка должна документировать граничную геометрию, а не выбирать произвольную высоту по Blender preview. Сейчас источник допускает 10 контуров, но 0 удовлетворяют исходным ограничениям.
2. Для donor и floor native `RenderDeferredEffect` получить **compiled FX2 technique→pass→PixelShader metadata** отдельно для main0 и depth4, а также связанные render-state assignments (alpha test/texkill, depth/write, cull, stencil), связывая именно исполняемую программу и её SHA с source-XNB; зафиксировать фактический выбор WVT/WOVT на оборудовании, исходные texture sampler AddressU/V и filter, параметры `Alpha`, `Sharpness`, `VertexColorEnabled`, `AlphaMask0`, `Diffuse0AlphaDisabled`, `Diffuse0Enabled` и возможный второй слой. Для проверки фактического результата необходим ограниченный render-thread logging/capture, не изменяющий видимые кадры или оригинал.
3. Установить **реальные native collision contacts** и FPS camera XYZ в `start0..start3`, `move0..move3`, `exit` при точном положении персонажа; различить архитектурный root81 и мебельный root119, затем провести полные 3D corridor/arch/stair clearance и sphere-sweep тесты без исходного архитектурного перепланирования. Старый geometric-ray preflight в пределах 2 м и новые 1 944 rays — предварительные геометрические измерения, а не проверка проходимости.
4. Для проблемных FPS-пикселей снять один фиксированный кадр **depth/normal/albedo/final** на render thread, с безопасной копией/восстановлением GPU состояния. Только это позволяет разграничить реальное отсутствие треугольников (вход в чёрный background), texkill/отсечение или слишком тёмное освещение. Продолжить лишь на изолированном staged-кандидате по согласованию с prime; не в этой исследовательской ветке.

Наличие на диске исходного native XNB, проверенных SHA материалов и исправных Blender-превью ещё не доказывает одного из пунктов, необходимых для автоматического включения нового перекрытия. Производственный загрузчик из R7 продолжает fail-closed. По этой причине **полезным итогом является строго локализованный proof blocker без выдачи неподтверждённого MENC**.

## Состав пакета и повторение проверок

`AuditSourceApertures.py` → `source_aperture_audit.json` — геометрический BVH с исходно видимыми XNB-root, девять eye, 1 944 rays, 36 source-wall edge probes, независимый структурный пол.

`TraceSourceFloorUV.py` → `floor_uv_alpha_diagnostic.json` — точные XNB face IDs и UV root119, две неоднозначные sampler-V выборки.

`AuditTextureAlpha.ps1` → `texture_alpha_audit.json` — 16 native roots, XNB/PNG SHA, histogram alpha восьми исходных текстур.

`AuditNativeShaderBindings.ps1` → `shader_binding_audit.json` — original DLL, FX2 CODE, 14 ps payloads/ASM SHA и точный неподтверждённый pass-binding статус.

`source_proof_manifest.json` — source-pinned SHA, результаты, `candidate_bin=null`, `approved_roof_triangles=0`, статус `FAIL_CLOSED`.

`ValidateSourceProof.ps1` → `validation_report.json` — независимая фиксация исходных SHA и строгие 9-eye/roof/texture/PS/UV тесты. `TestFailClosed.ps1` проверяет отказ на подделанном числе лучей с удалением временного файла.

В PowerShell из `FirstPersonMod`:

```powershell
$blender = (Get-Command blender.exe).Source
& $blender --background --factory-startup --threads 2 --python-exit-code 1 --python research/r7_wc_s1_reconstruction/AuditSourceApertures.py
& $blender --background --factory-startup --threads 2 --python-exit-code 1 --python research/r7_wc_s1_reconstruction/TraceSourceFloorUV.py
powershell.exe -NoProfile -ExecutionPolicy Bypass -File research/r7_wc_s1_reconstruction/AuditTextureAlpha.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File research/r7_wc_s1_reconstruction/AuditNativeShaderBindings.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File research/r7_wc_s1_reconstruction/ValidateSourceProof.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File research/r7_wc_s1_reconstruction/TestFailClosed.ps1
```

Все перечисленные source data и результаты SHA уже получены и закреплены в `source_proof_manifest.json`. Повторный Blender/Powershell аудит при изменении исходных материалов намеренно потребует отдельного review manifest, поскольку валидатор отвергает изменённый SHA, а не принимает новый результат без проверки. Игровые процессы не запускались; сборок `MagickaFirstPerson.dll` и MENC в этой директории нет.
