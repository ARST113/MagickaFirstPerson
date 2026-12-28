# R8 — доказанная семантика `Indoor` в оригинальной Magicka 1: 40 ранее неклассифицированных XML

Дата: **10.11.2026**. Исследование полностью **OFFLINE** и **read-only** по отношению к Magicka, `src/`, `dist/`, ранее созданным `r7/` и `r8/` и оригинальным `Content/Levels`. Все новые файлы размещены исключительно в `FirstPersonMod/research/r8_indoor_semantics/`. Игра **не запускалась**, оригинальный XNB и CLR assemblies не исполнялись. Анализ IL выполнен через **Mono.Cecil**, который читает байткод как метаданные. Изменений общих каталогов и автоматического включения реконструкции крыш не было.

## Установленная корректировка исходного каталога

**Исходная категория R7 «40 XML без Indoor» содержала одну ошибку case-sensitive извлечения.** В `research/r7_all_locations_blender/coverage_142.json` атрибут `indoor` получен способом, распознающим только написание `<Indoor>` с большой буквы. В исходном `Content/Levels/Ruins/ru_s6BF.xml` фактически задано **`<indoor>true</indoor>`** в нижнем регистре. Оригинальный `GameScene` сравнивает имя тега с **`StringComparison.OrdinalIgnoreCase`** и поэтому распознаёт его как истинный `Indoor`.

| Состояние | Старая 142-scene R7 сводка | Доказанное фактическое состояние из native IL + case-insensitive XML |
| --- | ---: | ---: |
| Исходный XML явно задаёт `Indoor=true` | 47 | **48** |
| Исходный XML явно задаёт `Indoor=false` | 55 | **55** |
| Исходный тег `Indoor` действительно отсутствует | 40 по прежнему extractor | **39** |
| Итого исходных сцен | 142 | **142** |

Среди **прежних 40 строк** по итогам нового сканирования: **39** имеют `xml_indoor_flag_state=ABSENT_DIRECT_CHILD`, **1** (`Ruins/ru_s6BF.xml`) имеет `EXPLICIT_TRUE_CASE_INSENSITIVE_NATIVE_TAG`. Их **эффективные значения оригинального `GameScene.Indoors`** составляют соответственно **39×false** и **1×true**. По доказанной семантике оригинального конструктора `GameScene` теперь нет `UNKNOWN` среди этих 40, хотя доказательство **физически закрытого/открытого архитектурного пространства** отсутствует для всех 40.

`Ruins/ru_s6BF.xml`:

```xml
<Scene>
    <model>ru_s6BF</model>
    <indoor>true</indoor>
```

Оригинальная сцена имеет SHA-256 XML `f4ff35c44436d8417771410132825df2ed1085702b3406d071ea65e6935d0da8`, оригинальный `Content/Levels/Ruins/ru_s6BF.xnb` — `627919acbc9f32b6bfb832f9c642fc5e54db8b30461436c8bff9086ae439f044`. Значение `true` доказано исходным XML и нативным IL, **не** распознаванием картинки или формой модели.

Эта сцена должна рассматриваться как **48-я исходно помеченная indoor-сцена** в дальнейшей семантической инвентаризации. Предыдущая **47-комнатная Blender-инвентаризация не изменялась** и по-прежнему доказывает только проверенные ранее 47 сцен; автоматически переносить её геометрические результаты на `ru_s6BF` нельзя. Отдельная исходная/Blender запись `ru_s6BF` присутствует среди 142 исходно проверенных сцен, но полного source-bound потолка с native collision/depth доказано не было.

### Дополнительный источник-обоснованный обзор `Ruins/ru_s6BF` в Blender

По отдельному запросу prime выполнена ещё одна **строго read-only, headless Blender**-проверка именно этой 48-й сцены: `48th_room_review/ReviewNativeSourceRim.py` → `48th_room_review/ru_s6BF_source_rim.json`. Скрипт открыл исходный текстурированный Blender-проект, повторно сверив SHA-256 неизменённых XML, XNB, OBJ, exporter metadata и `.blend` с предыдущей 142-scene матрицей. Обнаружены **19 исходных видимых mesh roots / 15 611 треугольников**, 24 062 уникальных исходных пространственных рёбра при квантовании 0,001 world unit, **1 291** ребро с единичной инцидентностью и **0** рёбер с инцидентностью более двух. Из **1 549** горизонтальных верхних рёбер предполагаемых вертикальных стен **0** одновременно принадлежат open source edges по консервативному простому критерию. Отдельных замкнутых циклов в таком подмножестве не обнаружено. Этот критерий **не является исчерпывающим алгоритмом поиска безопасных source wall rims**: другие типы архитектурных кромок могли быть отфильтрованы.

