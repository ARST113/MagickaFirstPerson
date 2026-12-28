# FPS-5Button: реализация и офлайн-проверка

Дата: 24.11.2026. Статус: код реализован, офлайн-тесты прошли. Игра не запускалась, `build.ps1` не запускался, встроенный профиль не проверялся на реальной мыши.

## Конфигурация

В `MagickaFirstPerson.ini` поддерживается параметр:

```ini
spell_profile=default
```

или:

```ini
spell_profile=fps_5button
```

Значение нечувствительно к регистру. Отсутствие параметра оставляет `default`. Пустое или неизвестное значение диагностируется в `MagickaFirstPerson.log` и безопасно переводит профиль в `default`.

| Элемент | `default` | `fps_5button` |
| --- | --- | --- |
| Water | Q | Q |
| Life | Z | MouseButton.X1 |
| Shield | E | E |
| Cold | R | R |
| Lightning | X | MouseButton.X2 |
| Arcane | C | C |
| Earth | V | V |
| Fire | F | F |

Boost остаётся на `G`. Параметр `swap_cast_move_buttons` работает в обоих профилях и по-прежнему меняет местами только native Cast/Move.

## Реализация

- `src/RuntimeHooks.cs` содержит транзакционный helper `SpellProfileBindings` и новый lifecycle-код профиля.
- До первого `SetKey` копируются все **17** native `Binding`. Любая ошибка применения возвращает этот снимок целиком.
- Клавиши назначаются штатным `KeyboardMouseController.SetKey(KeyboardBindings, Keys)`.
- X1/X2 назначаются только штатным публичным статическим `KeyboardMouseController.IsValidKey(MouseButton, KeyboardBindings)`, найденным reflection-вызовом с точными типами параметров. `IsPressed` не подменяется, собственный `SpellManager` не создаётся.
- Перед применением `fps_5button` проверяются все 17 исходных назначений. X1/X2, занятые любым действием кроме соответствующего Life/Lightning, вызывают fail-closed: профиль не применяется, все 17 значений возвращаются, в журнал пишется конфликт с именем действия.
- Снимок восстанавливается при F8 OFF, смене владельца, смерти/потере игрока, выходе из PlayState и ошибках input/remap. При неудачном восстановлении снимок сохраняется для повторной попытки.
- FPS не записывает биндинги в `SaveManager`. Во время native `mCatchKeyActive` профиль приостанавливается до закрытия экрана переназначения. После native `Invert` профиль повторно применяется от исходного снимка.
- Native `CanCast`/`Conjure*`/`Cooldown`, очереди элементов и остальные действия игры не изменяются.

## Офлайн-тесты

Каталог: `research/input_fix/qa_fps5button_20261124_001443/`.

Тесты скомпилированы напрямую `csc.exe` .NET Framework 2.0 с `/platform:x86` вместе с актуальным `RuntimeHooks.cs` и необходимыми зависимостями. `TMP`, `TEMP` и вывод находились только на `D:`. Общий `build.ps1` не использовался.

Запуск:

```text
Fps5Button.OfflineTests.exe
PASS FPS-5Button offline QA: 144 checks
```

Покрыто:

- `default`, `fps_5button` и `swap_cast_move_buttons`;
- точная сигнатура native `IsValidKey(MouseButton, KeyboardBindings)` по метаданным оригинала;
- snapshot/restore всех 17 значений;
- конфликты X1 и X2, включая дубликаты;
- отсутствующий, корректный и неверный `spell_profile`;
- откат при ошибке `SetKey` и ошибке мышиного `IsValidKey`;
- повторный вход после OFF, смена владельца, key-capture и native Invert;
- fail-closed при внешнем изменении `Binding[]`;
- наличие restore-вызовов в скомпилированных `BeforeInput`/`AfterInput`;
- отсутствие записи в `SaveManager`, подмены `IsPressed` и собственного `SpellManager`.

Компиляция завершилась успешно; есть одно существующее предупреждение CS0414 о поле `sMouseCentered`, не связанное с профилем.

## Артефакты

- `research/input_fix/qa_fps5button_20261124_001443/Fps5Button.OfflineTests.cs`
- `research/input_fix/qa_fps5button_20261124_001443/Fps5Button.OfflineTests.exe`
- `research/input_fix/qa_fps5button_20261124_001443/MagickaFirstPerson.log` — диагностические строки конфликта/rollback
- `research/input_fix/FPS5BUTTON_IMPLEMENTATION_RU.md`

## Оставшаяся проверка в игре

После разрешения ведущего агента: при зажатых WASD проверить одиночные нажатия X1/X2, release между повторами, six keyboard elements, cast/area/attack/interact, затем F8 OFF и побайтовое сравнение всех 17 native `Binding` с исходным снимком. Также проверить экран переназначения клавиш и инверсию.
