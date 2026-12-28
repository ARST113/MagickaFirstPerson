# Magicka 1.10.4.2. Атлас установленных уровней

В 48 файлах уровней указаны **141 сценарий и 132 разные модели**. Для каждого сценария найдены XML и соответствующий XNB. В основной кампании 12 глав, 63 сценария и 59 моделей. Доступность дополнений в аккаунте и прохождение здесь не проверялись.

Реестр JSON (`atlas.json`) содержит переходы, условия, строки исходников, имена моделей и источники локализации. [Таблица CSV](scenes.csv) содержит одну строку на каждый сценарий, указанный в файлах уровней.

## Объём по режимам

| Раздел | Файлы .lvl | Сценарии | Модели | Есть путь по XML | Indoor=true |
| --- | --- | --- | --- | --- | --- |
| Основная кампания | 12 | 63 | 59 | 62 | 23 |
| The Stars Are Left | 3 | 18 | 18 | 17 | 3 |
| Dungeons | 2 | 18 | 18 | 18 | 17 |
| The Other Side of the Coin | 1 | 10 | 5 | 9 | 0 |
| Vietnam Rescue Mission | 1 | 3 | 3 | 3 | 0 |
| Испытания на выживание | 17 | 17 | 17 | 17 | 4 |
| Карты Versus | 12 | 12 | 12 | 12 | 1 |
| **Всего** | 48 | 141 | 132 | 138 | 48 |

В колонке «Есть путь по XML» учтены стартовые сцены и все узлы, до которых ведут переходы из них. Условия срабатывания требуют отдельной проверки в игре. Из 141 сценария у 48 указан Indoor=true, у 55 указан false, у 38 тег отсутствует.

## Основная кампания

Названия ведут к файлам уровней. Порядок в строке соответствует списку Scenes в файле .lvl. При переходах герой может возвращаться в уже посещённую сцену.

| Глава | Название | Сценариев | Идентификаторы |
| --- | --- | --- | --- |
| 1 | Призрачная угроза (`../../../Content/Levels/Wizard_Castle.lvl`) | 5 | `wc_s1`, `wc_s2`, `wc_s3`, `wc_s4`, `wc_s5` |
| 2 | Атака гоблинов (`../../../Content/Levels/Mountaindale.lvl`) | 8 | `md_s1`, `md_s2`, `md_s3`, `md_s3S`, `md_s4`, `md_s5`, `md_s5S`, `md_s6BF` |
| 3 | Месть волшебников (`../../../Content/Levels/Highlands.lvl`) | 5 | `hl_s1`, `hl_s2`, `hl_s3`, `hl_s4`, `hl_s5BF` |
| 4 | Новая надежда (`../../../Content/Levels/Havindr.lvl`) | 7 | `havindr_s1`, `havindr_s2`, `havindr_s3`, `havindr_s4`, `havindr_s5`, `havindr_s6`, `havindr_s7BF` |
| 5 | Хавиндр наносит ответный удар (`../../../Content/Levels/Battlefield.lvl`) | 4 | `bf_s1`, `bf_s2`, `bf_s3`, `bf_s4BF` |
| 6 | Возвращение волшебника (`../../../Content/Levels/EndofWorld.lvl`) | 5 | `ew_s1`, `ew_s2`, `ew_s3`, `ew_s4`, `ew_s5` |
| 7 | Возвращение в замок Альдхейм (`../../../Content/Levels/Wizard_Castle2.lvl`) | 2 | `wc2_s1`, `wc2_s2` |
| 8 | Саперы (`../../../Content/Levels/Mines.lvl`) | 6 | `mi_s1`, `mi_s2`, `mi_s3`, `mi_s4`, `mi_s4H`, `mi_s5BF` |
| 9 | Симфония сумерек (`../../../Content/Levels/Swamp.lvl`) | 8 | `sw_s1`, `sw_s2`, `sw_s2S`, `sw_s3`, `sw_s4`, `sw_s5`, `sw_s6`, `sw_s7BF` |
| 10 | Мрачное танго (`../../../Content/Levels/Niflheim.lvl`) | 3 | `nh_s1`, `nh_s2`, `nh_s3BF` |
| 11 | Расхитители руин (`../../../Content/Levels/Ruins.lvl`) | 8 | `ru_s1`, `ru_s2`, `ru_s3`, `ru_s3s`, `ru_s4`, `ru_s4s`, `ru_s5`, `ru_s6BF` |
| 12 | В горах безумия (`../../../Content/Levels/EndofWorld2.lvl`) | 2 | `ew2_s1`, `ew2_s2` |