Из оригинальных XML-действий извлечены точные имена локаторов движения `move0`, `move1`, `move2`, `move2_0`–`move2_3`, `move3` и checkpoint `move`; они **не доказывают геометрическое положение дверей или порталов**. Количество подтверждённых native doorway/collision passages, исходных подходящих крыш и новых approved MENC остаётся **0**. Геометрические измерения сопровождаются явными запретами `native_render_deferred_depth_alpha_pass_verified=false`, `native_collision_contact_and_camera_routes_verified=false`, `generated_MENC_candidate=null`. Проверка факта `Indoor=true` не превращает исходную сцену в сертифицированную закрытую комнату, но показывает её как приоритетную для последующего независимого source/roof/portal-аудита.

## Точное чтение в оригинальном `Level` / `GameScene`

Исходные assembly SHA:

- `Magicka.exe`: `d745d9e7a0f6e316f76ef64d611dc323cc189a64b8c07e2caeb7bdb42b7373b3`.
- `PolygonHead.dll`: `aa564d61585b413ce4ab3eda2585f61568a07377f013274b3b790d3ed0a0d4b8`.

Идентичности проверяются непосредственно по оригинальным байтам, до чтения IL. Исходный `Magicka.Levels.Level.ReadScenes(XmlNode, string, ContentManager)` создаёт `GameScene` с передачей `XmlDocument` и других аргументов инструкцией `IL_0069 newobj GameScene::.ctor`; в оригинале **ровно один** статический direct constructor call site этого типа. Конструктор `Magicka.Levels.GameScene::.ctor(...)` имеет metadata token **`06002107`**; свойство `get_Indoors()` — token **`06002124`**.

Критический IL исходного конструктора:

```text
IL_02C4 callvirt System.String System.Xml.XmlNode::get_Name()
IL_02C9 ldstr Indoor
IL_02CE ldc.i4.5
IL_02CF callvirt System.Boolean System.String::Equals(System.String,System.StringComparison)
IL_02D4 brfalse.s IL_02ED
IL_02D6 ldarg.0
IL_02D7 ldloc.s V_8
IL_02D9 callvirt System.String System.Xml.XmlNode::get_InnerText()
IL_02DE call System.Boolean System.Boolean::Parse(System.String)
IL_02E3 stfld System.Boolean Magicka.Levels.GameScene::mIndoor
```

Значение enum `System.StringComparison` **5** — `OrdinalIgnoreCase`. Следовательно, регистр букв в названии `<indoor>` не влияет на результат; значение содержимого разбирается стандартным `bool.Parse`, а не эвристикой из названия XNB-модели.

`mIndoor` — **обычное нестатическое поле `System.Boolean`** без явного инициализатора; у свойства `Indoors` нет setter. В original assembly обнаружена **ровно одна** IL-инструкция `stfld mIndoor`, приведённая выше, и **ровно одно** прямое чтение `ldfld mIndoor`, которое выполняется getter:

```text
IL_0000 ldarg.0
IL_0001 ldfld System.Boolean Magicka.Levels.GameScene::mIndoor
IL_0006 ret
```

Если в XML отсутствует распознаваемый дочерний узел `Indoor`, ни один путь native XML-парсинга не записывает значение в `mIndoor`; поэтому стандартная CLR/CLI нулевая инициализация объекта гарантирует **`false`**. Здесь доказано именно **effective native bool в исходном конструкторе**, а не тождество XML-документов: исходное **отсутствие** тега остаётся отдельным фактом `ABSENT_DIRECT_CHILD`, тогда как явно записанное `<Indoor>false</Indoor>` — иное авторское состояние `EXPLICIT_FALSE`. Приводить эти два исходных состояния к одной колонке XML запрещено.

`NativeIndoorIL.cs` через Cecil просмотрел **16 596 методов** с IL в двух оригинальных managed assemblies, установил все записи, чтения и 16 прямых call sites `GameScene.get_Indoors`. Вся проверенная цепочка иллюстрирована в `native_indoor_il.json` с точными `method_token`, `il_offset`, IL context и SHA оригиналов; `Run-NativeIndoorIL.ps1` повторяет проверку, не загружая Magicka как исполняемую игру.

## Использование `GameScene.Indoors`: магия, renderer и camera

**В оригинальных `Magicka.exe` + `PolygonHead.dll` найдено 16 прямых вызовов getter и **ни одного прямого вызова из оригинальных методов камеры либо рендерера**.** Обнаруженные места использования находятся в:

