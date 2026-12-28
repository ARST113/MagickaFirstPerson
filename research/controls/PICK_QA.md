# Independent strict QA: FPS GetMousePick interception (Mono.Cecil)

**Дата проверки:** 2026-11-08. **Статус:** *PASS по структурной корректности IL / CFG / operand stack, с обязательной проверкой совместимости EXE–DLL перед установкой*. Источники: оригинальный backup `Magicka.exe.before_firstperson_v11042` SHA-256 `D745D9E7A0F6E316F76EF64D611DC323CC189A64B8C07E2CAEB7BDB42B7373B3`, исполняемые модули `FirstPersonMod/dist`, `tools/PatchMagicka.cs`, `src/RuntimeHooks.cs`, оригинальный декомпилированный `research/KeyboardMouseController.decompiled.cs`. Всё читалось через Mono.Cecil и PowerShell без запуска игры и без записи в production.

## Важное разделение двух последовательных сборок

Во время проверки основной агент обновил сборку; необходимо **не смешивать** результаты и артефакты разных версий.

| Параметр | Запрошенный staged (начало проверки) | Новый staged (конец проверки) |
|---|---|---|
| SHA-256 staged EXE | `4BFA0FB3898B3DC913E8B6493AD36A929B5A2E016EE39090A8B67D92ACA5970A` | `081765F116290D7DF9DF4593449854F184E6698533F7E86072E9E3089ED77AF6` |
| SHA-256 DLL | `58D1E60253797A4B6D02D6C8D118C2704E50E417C2F40E72C4ADE22582DC81D4` | `88B98FDF5FB0A86333704AB4DDC08C7321DE35CB0FEA776A710CC2CCF0143A6C` |
| Сигнатура хука | `bool TryFirstPersonPick(out Vector3, out Segment)` | `bool TryFirstPersonPick(object controller, out Vector3, out Segment)` |
| Инструкция вызова | `IL_0004` | `IL_0005` |
| Новый IL-префикс | 6 инструкций | 7 инструкций |
| Логика определения плоскостной позиции при горизонтальном взгляде | отступ 25 единиц | отступ 3,5 единицы |
| Проверка принадлежности контроллера | отсутствовала | `ReferenceEquals(controller,sController)` |

На момент первичной проверки установленный `Magicka.exe` имел **прежний** SHA-256 `391CE95269B02E3D8CB296F7E204F48A8F6620EB62E0F05713E774FF94048DD1` и не совпадал ни с одним из двух новых staged. Ничего не устанавливалось этим агентом.

**P0 — необходима атомарная поставка версии EXE/DLL.** Старый `4BFA...` EXE вызывает метод с **двумя** `out`-аргументами, которого нет в новой `88B9...` DLL: там экспортирована трёхаргументная сигнатура. Смешанная установка даст ошибку разрешения метода (`MissingMethodException` на пути выполнения `GetMousePick`) и может прервать игровой кадр. Для новой сборки допустима только проверенная пара `081765F1...exe` и `88B98F...dll`, либо сохранённая старая пара `4BFA...exe` и `58D1...dll`. Требуется записать обе контрольные суммы в manifest установки и отказаться от смешанной пары до запуска игры. Доказательство: фактический `MethodReference` в staged и `MethodDefinition` в DLL были извлечены через Cecil.

## 1. Cecil CFG и полная стековая проверка запрошенного EXE 4BFA0F

`KeyboardMouseController.GetMousePick(Matrix&,Point&,MouseState&,Vector3&)` возвращает `JigLibX.Geometry.Segment` (значимый тип, struct), `HasThis=true`. Оригинальный метод имеет 118 IL-инструкций, 13 locals (`V_0...V_12`), `InitLocals=true`, `MaxStack=5`, 0 exception handlers. Новый мод добавляет локальную переменную `V_13: Segment`; `InitLocals=true` сохранён.

```il
IL_0000 ldarg.s      oPlanePosition  // Vector3&
IL_0002 ldloca.s     V_13            // Segment&
IL_0004 call         bool RuntimeHooks.TryFirstPersonPick(Vector3&, Segment&)
IL_0009 brfalse.s    IL_000E         // исходный первый вызов GameStateManager.Instance
IL_000B ldloc.s      V_13
IL_000D ret
IL_000E call         GameStateManager.get_Instance() // исходная первая инструкция
```

**Проверка глубины (формальный CFG-worklist):**