### Развилки и возвраты

Ссылки слева ведут к XML исходной сцены. Справа указаны цель, зона или счётчик и строка действия. Несколько выходов могут вести к одной цели. Перечислены точки выбора с двумя и более разными целями.

| Откуда | Куда и при каких условиях |
| --- | --- |
| wc_s2 (`../../../Content/Levels/WizardCastle/wc_s2.xml`) | `wc_s3` — `skip_propp` (стр. 213)<br>`wc_s3` — `trigger_tutorial` (стр. 222)<br>`wc_s4` — `trigger_exit` (стр. 421) |
| md_s3 (`../../../Content/Levels/MountainDale/md_s3.xml`) | `md_s3S` — `trigger_secret` (стр. 353)<br>`md_s4` — `trigger_exit` (стр. 377) |
| md_s5 (`../../../Content/Levels/MountainDale/md_s5.xml`) | `md_s5S` — `trigger_mastersword`, `secret5 equal 0` (стр. 151)<br>`md_s6BF` — `trigger_exit` (стр. 175) |
| havindr_s4 (`../../../Content/Levels/Havindr/havindr_s4.xml`) | `havindr_s5` — `trigger_house` (стр. 452)<br>`havindr_s6` — `trigger_exit` (стр. 476) |
| sw_s2 (`../../../Content/Levels/Swamp/sw_s2.xml`) | `sw_s2S` — `trigger_crypt`, `graveyard equal 0`, `crypt equal 0` (стр. 399)<br>`sw_s3` — `trigger_monastery` (стр. 423)<br>`sw_s4` — `trigger_exit` (стр. 524) |
| ru_s2 (`../../../Content/Levels/Ruins/ru_s2.xml`) | `ru_s3` — `trigger_exit` (стр. 153)<br>`ru_s4` — `trigger_exit2` (стр. 178) |
| ru_s3 (`../../../Content/Levels/Ruins/ru_s3.xml`) | `ru_s3s` — `trigger_secret`, `secret equal 0` (стр. 224)<br>`ru_s2` — `trigger_exit` (стр. 248) |
| ru_s4 (`../../../Content/Levels/Ruins/ru_s4.xml`) | `ru_s5` — `trigger_exit` (стр. 323)<br>`ru_s4s` — `trigger_smith`, `smith equal 0` (стр. 333) |

В главе 1 у `wc_s3` есть два выхода обратно в `wc_s2`, включая пропуск обучения. Условие WizardHat в `wc_s2` относится к награде и диалогу. В главах 7 и 12 сценарии возвращаются на модели из предыдущих глав. Например, `wc2_s1` использует `wc_s4`, а `ew2_s1` использует `ew_s3`.

## Дополнительные кампании и сюжетные миссии

### The Stars Are Left

| Глава | Название | Сценариев | Идентификаторы |
| --- | --- | --- | --- |
| 1 | A Shadow Over Aldrheim (`../../../Content/Levels/Tsar/Tsar_WizardCastle.lvl`) | 3 | `twc_s1`, `twc_s2`, `twc_s3BF` |
| 2 | The Fornskogur Horror (`../../../Content/Levels/Tsar/Tsar_Mountaindale.lvl`) | 6 | `tmd_s1`, `tmd_s2`, `tmd_s3`, `tmd_s3S`, `tmd_s4`, `tmd_s5BF` |
| 3 | The Nightmare Corpse-city of R'lyeh (`../../../Content/Levels/Tsar/Tsar_Rlyeh.lvl`) | 9 | `tr_s1`, `tr_s2`, `tr_s3`, `tr_s4`, `tr_s5`, `tr_s6`, `tr_s7`, `tr_s8`, `tr_s9BF` |