- погодных и специальных способностях: `Rain`, `Blizzard`, `HealingRain`, `SummonPhoenix`, `Napalm`, `MeteorShower`, `Thunderbolt`, `Thunderstorm`;
- исходном предмете `Item.MjolnirStrike`;
- `SurvivalRuleset.Initialize` и `VersusRuleset.Initialize`.

Например, исходный `Rain.Execute` читает `Level.CurrentScene.Indoors`, после чего ветка `brfalse` позволяет продолжать наружный эффект при `false`, а при `true` метод сразу возвращает `false`. `Blizzard` имеет аналогичную раннюю проверку; другие сценарии имеют собственную ветвящуюся логику, которую нельзя сводить к единому универсальному правилу для всех заклинаний. Отсутствие `Indoor` тем самым может непосредственно влиять на доступность части погодно-пространственных эффектов и Survival/Versus-правила **через доказанный effective bool=false**.

Сам оригинальный разбор XML отдельно читает `SkyMap`, `Fog`, `Clouds`, `Filter`, `Bloom`, `RimLight`, `reverb`, `Magnify`, `KillPlanePosition`, `Ruleset`, а также атрибуты `<Scene forcecamera="..." forcenavmesh="...">`. Эти параметры обрабатываются собственными ветками в конструкторе, **не записывают `mIndoor`** и могут независимо влиять на освещение, туман, фон, параметры камеры или навигацию. Отсутствие прямого вызова `Indoors` в native rendering/camera IL не доказывает полную идентичность итогового изображения: `SkyMap`, облака, fog, native material, XNB-geometric envelope и триггеры могут иметь самостоятельные эффекты. Косвенные reflection calls, сторонние модификации, unmanaged hooks и реальное поведение GPU в этом исследовании не моделировались.

Дополнительно, **в существующих исходниках FPS-мода** `src/SkyBackground.cs` `ShouldDraw` проверяет `fps && !indoors && !authoredSky`, а `src/RuntimeHooks.cs` `ClampToNavMesh` пропускает штатное ограничение движения для `scene.Indoors=false`. Это уже логика **расширения FPS**, отличная от оригинального native renderer/camera. Для прежних 39 XML без тега её ветвление следует из доказанного native getter=false, а для `Ruins/ru_s6BF` getter=true; фактический экран или физическое движение этим офлайн-этапом не проверялись. Мод не изменялся.

## Индивидуальные XML-флаги в 40-строчной матрице

`indoor_semantics_40.csv` и `.json` содержат **ровно 40 исторически неклассифицированных R7-сцен**, включая одну исправленную. Каждая строка содержит source XML SHA-256, нативное значение `<model>` и **реальный** путь к исходному XNB (неизменённый SHA-256), оригинальный регистр/текст `Indoor`, две независимые колонки `xml_indoor_flag_state` и `effective_original_GameScene_Indoors`, статус IL-доказательства, `forcecamera`, `forcenavmesh`, `Magnify`, `SkyMap`, `Fog`, `Clouds`, `Filter`, `Bloom`, `RimLight`, `Ruleset`, `reverb`, kill-plane, XML trigger counts и явный статус запрета геометрической авто-реконструкции. В этих 40 XML используется **36 уникальных original XNB**; переиспользование моделей между XML, включая `../` cross-directory, сохранено.

Фактически присутствующие независимые признаки в прежних 40:

| XML-признак | Сцен | Точное ограничение |
| --- | ---: | --- |
| `SkyMap` | 7 | Все семь — `EndofWorld`; заданный фон не определяет `Indoors` |
| `Clouds` | 7 | Highlands и Versus; native sky/cloud configuration отдельно от `Indoor` |
| `Fog` | 6 | Самостоятельный fog, в том числе challenge/Highlands/Ruins/Versus |
| `Ruleset` | 25 | Survival/Versus/TimedObjective; отдельная gameplay-логика |
| `<Scene forcenavmesh="...">` | 4 | `chs_fields`, `chs_outsmouth`, `chs_shrine`, `chs_vietnam_s3` |
| `<Scene forcecamera="...">` | 1 | `Challenges/chs_shrine.xml` |
| `Magnify` | 0 | Нет локальных прямых camera magnification override через этот XML-тег |

Все `Fog`/`SkyMap`/`Clouds`/`Ruleset` значения и атрибуты записаны в JSON в оригинальном регистре. Элементы внутри XML-комментариев не считаются активными: используется DOM и точный обход прямых дочерних XML-элементов `Scene`, как в native конструкторе.

