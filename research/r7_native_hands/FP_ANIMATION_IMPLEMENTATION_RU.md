# P4: независимый first-person animation layer

## Результат

Добавлен отдельный CPU-only state machine для camera-space viewmodel. Он не читает и не изменяет `Avatar`, `Item`, `AnimationController`, клипы, кости или оригинальные анимации. Интеграция затрагивает только копии render matrices и mod-only эффекты.

Полная offline-компиляция mod sources прошла. Детерминированные тесты прошли:

```text
PASS NativeFirstPersonAnimation deterministic scenarios=4266
```

Игра не запускалась. Общий `build.ps1` не запускался, `dist` не изменялся.

## Изменённые и созданные файлы

- `src/NativeFirstPersonAnimation.cs` — создан: входные структуры, позы, состояния, детерминированное обновление и camera-space matrix helpers.
- `src/NativeHandsCandidate.cs` — интегрированы animation input/pose, jump/land detection, death fade, диагностические состояние/visibility; сохранены F9/ProbeOnly/early-dispose правила.
- `src/NativeArmSubsetTrial.cs` — добавлен visibility overload; `Matrix[]` bone transforms теперь переиспользуется вместо выделения на каждом `Draw`.
- `src/NativeStaffTrial.cs` — добавлен visibility overload через mod-only `BasicEffect.Alpha`; оригинальный `Item.Transform` и материал не меняются.
- `build.ps1` — единственная правка: добавлен `src\NativeFirstPersonAnimation.cs` в явный список исходников.
- `research/r7_native_hands/NativeFirstPersonAnimation.Tests.cs` — создан: offline-тесты математики, переходов, матриц и steady-state GC.
- `research/r7_native_hands/FP_ANIMATION_IMPLEMENTATION_RU.md` — этот отчёт.

`RuntimeHooks.cs`, `tools/PatchMagicka.cs`, оригинальные ресурсы и `SaveData` в рамках P4 не редактировались.

## State machine

Состояния:

```text
Idle, Moving, Casting, Attacking, Airborne, Landing, Dying, Reviving, Hidden
```

Приоритет:

```text
Dying/Hidden > Reviving > Attacking > Casting > Landing > Airborne > Moving > Idle
```

Одновременные cast/attack envelopes композируются независимо, даже если диагностическое состояние имеет приоритет `Attacking`.

### Вход и валидация

`NativeFirstPersonAnimationInput` содержит `dt`, horizontal speed, vertical velocity, strafe, yaw/pitch, grounded/jumping, casting/attacking и dead. `Update` отклоняет NaN/Infinity, отрицательный `dt` и `dt > 0.25s`, сохраняя последнюю корректную позу. При `dt == 0` поза не меняется.

`NativeHandsCandidate` получает скорость по разности публичной `Character.Position`, без per-frame reflection/boxing внутреннего `CharacterBody.Velocity`. Первый sample использует `1/60s`; дальнейший `dt` ограничивается `0.001..0.1s`. Strafe вычисляется проекцией горизонтального delta на camera right.

Native `JumpState`/`LandState` internal. Их `Type` разрешается один раз при `Prepare` через assembly `Character`; hot path только сравнивает закэшированные ссылки. Дополнительно используются публичные `FirstPersonJumpState`/`DropState`, подтверждение ground contact `0.08s` и уход с ledge при вертикальной скорости ниже `-1.25m/s`.

### Формулы

Exponential damping:

```text
current += (target - current) * (1 - exp(-response * dt))
```

Движение:

```text
movementTarget = clamp(horizontalSpeed / 4.5, 0, 1)
stridePhase += 2*pi * (0.72 + 0.58 * movementAmount) * dt
bob = (1 - cos(2 * stridePhase)) / 2
sway = sin(stridePhase)
verticalAmount = clamp(verticalVelocity / 6.25, -1.5, 1.5)
```

Idle breathing использует период `4.4s`; правая рука имеет небольшой фазовый сдвиг. Bob/sway/strafe/yaw-lag/pitch-lag масштабируются скоростью и сглаживаются отдельно для левой и правой руки.

Cast и attack запускаются только по rising edge `HandsCasting`/`HandsAttacking`. Быстрый повторный press во время текущего pulse ставит один follow-up pulse в очередь. Длительности:

```text
cast    = 0.42s
attack  = 0.34s
landing = 0.38s
```