- На входе `IL_0000`: **0**.
- После двух `ldarg/ldloca`: **2**.
- `call bool(...&, ...&)`: потребляет два managed byref и возвращает bool: **2→1**.
- `brfalse.s`: **1→0**. Если false, оригинальный блок `IL_000E` выполняется с пустым стеком, как в оригинальном методе.
- Если true, `ldloc.s V_13`: **0→1**, `ret Segment`: **1→0**. Здесь возвращается корректно инициализированная локальная переменная типа Segment.

Итог независимого поточного анализа всех дуг (без assumptions только по линейной последовательности): **124/124 инструкции достижимы, ни одного stack underflow, конфликта высоты на merge или ненулевого стека при ret; максимум 5 = declared MaxStack 5; 0 EH; две явные branch targets находятся в теле метода.**

Оригинальный `GetMousePick`: **118/118 достижимы, ошибки=0, максимум 5 = declared 5**. Все 118 оригинальных инструкций расположены подряд после нового 6-инструкционного префикса. Строгий ordinal comparison original vs staged[index+6]: **0 opcode, operand, локальных ссылок, целевых индексов ветвлений отличий**. Оригинальный `brfalse.s IL_0144` при `IL_011E` восстановлен в staged как `brfalse.s IL_0152` при `IL_012C`; адреса сдвинуты, **целевой ordinal остался тем же**. Оригинальный `ret` сдвинут с `IL_0169` на `IL_0177`.

## 2. QA актуального обновления 081765F1

После первой проверки production обновился. Нынешний (при повторном чтении) `PatchMagicka.cs:89–114` добавляет к предыдущему префиксу `ldarg.0` и вызывает `TryFirstPersonPick(object,Vector3&,Segment&)` с `this` контроллера.

```il
IL_0000 ldarg.0                  // KeyboardMouseController.this
IL_0001 ldarg.s oPlanePosition   // Vector3&
IL_0003 ldloca.s V_13           // Segment&
IL_0005 call bool RuntimeHooks.TryFirstPersonPick(object,Vector3&,Segment&)
IL_000A brfalse.s IL_000F       // fallback to original first instruction
IL_000C ldloc.s V_13
IL_000E ret
IL_000F call GameStateManager.get_Instance()
```

**Результат staged 0817...:** 125/125 IL-инструкций достижимы; MaxStack вычисленный **5**, объявленный **5**; underflow=0, conflict merge=0, ret with residual stack=0, bad branch targets=0, EH=0. Точные высоты стека: `IL_0000`=0, `IL_0001`=1, `IL_0003`=2, `IL_0005`=3, `IL_000A`=1, `IL_000C`=0, `IL_000E`=1, оригинальный `IL_000F`=0, оригинальный финальный `IL_0178 ret`=1. Таким образом три аргумента снимаются статическим вызовом, а bool снимается branch; fallback продолжает исходный метод с пустым стеком. Вызов удовлетворяет фактической сигнатуре компилированной DLL: `public static bool(object, Vector3& [out], Segment& [out])`.

Удаление 7 вставленных инструкций из staged in-memory оставляет **118 исходных инструкций без единого семантического отличия**: opcode, operand и ordinal branch-target comparison совпадают. Оригинальный `brfalse.s` переехал с `IL_011E` на `IL_012D`, адрес оригинального target с `IL_0144` на `IL_0153`; оба входят в существующий метод. Исходные четыре byref-параметра и стековая семантика оригинального `GetMousePick` не меняются, добавлена лишь локальная `Segment V_13`.

**Runtime-проверка:** в компилированной DLL `RuntimeHooks.TryFirstPersonPick` имеет настоящий return `System.Boolean`, `static=true`, три аргумента с правильными byref-типами. В коде метод инициализирует оба `out` до проверок, завернут в `try/catch(Exception)`: при штатном отказе или обработанном исключении возвращает false и оригинальный метод перезаписывает `oPlanePosition` и вычисляет исходный `Segment`. Отдельный CFG-worklist для новой реализации с явным seed на `catch System.Exception` (стек=1), сбросом стека при `leave`: **202/202 IL-инструкции достижимы, ошибок слияния/underflow/ret=0, MaxObserved=5=DeclaredMaxStack5, один корректный catch EH**. Это подтверждает корректность IL-структуры fallback и обработчика исключений; реальная игра не тестировалась.

## 3. Runtime behavior и риски, не относящиеся к CFG