## Верификация и режим fail-closed

Файлы созданы **только** в `FirstPersonMod/research/r8_indoor_semantics/`:

| Файл | Назначение |
| --- | --- |
| `README_RU.md` | Этот доказательный отчёт |
| `native_indoor_il.json` | Оригинальные IL field accesses, `Level.ReadScenes→GameScene`, 16 getter call sites, original SHA |
| `indoor_semantics_40.csv` / `.json` | 40-строчная матрица XML-авторства и доказанного effective native bool |
| `validation_report.json` | Проверенный общий результат 142 XML и 40 исторически неклассифицированных сцен |
| `Validate-IndoorSemantics.ps1` | Независимая повторная проверка всех 142 XML (строго case-insensitive) и SHA 40 original XNB; сравнение с source IL и matrix |
| `Test-Negative.ps1` | Отрицательные тесты на подмену original XNB SHA и ложное понижение `ru_s6BF` до `false` |
| `NativeIndoorIL.cs`, `Run-NativeIndoorIL.ps1`, `Mono.Cecil.dll`, `NativeIndoorIL.exe` | Изолированная original managed IL audit утилита; локальная копия Cecil взята из существующего read-only source, не затрагивает игру |
| `Build-Matrix40.ps1` | Пересборка 40-строчной source/XNB-pinned matrix из исходных XML |
| `48th_room_review/ReviewNativeSourceRim.py` и `ru_s6BF_source_rim.json` | Дополнительный 48-й indoor: source XNB/OBJ/Blender SHA, 19 mesh, 15 611 faces, open-edge/rim inventory, оригинальные move/checkpoint markers, **0 approved roof/portal** |

Команды из каталога `FirstPersonMod`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_indoor_semantics\Run-NativeIndoorIL.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_indoor_semantics\Build-Matrix40.ps1
# Отдельно, только по 48-й Ruins-сцене, при наличии Blender 4.5:
# blender.exe --background --factory-startup --threads 2 --python-exit-code 1 --python .\research\r8_indoor_semantics\48th_room_review\ReviewNativeSourceRim.py
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_indoor_semantics\Validate-IndoorSemantics.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\research\r8_indoor_semantics\Test-Negative.ps1
```

Подтверждённые статусы:

```text
NATIVE_INDOOR_IL_PASS methods=16596 writes=1 reads=1 original_getter_sites=16 default=false
INDOOR_XML_SEMANTICS_PASS rows=40 XML_absent=39 explicit_true=1 effective_false=39 effective_true=1 unique_XNB=36
PASS_R8_INDOOR_SEMANTICS 142 original XML, old-40 rows=40, XML_absent=39, explicit_true=1, native_false=39, native_true=1
PASS_R8_FAIL_CLOSED_WRONG_SOURCE_SHA_REJECTED
PASS_R8_FAIL_CLOSED_LOST_LOWERCASE_TRUE_REJECTED
```

Валидатор повторно проверяет точные SHA оригинальных `Magicka.exe`, `PolygonHead.dll`, всех 142 XML, 40 XNB из старой неопределённой категории и входного R7 manifest, перечитывает `<Indoor>` **без учёта регистра** во **всех 142 XML**, сличает каждый per-scene secondary flag и сохраняет строгое различение между авторским XML и исходным native CLR default. На подменённом XNB SHA или попытке превратить `<indoor>true</indoor>` в `false` проверка завершается `FAIL_CLOSED`; временные негативные файлы удаляются в собственной директории. Положительный отчёт `validation_report.json` не перезаписывается при неудачной проверке.

## Границы доказательства

Проверена **семантика `GameScene.Indoors` для исходного неизменённого `Magicka.exe`**. Никакого автоматического вывода «на улице», «полностью внутри помещения», «нуждается в потолке» либо «можно ставить MENC» из булева значения не делается. В R7/R8 Blender можно отдельно просматривать модели, материалы, source edge/rim и сечения, но для реального изменения комнаты требуются оригинальные collision skins, независимая проверка проёмов и маршрутов, source-bounded геометрия, native shader/depth/alpha и полноценный gameplay QA. Эти условия **не выполнены** в данном read-only этапе.

При запуске игры пользователем или стороннем модифицировании поля через reflection фактическое состояние может отличаться от доказанного исходного конструктора; это не проверялось. Наличие `true` в одном оригинальном lowercase XML **не означает**, что прежняя группа 47 indoor прошла ретроспективно тот же геометрический аудит уже для 48 сцен. Старые матрицы R7 и галерея R8 оставлены полностью неизменёнными.