| Откуда | Варианты перехода |
| --- | --- |
| tmd_s3 (`../../../Content/Levels/Tsar/Tsar_Mountaindale/tmd_s3.xml`) | `tmd_s3S` — `trigger_secret` (стр. 199)<br>`tmd_s4` — `trigger_exit` (стр. 223) |
| tr_s2 (`../../../Content/Levels/Tsar/Tsar_Rlyeh/tr_s2.xml`) | `tr_s4` — `trigger_waterways` (стр. 234)<br>`tr_s5` — `trigger_watercontrol` (стр. 258)<br>`tr_s6` — `trigger_chasm` (стр. 282)<br>`tr_s7` — `trigger_mirror` (стр. 306)<br>`tr_s8` — `trigger_final` (стр. 330)<br>`tr_s9BF` — `trigger_cthulhu` (стр. 354) |
| tr_s3 (`../../../Content/Levels/Tsar/Tsar_Rlyeh/tr_s3.xml`) | `tr_s4` — `trigger_exit` (стр. 34)<br>`tr_s2` — `trigger_back` (стр. 58) |
| tr_s6 (`../../../Content/Levels/Tsar/Tsar_Rlyeh/tr_s6.xml`) | `tr_s2` — `trigger_back` (стр. 256)<br>`tr_s7` — `trigger_exit`, `doorS6 equal 1` (стр. 281) |
| tr_s7 (`../../../Content/Levels/Tsar/Tsar_Rlyeh/tr_s7.xml`) | `tr_s6` — `trigger_chasm` (стр. 208)<br>`tr_s2` — `trigger_hub` (стр. 233) |

### Dungeons

| Глава | Название | Сценариев | Идентификаторы |
| --- | --- | --- | --- |
| 1 | Dungeons & Daemons (`../../../Content/Levels/Challenges/ch_dungeons_ch1.lvl`) | 9 | `chs_dungeons_ch1_s1`, `chs_dungeons_ch1_s2`, `chs_dungeons_ch1_s3`, `chs_dungeons_ch1_s4`, `chs_dungeons_ch1_s5`, `chs_dungeons_ch1_s6`, `chs_dungeons_ch1_s7`, `chs_dungeons_ch1_s9`, `chs_dungeons_ch1_s9_c1` |
| 2 | Dungeons & Gargoyles (`../../../Content/Levels/Challenges/ch_dungeons_ch2.lvl`) | 9 | `chs_dungeons_ch2_s1`, `chs_dungeons_ch2_s2`, `chs_dungeons_ch2_s3`, `chs_dungeons_ch2_s5`, `chs_dungeons_ch2_s6`, `chs_dungeons_ch2_s7`, `chs_dungeons_ch2_s8`, `chs_dungeons_ch2_s9`, `chs_dungeons_ch2_s10` |

В обеих главах есть переключатель сложности с факелом и счётчиком `hard_on`. Он задан в первой главе (`../../../Content/Levels/Challenges/chs_dungeons_ch1_s2.xml`) и второй главе (`../../../Content/Levels/Challenges/chs_dungeons_ch2_s1.xml`). Пропуски в номерах s8 в первой и s4 во второй присутствуют в самом списке .lvl. Новых сцен для них в реестр не добавлено.

### Отдельные сюжетные миссии

| Название | Сценариев | Идентификаторы |
| --- | --- | --- |
| The Other Side of the Coin (`../../../Content/Levels/Challenges/ch_osotc.lvl`) | 10 | `chs_osotc_s4_c1`, `chs_osotc_s1`, `chs_osotc_s4_c2`, `chs_osotc_s2`, `chs_osotc_s4_c3`, `chs_osotc_s3`, `chs_osotc_s4`, `chs_osotc_s4_c4`, `chs_osotc_s4_c5`, `chs_osotc_s4_credits` |
| Vietnam Rescue Mission (`../../../Content/Levels/Challenges/ch_vietnam.lvl`) | 3 | `chs_vietnam_s1`, `chs_vietnam_s2`, `chs_vietnam_s3` |