**Положительные меры защиты:** `src/RuntimeHooks.cs:87–135` проверяет `sEnabled`, `sRemapped`, `sAvatar!=null`, `Game.Instance.Focused`, `IsGameplayInputBlocked`, `PlayState`, паузу, cutscene, наличие камеры, `sAvatar.Dead`; новая версия **дополнительно проверяет `ReferenceEquals(controller,sController)`**, чтобы не подменять луч другого локального игрока. Из стека вызывающего метода используется собственный `this`, поэтому типово корректен. Методы `GameStateManager` или `FindCharacter/FindPickUp/FindInteractable` на стороне оригинальной игры продолжают исполняться; хук только возвращает подготовленные `oPlanePosition` и `Segment`.

**Семантика луча:** `segment = new Segment(origin, direction*100f)`, где origin вычисляется из капсулы avatar, direction из FPS yaw/pitch. `Segment` в оригинальном `FindInteractable` применяется для `Distance.PointSegmentDistanceSq`, а в `FindCharacter`/`FindPickUp` — для `CollisionSkin.SegmentIntersect`. Эти исходные пути остаются активными: `research/KeyboardMouseController.decompiled.cs:475–501,965–980,1003–1025,1059–1081`.

**Важное ограничение planePosition:** оригинальные `FindCharacter` и `FindPickUp` сначала делают `EntityManager.GetEntities(iPlanePosition, 6f)` (`KeyboardMouseController.decompiled.cs:968,1006`) и лишь затем проверяют пересечение сегмента. При горизонтальном направлении в ранней 4BFA-версии `t=25` сдвигал сферу поиска на 25 единиц и **пропускал близкие предметы/NPC**, даже при правильном луче. Нынешняя версия 0817 устанавливает `t=3.5` и проецирует `planePosition.Y = avatar.Position.Y`, возвращая кандидатов ближней дистанции. Это разумная локальная коррекция и не создаёт ошибок IL. При очень дальнем или резко наклонённом луче сфера радиусом 6 по одной точке всё ещё может не покрывать все цели вдоль 100-единичного сегмента: для полноценного FPS-пикинга понадобятся сбор кандидатов по сегменту/капсуле либо явное ограничение дальности взаимодействия. Не обходить саму проверку collision.

**Безопасность отказа:** если игровой UI активен, fps выключен, avatar/scene не подходят либо `TryFirstPersonPick` перехватил исключение, return false передаёт управление нативному `GetMousePick`. Никакие нативные проверки взаимодействий, обучения, очереди заклинаний или кулдаунов не удаляются. Исключения, возникшие вне try/catch или при разрешении несовместимой внешней сигнатуры, данной стратегией не ловятся: поэтому paired EXE/DLL — строгий deployment blocker.

**Оставшийся жизненный цикл:** `sRemapped` сам по себе ещё не доказывает, что камера FPS уже применена в текущем render update; на переходах menu/cutscene/focus стоит проверить однокадровое смещение луча. Взаимодействия всё ещё имеют поведение vanilla: удержание LMB может двигать персонажа к выделенному объекту, хотя WASD используется FPS; `AfterInput` перезаписывает Movement позднее. Вертикальный угол луча может отличаться от конкретных правил наведения spell effects, поскольку они используют отдельные данные о направлении `Avatar`.

## 4. Жёсткие критерии принятия и будущая игровая QA

1. **Не устанавливать и не запускать перепутанную пару** `4BFA EXE + 88B9 DLL`. Перед установкой проверять контрольные суммы обоих файлов и параметрическую сигнатуру хука, сохранять backup. Для двух последних проверенных версий IL статус PASS, но только при совпадающих DLL.
2. После корректной атомарной установки подтвердить: F8 OFF идёт через native `GetMousePick`, меню и обучающие сообщения работают, F8 ON при горизонтальном взгляде выделяет близкий объект, предмет подбирается ЛКМ, NPC в пределах игры доступен для диалога, взаимодействия с триггером `Изучить` продвигают урок.
3. Отдельно сравнить F8 ON при взгляде резко вверх и вниз, у стен и пустот, у близких и дальних целей, а также при alt-tab/вызове UI, при многопользовательской/нескольких контроллерах. В логе исключений не должно появиться `MissingMethodException`, `InvalidProgramException` или циклических `NullReferenceException`.
4. Учитывать, что **Cecil CFG/stack PASS не является гарантией CLR JIT, XNA scene rendering, игровых trigger guards и фактической точности прицеливания**. Рантайм-тест не выполнялся в рамках независимой read-only экспертизы.

**Изменён только этот файл `research/controls/PICK_QA.md`.** Производственные файлы, staged DLL/EXE и установленная игра оставлены без изменений этим работником.