Envelope строится через smoothstep `t*t*(3-2*t)` на атаке и спаде. Landing strength: `clamp(fallSpeed / 7.5, 0.28, 1)`.

Death visibility: `1 - smoothstep(deathAge / 0.28)`. После `0.28s` состояние становится `Hidden`, viewmodel освобождается. Revival — отдельный fade-in `0.22s`, без snap из невидимого состояния.

## Camera-space композиция

Используется row-vector соглашение XNA. Для руки:

```text
worldToCamera
* Translation(-socket)
* RotationY * RotationX * RotationZ
* Translation(socket + baseOffset + poseTranslation)
```

`socket` — проекция настоящей native hand attach point через `worldToCamera`. Neutral pose алгебраически эквивалентна прежнему `worldToCamera * Translation(baseOffset)`; rotation происходит вокруг native socket.

Для staff/weapon:

```text
Scale(visualScale)
* itemWorld
* handCamera
* Translation(-grip)
* RotationY * RotationX * RotationZ
* Translation(grip + itemTranslation)
```

`grip` — оригинальный item pivot после `itemWorld * handCamera`. Item transform — дополнительный grip-relative delta после руки, поэтому движение руки не применяется дважды. Left/right hand, staff и weapon имеют независимые translation/rotation channels.

`NativeArmSubsetTrial` и `NativeStaffTrial` получают общий visibility. Fade задаётся только в копиях `SkinnedModelBasicEffect.Alpha`/`BasicEffect.Alpha`; `Character.Color`, оригинальные эффекты и `Item.Transform` не изменяются.

## F9 / ProbeOnly / early dispose

- F8 (`RenderActive == false`) и F9 off по-прежнему немедленно освобождают подготовленные viewmodel ресурсы.
- Уже подготовленный matching viewmodel может завершить короткий death fade, только если render active и F9 включён.
- F9 для этого исключительного перехода читается через закэшированный `FieldInfo`; обычные animation frames не используют reflection.
- Мёртвый avatar никогда не подготавливает viewmodel с нуля.
- `Hidden` приводит к `Reset()` и early dispose, поэтому first-person копия не остаётся призраком.
- Существующий `ProbeOnly` gating и render-state save/restore сохранены.

## Offline QA

Каталог:

```text
D:\SteamLibrary\steamapps\common\Magicka\FirstPersonMod\research\r7_native_hands\qa_animations_20261124_002408
```

Артефакты:

- `NativeFirstPersonAnimation.Tests.exe`
- `MagickaFirstPerson.CompileCheck.dll`
- `tmp\` для `TEMP`/`TMP`

Компиляция выполнялась `C:\Windows\Microsoft.NET\Framework\v2.0.50727\csc.exe` с `-platform:x86`, XNA 3.1, XNAnimation и эталонным `Magicka.exe.before_firstperson_v11042`. Полная compile-only сборка использовала тот же явный список исходников и `-define:R7_NATIVE_RENDER_PROBE`, что и `build.ps1`, но записывала результат только в QA-каталог.

Тесты покрывают:

- reset, nonfinite/implausible input и zero-dt;
- периодическое idle breathing;
- speed-dependent bob/sway/strafe и остановку;
- cast rising edge, удержание и queued repeat;
- attack recoil и повторный edge;
- jump/airborne/landing;
- death fade, `Hidden` и revival;
- приоритет состояний;
- согласованность 120Hz/30Hz traces;
- neutral compatibility, native socket/item grip pivots и singular/nonfinite rejection;
- 20 000 steady-state updates и 40 000 matrix helper calls без Gen0 collections.

Полная компиляция завершилась успешно. Единственное предупреждение — существующий `RuntimeHooks.sMouseCentered` (`CS0414`); `RuntimeHooks.cs` в рамках P4 не менялся.

## Ограничения

- Нет live/in-game визуальной проверки, screenshot или проверки реального shader alpha поведения; compile success не означает подтверждённую игровую картинку.
- Кандидат остаётся isolated research layer. Без `R7_NATIVE_RENDER_PROBE` сохраняется `ProbeOnly = true`.
- Существующее ограничение camera-space рендера — выключенный depth test для калибровки; корректное взаимное перекрытие рук и предметов требует отдельного live QA.
- Все временные compiler outputs находятся на `D:`. Игра и общий build/dist pipeline не запускались.