Vietnam Rescue Mission использует TimedObjective. Движок регистрирует его дважды, затем убирает из обычного списка испытаний. У Vietnam Survival отдельная карта `ch_fields`. Две главы Dungeons и обе сюжетные миссии входят в категорию движка `StoryChallange`.

## Односценовые карты

### Выживание

| Карта | Файл уровня | Сцена | Волн по XML |
| --- | --- | --- | --- |
| Арена Хавиндра (`../../../Content/Levels/Challenges/ch_arena.lvl`) | `ch_arena` | `chs_havindr_arena` | 20 |
| World's End (`../../../Content/Levels/Challenges/ch_end_of_world.lvl`) | `ch_end_of_world` | `chs_end_of_world` | 20 |
| Vietnam Survival (`../../../Content/Levels/Challenges/ch_fields.lvl`) | `ch_fields` | `chs_fields` | 20 |
| Независимая мастерская Йольнира (`../../../Content/Levels/Challenges/ch_frosty_holiday.lvl`) | `ch_frosty_holiday` | `chs_frosty_holiday` | 20 |
| Поляна (`../../../Content/Levels/Challenges/ch_glade.lvl`) | `ch_glade` | `chs_glade` | 20 |
| Grimnir's Laboratory (`../../../Content/Levels/Challenges/ch_grimlab_build.lvl`) | `ch_grimlab_build` | `chs_grimlab_build` | 16 |
| Пещера (`../../../Content/Levels/Challenges/ch_mines.lvl`) | `ch_mines` | `chs_mines` | 20 |
| Mirror Crystal Cavern Hideout (`../../../Content/Levels/Challenges/ch_mirror_crystal_cavern.lvl`) | `ch_mirror_crystal_cavern` | `chs_mirror_crystal_cavern` | 15 |
| The Invasion of Elwenhús (`../../../Content/Levels/Challenges/ch_necro.lvl`) | `ch_necro` | `chs_necro` | 20 |
| Outsmouth (`../../../Content/Levels/Challenges/ch_outsmouth.lvl`) | `ch_outsmouth` | `chs_outsmouth` | 12 |
| Shrine (`../../../Content/Levels/Challenges/ch_shrine.lvl`) | `ch_shrine` | `chs_shrine` | 20 |
| Топи (`../../../Content/Levels/Challenges/ch_swamp.lvl`) | `ch_swamp` | `chs_swamp` | 20 |
| Volcano Hideout (`../../../Content/Levels/Challenges/ch_volcano_hideout.lvl`) | `ch_volcano_hideout` | `chs_volcano_hideout` | 20 |
| Vulcanus Arena (`../../../Content/Levels/Challenges/ch_vulcanus.lvl`) | `ch_vulcanus` | `chs_vulcanus` | 20 |
| Bout of Madness (`../../../Content/Levels/Challenges/ch_woot_bout_of_madness.lvl`) | `ch_woot_bout_of_madness` | `chs_woot_bout_of_madness` | 20 |
| Elemental Roulette (`../../../Content/Levels/Challenges/ch_woot_elemental_roulette.lvl`) | `ch_woot_elemental_roulette` | `chs_woot_elemental_roulette` | 20 |
| Eye Sockey Rink (`../../../Content/Levels/Challenges/ch_woot_eye_sockey_rink.lvl`) | `ch_woot_eye_sockey_rink` | `chs_woot_eye_sockey_rink` | 20 |

### Versus

| Карта | Сцена |
| --- | --- |
| Lonely Island Cruise (`../../../Content/Levels/Versus/vs_boat.lvl`) | `vs_boat` |
| Замерзшее озеро (`../../../Content/Levels/Versus/vs_frozen_lake.lvl`) | `vs_frozen_lake` |
| Арена Хавиндра (`../../../Content/Levels/Versus/vs_havindrarena.lvl`) | `vs_havindrarena` |
| Glüüm's Temple ¹ (`../../../Content/Levels/Versus/vs_monster_belly.lvl`) | `vs_monster_belly` |
| Tower of Niflheim ¹ (`../../../Content/Levels/Versus/vs_niflheim.lvl`) | `vs_niflheim` |
| Плац (`../../../Content/Levels/Versus/vs_traininggrounds.lvl`) | `vs_traininggrounds` |
| Vulcanus Arena (`../../../Content/Levels/Versus/vs_vulcanus_arena.lvl`) | `vs_vulcanus_arena` |
| Сторожевая башня (`../../../Content/Levels/Versus/vs_watchtower.lvl`) | `vs_watchtower` |
| Diamond Ring (`../../../Content/Levels/Versus/vs_woot_diamond_ring.lvl`) | `vs_woot_diamond_ring` |
| Elemental Roulette (`../../../Content/Levels/Versus/vs_woot_elemental_roulette.lvl`) | `vs_woot_elemental_roulette` |
| Pool of Undeniable Moisture (`../../../Content/Levels/Versus/vs_woot_halls_of_moisture.lvl`) | `vs_woot_halls_of_moisture` |
| Prize Podium (`../../../Content/Levels/Versus/vs_woot_prize_podium.lvl`) | `vs_woot_prize_podium` |

¹ В русских таблицах для этих двух карт не найдено названий. Взяты английские названия. Остальные подписи сохранены в написании из русских таблиц, включая английский текст.

Меню выбора режима Versus содержит Death Match, Brawl и Krietor’s Tourney. В перечислении Rulesets и обработчиках настроек присутствуют также Pyrite и King. В проверенном списке выбора этих двух пунктов нет. Совместимость каждого правила со всеми картами не проверялась.

## Сценарии без найденного входа и дополнительные файлы

- mi_s4H (`../../../Content/Levels/Mines/mi_s4H.xml`) есть в главе 8, но к нему не ведёт путь от старта. На строке 436 он обращается к `mi_s5HBF`, отсутствующему в списке главы и среди её XML. Основная ветка идёт из `mi_s4` в `mi_s5BF`.

- tr_s3 (`../../../Content/Levels/Tsar/Tsar_Rlyeh/tr_s3.xml`) входит в третью главу The Stars Are Left. Найдены исходящие переходы в `tr_s4` и `tr_s2`, входящий переход из достижимых сцен не найден.

- chs_osotc_s4_credits (`../../../Content/Levels/Challenges/chs_osotc_s4_credits.xml`) использует ту же модель, что chs_osotc_s4_c5 (`../../../Content/Levels/Challenges/chs_osotc_s4_c5.xml`). Титры запускает второй сценарий. Путь к первому через enterScene или changeScene не найден.

- havindr_s5HBF (`../../../Content/Levels/Havindr/havindr_s5HBF.xml`) имеет собственный XNB, но отсутствует в файлах .lvl. Именно этот XML даёт 142-й сценарий в старой инвентаризации моделей. В главе 4 указан `havindr_s7BF`.

- ch_shrine.xml (`../../../Content/Levels/Challenges/ch_shrine.xml`) описывает уже учтённую сцену `chs_shrine`. Сам файл имеет корневой тег Level и не добавляет отдельной карты.

## Как проверить

Просканированы 48 файлов .lvl и 165 XML под Content/Levels. Из XML 142 имеют корневой тег Scene, 18 содержат диалоги, 4 описывают вступительные ролики, 1 дублирует описание уровня. Все 142 пути Scene сверены с локальной ведомостью моделей (`../../../FirstPersonMod/rebuild_all/output/scene_manifest.json`).

В каждом .lvl взяты Start.scene и все Scenes/Scene, для каждого XML проверен model относительно папки сценария. Входы ищутся от Start по 94 действиям changeScene и 25 действиям enterScene без учёта регистра. Закомментированные действия исключены. Повторные и альтернативные переходы сохранены с исходными номерами строк. Закрытая дверь, условия в коде босса, права на дополнения и состояние сохранения в этом графе не моделируются.

Последовательность глав и состав групп сверены с классами Magicka.Levels.Campaign.LevelManager и Magicka.GameLogic.GameStates.Menu.Main.SubMenuCharacterSelect в локальной Magicka.exe. Для названий глав использован ключ Description, для остальных уровней Name. В поле title указаны ключ, путь и номер строки таблицы локализации.
