# Ориентиры Magicka

Координаты взяты из местных XNB. Ось Y задаёт высоту. Для областей указаны центры повёрнутых объёмов. Высота центра может отличаться от высоты пола. Строки NavMesh обозначают выбранные по форме дороги ориентиры с высотой, рассчитанной внутри соответствующего треугольника. В колонке «Метка» приведено имя из файла или номер треугольника. Показаны старт и возрождение первого игрока. Для остальных игроков координаты есть в TSV.

В атласе (`atlas.html`) можно выбрать сцену, найти точку по имени и посмотреть границы областей. Сетка отражает данные навигации уровня. Лёд, открытые двери и другие изменения во время игры на ней не отображаются.

**Глава 1** · wc_s4 (`atlas.html#wc_s4`) · wc_s5 (`atlas.html#wc_s5`)

**Глава 2** · md_s1 (`atlas.html#md_s1`) · md_s2 (`atlas.html#md_s2`) · md_s3 (`atlas.html#md_s3`) · md_s3S (`atlas.html#md_s3s`) · md_s4 (`atlas.html#md_s4`) · md_s5 (`atlas.html#md_s5`) · md_s5S (`atlas.html#md_s5s`) · md_s6BF (`atlas.html#md_s6bf`)

**Глава 3** · hl_s1 (`atlas.html#hl_s1`) · hl_s2 (`atlas.html#hl_s2`) · hl_s3 (`atlas.html#hl_s3`) · hl_s4 (`atlas.html#hl_s4`) · hl_s5BF (`atlas.html#hl_s5bf`)

**Глава 4** · havindr_s1 (`atlas.html#havindr_s1`) · havindr_s2 (`atlas.html#havindr_s2`) · havindr_s3 (`atlas.html#havindr_s3`) · havindr_s4 (`atlas.html#havindr_s4`) · havindr_s5 (`atlas.html#havindr_s5`) · havindr_s6 (`atlas.html#havindr_s6`) · havindr_s7BF (`atlas.html#havindr_s7bf`)

**Глава 5** · bf_s1 (`atlas.html#bf_s1`) · bf_s2 (`atlas.html#bf_s2`) · bf_s3 (`atlas.html#bf_s3`) · bf_s4BF (`atlas.html#bf_s4bf`)

**Глава 6** · ew_s1 (`atlas.html#ew_s1`) · ew_s2 (`atlas.html#ew_s2`) · ew_s3 (`atlas.html#ew_s3`) · ew_s4 (`atlas.html#ew_s4`) · ew_s5 (`atlas.html#ew_s5`)

**Глава 7** · wc2_s1 (`atlas.html#wc2_s1`) · wc2_s2 (`atlas.html#wc2_s2`)

**Глава 8** · mi_s1 (`atlas.html#mi_s1`) · mi_s2 (`atlas.html#mi_s2`) · mi_s3 (`atlas.html#mi_s3`) · mi_s4 (`atlas.html#mi_s4`) · mi_s4H (`atlas.html#mi_s4h`) · mi_s5BF (`atlas.html#mi_s5bf`)

**Глава 9** · sw_s1 (`atlas.html#sw_s1`) · sw_s2 (`atlas.html#sw_s2`) · sw_s2S (`atlas.html#sw_s2s`) · sw_s3 (`atlas.html#sw_s3`) · sw_s4 (`atlas.html#sw_s4`) · sw_s5 (`atlas.html#sw_s5`) · sw_s6 (`atlas.html#sw_s6`) · sw_s7BF (`atlas.html#sw_s7bf`)

**Глава 10** · nh_s1 (`atlas.html#nh_s1`) · nh_s2 (`atlas.html#nh_s2`) · nh_s3BF (`atlas.html#nh_s3bf`)

**Глава 11** · ru_s1 (`atlas.html#ru_s1`) · ru_s2 (`atlas.html#ru_s2`) · ru_s3 (`atlas.html#ru_s3`) · ru_s3s (`atlas.html#ru_s3s`) · ru_s4 (`atlas.html#ru_s4`) · ru_s4s (`atlas.html#ru_s4s`) · ru_s5 (`atlas.html#ru_s5`) · ru_s6BF (`atlas.html#ru_s6bf`)

**Глава 12** · ew2_s1 (`atlas.html#ew2_s1`) · ew2_s2 (`atlas.html#ew2_s2`)

Переходы и точки возрождения сверены с активными командами XML. Если в условии перехода нет отдельной области, его запускает сценарий. Указана позиция первого игрока в группе возрождения.

## wc_s4 · Двор замка и разрушенный мост

Подсказка у моста предлагает заморозить воду. Сетка прерывается между берегами. Подсказка о контрольной точке и её активация находятся в разных местах.

- Возрождение `move0` (-10.49, 10.18, -8.36)
- Возрождение `cp_0` (49.21, 0.20, -78.52)
- `trigger_exit` (`atlas.html#wc_s4/trigger_exit`) → wc_s5 · start0 (`atlas.html#wc_s5/start0`)

Открыть карту (`atlas.html#wc_s4`) · Сценарий (`../../../Content/Levels/WizardCastle/wc_s4.xml`) · Все области и точки (`wc_s4.tsv`) · Треугольники навигации (`wc_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#wc_s4/checkpoint_activate`) | 50.35 | 1.23 | -82.23 | `checkpoint_activate` |
| Берег у разрушенного моста (`atlas.html#wc_s4/NavMesh%20%2365`) | 31.00 | 0.58 | -45.00 | `NavMesh #65` |
| Верхний пролёт (`atlas.html#wc_s4/NavMesh%20%2341`) | -3.20 | 9.48 | 7.00 | `NavMesh #41` |
| Возрождение после заставки (`atlas.html#wc_s4/move0`) | -10.49 | 10.18 | -8.36 | `move0` |
| Возрождение у контрольной точки (`atlas.html#wc_s4/cp_0`) | 49.21 | 0.20 | -78.52 | `cp_0` |
| Восточная кромка берега (`atlas.html#wc_s4/NavMesh%20%2326`) | 42.00 | 0.62 | -64.00 | `NavMesh #26` |
| Двери замка (`atlas.html#wc_s4/poi_castledoors`) | -9.35 | 11.03 | -13.10 | `poi_castledoors` |
| Дверца во дворе (`atlas.html#wc_s4/poi_sturdy`) | -20.82 | 10.44 | 3.98 | `poi_sturdy` |
| Книга grease (`atlas.html#wc_s4/spawn_grease`) | 87.76 | 0.23 | -6.44 | `spawn_grease` |
| Книга teleport (`atlas.html#wc_s4/spawn_teleport`) | 40.63 | 20.13 | -17.59 | `spawn_teleport` |
| Крик у дороги (`atlas.html#wc_s4/trigger_scream`) | 31.40 | 1.82 | -0.70 | `trigger_scream` |
| Кромка дальнего берега (`atlas.html#wc_s4/NavMesh%20%2323`) | 29.00 | 0.62 | -63.00 | `NavMesh #23` |
| Лось (`atlas.html#wc_s4/poi_moose`) | 21.90 | 1.08 | 8.13 | `poi_moose` |
| Начало сцены (`atlas.html#wc_s4/start0`) | -9.48 | 10.28 | -16.37 | `start0` |
| Осмотр моста (`atlas.html#wc_s4/poi_bridge`) | 32.77 | 1.08 | -48.77 | `poi_bridge` |
| Переход в wc_s5 (`atlas.html#wc_s4/trigger_exit`) | 42.19 | 1.42 | -93.91 | `trigger_exit` |
| Поворот лестницы (`atlas.html#wc_s4/NavMesh%20%2343`) | 2.00 | 5.62 | 15.00 | `NavMesh #43` |
| Подсказка о заморозке воды (`atlas.html#wc_s4/trigger_past`) | 35.98 | 1.27 | -52.87 | `trigger_past` |
| Подсказка о контрольной точке (`atlas.html#wc_s4/trigger_checkpoint`) | 38.86 | 1.27 | -71.31 | `trigger_checkpoint` |
| Почтовый ящик (`atlas.html#wc_s4/poi_spam`) | 12.72 | 1.08 | 16.06 | `poi_spam` |
| Развилка у спуска (`atlas.html#wc_s4/NavMesh%20%2349`) | 18.00 | 0.58 | 20.00 | `NavMesh #49` |
| Узкая дорога (`atlas.html#wc_s4/NavMesh%20%2363`) | 32.30 | 0.58 | -29.00 | `NavMesh #63` |
| Цель выходной сцены (`atlas.html#wc_s4/exit`) | 40.92 | 0.54 | -99.97 | `exit` |
| Ящик во дворе (`atlas.html#wc_s4/poi_box`) | -26.91 | 9.98 | 7.18 | `poi_box` |

## wc_s5 · Ферма и лагерь солдат

Выход завершает главу только после события Trollencounter over. Область trigger_opengates записана в XNB, но сценарий её не опрашивает. Восточный проём отмечен по сетке возле spawn_troll.

- Возрождение `boss0` (42.30, 0.48, -122.70)
- `trigger_exit` (`atlas.html#wc_s5/trigger_exit`) → Завершение главы

Открыть карту (`atlas.html#wc_s5`) · Сценарий (`../../../Content/Levels/WizardCastle/wc_s5.xml`) · Все области и точки (`wc_s5.tsv`) · Треугольники навигации (`wc_s5-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Бой с троллем (`atlas.html#wc_s5/trigger_troll`) | 46.77 | 1.67 | -122.99 | `trigger_troll` |
| Возрождение у лагеря (`atlas.html#wc_s5/boss0`) | 42.30 | 0.48 | -122.70 | `boss0` |
| Восточный проём в частоколе (`atlas.html#wc_s5/NavMesh%20%23250`) | 62.00 | 0.29 | -141.00 | `NavMesh #250` |
| Встреча у фермы (`atlas.html#wc_s5/trigger_girlie`) | 20.52 | 0.81 | 17.54 | `trigger_girlie` |
| Завершение главы после боя (`atlas.html#wc_s5/trigger_exit`) | 72.41 | 1.38 | -151.25 | `trigger_exit` |
| Засада (`atlas.html#wc_s5/trigger_ambush`) | 35.43 | 0.81 | -5.15 | `trigger_ambush` |
| Изгиб перед лесом (`atlas.html#wc_s5/NavMesh%20%2399`) | 32.00 | 0.29 | -28.00 | `NavMesh #99` |
| Конец вступительного движения (`atlas.html#wc_s5/move0`) | 54.97 | 1.39 | 37.64 | `move0` |
| Малые ворота фермы (`atlas.html#wc_s5/poi_smallgate`) | 5.49 | 0.79 | 8.73 | `poi_smallgate` |
| Место появления тролля (`atlas.html#wc_s5/spawn_troll`) | 60.66 | 0.74 | -140.02 | `spawn_troll` |
| Метка за проёмом (`atlas.html#wc_s5/move_troll`) | 65.04 | 1.17 | -144.32 | `move_troll` |
| Начало сцены (`atlas.html#wc_s5/start0`) | 56.31 | 0.26 | 41.48 | `start0` |
| Пауки (`atlas.html#wc_s5/trigger_spiders`) | 27.89 | 0.81 | -44.06 | `trigger_spiders` |
| Поворот возле фермы (`atlas.html#wc_s5/NavMesh%20%23167`) | 37.00 | 0.29 | 23.00 | `NavMesh #167` |
| Пост солдат (`atlas.html#wc_s5/spawn_soldiers`) | 39.00 | 1.42 | -79.36 | `spawn_soldiers` |
| Проём у лагеря (`atlas.html#wc_s5/NavMesh%20%2338`) | 41.80 | 0.29 | -102.00 | `NavMesh #38` |
| Разговор у лагеря (`atlas.html#wc_s5/trigger_soldierchat`) | 40.43 | 1.42 | -99.09 | `trigger_soldierchat` |
| Столкновение в лесу (`atlas.html#wc_s5/trigger_goblinspiders`) | 31.59 | 0.81 | -17.96 | `trigger_goblinspiders` |
| Сужение после пауков (`atlas.html#wc_s5/NavMesh%20%23236`) | 31.00 | 0.53 | -55.00 | `NavMesh #236` |
| Цель выходной сцены (`atlas.html#wc_s5/exit`) | 77.17 | 1.65 | -158.62 | `exit` |

## md_s1 · Дорога к мельнице

Первая сцена второй главы. В сценарии нет отдельного вызова triggerCheckpoint. Переход в следующую сцену проверяет присутствие волшебника в trigger_exit.

- `trigger_exit` (`atlas.html#md_s1/trigger_exit`) → md_s2 · start0 (`atlas.html#md_s2/start0`)

Открыть карту (`atlas.html#md_s1`) · Сценарий (`../../../Content/Levels/MountainDale/md_s1.xml`) · Все области и точки (`md_s1.tsv`) · Треугольники навигации (`md_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад у дороги (`atlas.html#md_s1/move_vlad`) | 7.05 | 0.73 | 0.79 | `move_vlad` |
| Водяная мельница (`atlas.html#md_s1/watermill`) | 40.07 | 1.00 | -79.60 | `watermill` |
| Изгиб у леса (`atlas.html#md_s1/NavMesh%20%2338`) | 6.00 | 0.29 | -14.00 | `NavMesh #38` |
| Камера у поворота (`atlas.html#md_s1/trigger_startcamera`) | 4.59 | 0.44 | -9.04 | `trigger_startcamera` |
| Книга rain (`atlas.html#md_s1/spawn_item1`) | 2.10 | -0.06 | -58.61 | `spawn_item1` |
| Конец вступительного движения (`atlas.html#md_s1/move0`) | 7.50 | 0.96 | 14.98 | `move0` |
| Начало сцены (`atlas.html#md_s1/start0`) | 8.73 | 0.44 | 23.42 | `start0` |
| Область разбойников (`atlas.html#md_s1/checkbox_band`) | 14.29 | 0.33 | -26.13 | `checkbox_band` |
| Переход в md_s2 (`atlas.html#md_s1/trigger_exit`) | 61.23 | 1.52 | -98.14 | `trigger_exit` |
| Поворот за лагерем (`atlas.html#md_s1/NavMesh%20%233`) | 27.00 | 0.29 | -48.00 | `NavMesh #3` |
| Поворот у мельницы (`atlas.html#md_s1/NavMesh%20%2390`) | 49.00 | 0.29 | -80.00 | `NavMesh #90` |
| Последняя атака (`atlas.html#md_s1/trigger_lastattack`) | 36.03 | 0.09 | -55.47 | `trigger_lastattack` |
| Столкновение в лагере (`atlas.html#md_s1/trigger_encounter`) | 17.67 | 0.81 | -40.35 | `trigger_encounter` |
| Цель выходной сцены (`atlas.html#md_s1/exit`) | 65.33 | 0.47 | -105.07 | `exit` |

## md_s2 · Рыбацкая деревня

Возрождение привязано к группе move. Указатель village_sign, дверь door0 и место осмотра poi_herring обозначены отдельными точками. Выход ведёт в md_s3.

- Возрождение `move0` (-2.44, 0.76, 7.75)
- `trigger_exit` (`atlas.html#md_s2/trigger_exit`) → md_s3 · start0 (`atlas.html#md_s3/start0`)

Открыть карту (`atlas.html#md_s2`) · Сценарий (`../../../Content/Levels/MountainDale/md_s2.xml`) · Все области и точки (`md_s2.tsv`) · Треугольники навигации (`md_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение при входе (`atlas.html#md_s2/move0`) | -2.44 | 0.76 | 7.75 | `move0` |
| Встреча в деревне (`atlas.html#md_s2/trigger_villageintroduction`) | 4.83 | 1.08 | -5.68 | `trigger_villageintroduction` |
| Встреча с Владом (`atlas.html#md_s2/trigger_vlad`) | 56.28 | 1.02 | -25.95 | `trigger_vlad` |
| Гоблины в лодке (`atlas.html#md_s2/trigger_boatgoblins`) | 26.69 | 1.02 | -3.53 | `trigger_boatgoblins` |
| Дверь у рыбацких домов (`atlas.html#md_s2/door0`) | 8.08 | 0.37 | -20.39 | `door0` |
| Изгиб у воды (`atlas.html#md_s2/NavMesh%20%2360`) | 21.00 | 0.50 | -8.00 | `NavMesh #60` |
| Камера над площадью (`atlas.html#md_s2/camera_lock`) | 45.37 | 2.64 | 4.05 | `camera_lock` |
| Начало сцены (`atlas.html#md_s2/start0`) | -4.81 | 0.66 | 11.51 | `start0` |
| Осмотр сельди (`atlas.html#md_s2/poi_herring`) | 12.49 | 1.15 | -20.92 | `poi_herring` |
| Переход в md_s3 (`atlas.html#md_s2/trigger_exit`) | 65.38 | 0.69 | -36.88 | `trigger_exit` |
| Площадь у воды (`atlas.html#md_s2/enc0`) | 32.61 | 0.45 | -1.92 | `enc0` |
| Поворот у домов (`atlas.html#md_s2/NavMesh%20%2357`) | 14.00 | 0.50 | -10.00 | `NavMesh #57` |
| Развилка за площадью (`atlas.html#md_s2/NavMesh%20%2310`) | 42.00 | 0.49 | -4.00 | `NavMesh #10` |
| Спуск за деревней (`atlas.html#md_s2/NavMesh%20%2318`) | 50.00 | 0.63 | -15.00 | `NavMesh #18` |
| Указатель (`atlas.html#md_s2/village_sign`) | 1.69 | 1.01 | -5.85 | `village_sign` |
| Уход Влада (`atlas.html#md_s2/trigger_removevlad`) | 59.96 | 1.02 | -32.32 | `trigger_removevlad` |
| Цель выходной сцены (`atlas.html#md_s2/exit`) | 70.17 | 0.25 | -38.60 | `exit` |

## md_s3 · Лесная дорога и засада

Для перехода в md_s4 достаточно войти в trigger_exit. Лесная засада начинается после trigger_encounter, если в trigger_encounter1 присутствует волшебник и на карте не осталось ни гоблинов-разбойников, ни гоблинов-лучников. Секретный проход ведёт в md_s3S.

- Возрождение `move0` (-4.26, 1.10, 11.74)
- Возрождение `cp_0` (38.14, 0.25, -20.44)
- `trigger_secret` (`atlas.html#md_s3/trigger_secret`) → md_s3S · start0 (`atlas.html#md_s3s/start0`)
- `trigger_exit` (`atlas.html#md_s3/trigger_exit`) → md_s4 · start0 (`atlas.html#md_s4/start0`)

Открыть карту (`atlas.html#md_s3`) · Сценарий (`../../../Content/Levels/MountainDale/md_s3.xml`) · Все области и точки (`md_s3.tsv`) · Треугольники навигации (`md_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#md_s3/checkpoint_activate`) | 37.43 | 1.28 | -23.79 | `checkpoint_activate` |
| Возвращение из md_s3S (`atlas.html#md_s3/return0`) | 65.27 | 0.23 | -52.37 | `return0` |
| Возрождение после вступления (`atlas.html#md_s3/move0`) | -4.26 | 1.10 | 11.74 | `move0` |
| Возрождение у контрольной точки (`atlas.html#md_s3/cp_0`) | 38.14 | 0.25 | -20.44 | `cp_0` |
| Встреча с Владом после зачистки (`atlas.html#md_s3/trigger_vlad`) | 109.47 | 0.69 | -0.93 | `trigger_vlad` |
| Вход в бой с разбойниками (`atlas.html#md_s3/trigger_encounter1`) | 59.31 | 0.87 | -12.47 | `trigger_encounter1` |
| Запертая дверь (`atlas.html#md_s3/woodlocked`) | -4.19 | 0.00 | -23.65 | `woodlocked` |
| Засада гоблинов (`atlas.html#md_s3/trigger_hiddengoblins`) | 23.58 | 1.21 | -16.51 | `trigger_hiddengoblins` |
| Изгиб у поваленного дерева (`atlas.html#md_s3/NavMesh%20%2315`) | 97.00 | 0.76 | -14.00 | `NavMesh #15` |
| Лесоруб (`atlas.html#md_s3/spawn_woodcutter`) | 2.82 | 0.77 | -25.40 | `spawn_woodcutter` |
| Лось (`atlas.html#md_s3/poi_moose_s3`) | 17.05 | 0.61 | -36.20 | `poi_moose_s3` |
| Начало сцены (`atlas.html#md_s3/start0`) | -6.78 | 0.66 | 17.44 | `start0` |
| Ответвление в md_s3S (`atlas.html#md_s3/trigger_secret`) | 67.41 | 0.42 | -56.16 | `trigger_secret` |
| Первая граница лесной засады (`atlas.html#md_s3/trigger_encounter`) | 40.69 | 0.87 | -14.40 | `trigger_encounter` |
| Переход в md_s4 (`atlas.html#md_s3/trigger_exit`) | 105.23 | 1.81 | -31.42 | `trigger_exit` |
| Поваленное дерево (`atlas.html#md_s3/fallen_tree0`) | 116.16 | 0.92 | 1.20 | `fallen_tree0` |
| Поворот в лесу (`atlas.html#md_s3/NavMesh%20%2375`) | 6.00 | 0.76 | -15.00 | `NavMesh #75` |
| Развилка у секретного прохода (`atlas.html#md_s3/NavMesh%20%235`) | 66.00 | 0.10 | -45.00 | `NavMesh #5` |
| Стража гоблинов (`atlas.html#md_s3/trigger_goblinguards`) | 89.80 | 0.88 | -4.88 | `trigger_goblinguards` |
| Тролль у лесоруба (`atlas.html#md_s3/spawn_troll`) | 19.23 | 0.38 | -35.02 | `spawn_troll` |

## md_s3S · Тайная поляна с мечом

Ответвление от md_s3. Вход в trigger_goback возвращает группу к точкам return на лесной дороге. Сценарий не требует подбирать предмет перед возвращением.

- `trigger_goback` (`atlas.html#md_s3s/trigger_goback`) → md_s3 · return0 (`atlas.html#md_s3/return0`)

Открыть карту (`atlas.html#md_s3s`) · Сценарий (`../../../Content/Levels/MountainDale/md_s3S.xml`) · Все области и точки (`md_s3s.tsv`) · Треугольники навигации (`md_s3s-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение в md_s3 (`atlas.html#md_s3s/trigger_goback`) | 7.44 | 0.85 | -4.57 | `trigger_goback` |
| Вход на поляну (`atlas.html#md_s3s/move0`) | 5.38 | 0.77 | -14.30 | `move0` |
| Меч (`atlas.html#md_s3s/spawn_mastersword`) | 7.46 | 2.48 | -49.15 | `spawn_mastersword` |
| Надпись у меча (`atlas.html#md_s3s/master_text`) | 7.47 | 1.42 | -47.50 | `master_text` |
| Начало сцены (`atlas.html#md_s3s/start0`) | 6.23 | 0.29 | -10.69 | `start0` |

## md_s4 · Лагерь гоблинов и шаман

Переход в md_s5 сработает при входе в trigger_exit, когда число goblin_shaman на всей карте равно нулю. Проверка выхода охватывает и шаманов за пределами checkbox_shaman. Контрольная точка записывается после диалога forest_blast.

- Возрождение `move0` (8.17, -2.78, -14.75)
- `trigger_exit` (`atlas.html#md_s4/trigger_exit`) → md_s5 · start0 (`atlas.html#md_s5/start0`)

Открыть карту (`atlas.html#md_s4`) · Сценарий (`../../../Content/Levels/MountainDale/md_s4.xml`) · Все области и точки (`md_s4.tsv`) · Треугольники навигации (`md_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение после взрыва (`atlas.html#md_s4/move0`) | 8.17 | -2.78 | -14.75 | `move0` |
| Книга Nullify (`atlas.html#md_s4/spawn_item0`) | -20.69 | 1.32 | -73.09 | `spawn_item0` |
| Лагерь гоблинов (`atlas.html#md_s4/checkbox_camp`) | 5.49 | -3.10 | -20.75 | `checkbox_camp` |
| Место появления шамана (`atlas.html#md_s4/spawn_shaman`) | -19.06 | 2.97 | -76.14 | `spawn_shaman` |
| Начало боя с шаманом (`atlas.html#md_s4/trigger_shaman`) | -11.40 | 1.63 | -47.22 | `trigger_shaman` |
| Начало сцены (`atlas.html#md_s4/start0`) | 6.44 | -2.75 | -8.38 | `start0` |
| Низина у лагеря (`atlas.html#md_s4/NavMesh%20%2355`) | 3.00 | -3.30 | -29.00 | `NavMesh #55` |
| Область боя с шаманом (`atlas.html#md_s4/checkbox_shaman`) | -8.69 | 0.62 | -64.56 | `checkbox_shaman` |
| Переход в md_s5 после гибели шаманов (`atlas.html#md_s4/trigger_exit`) | 15.69 | 1.63 | -84.27 | `trigger_exit` |
| Поворот на возвышении (`atlas.html#md_s4/NavMesh%20%2346`) | -9.00 | 0.38 | -38.00 | `NavMesh #46` |
| Позиция у входа в бой (`atlas.html#md_s4/enc0`) | -13.11 | 0.50 | -53.88 | `enc0` |
| Просека у выхода (`atlas.html#md_s4/NavMesh%20%2323`) | 7.00 | 0.42 | -78.00 | `NavMesh #23` |

## md_s5 · Тролли на лесной тропе

Вход в trigger_exit ведёт на арену md_s6BF. Секретный проход trigger_mastersword открывает ответвление md_s5S, когда secret5 равен нулю. При возвращении группа появляется в точках return.

- Возрождение `move0` (1.25, 0.91, 1.25)
- `trigger_mastersword` (`atlas.html#md_s5/trigger_mastersword`) → md_s5S · start0 (`atlas.html#md_s5s/start0`)
- `trigger_exit` (`atlas.html#md_s5/trigger_exit`) → md_s6BF · start0 (`atlas.html#md_s6bf/start0`)

Открыть карту (`atlas.html#md_s5`) · Сценарий (`../../../Content/Levels/MountainDale/md_s5.xml`) · Все области и точки (`md_s5.tsv`) · Треугольники навигации (`md_s5-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение из md_s5S (`atlas.html#md_s5/return0`) | 15.88 | 0.52 | -38.59 | `return0` |
| Возрождение при входе (`atlas.html#md_s5/move0`) | 1.25 | 0.91 | 1.25 | `move0` |
| Восточная тропа (`atlas.html#md_s5/NavMesh%20%2339`) | 26.00 | 0.70 | -19.00 | `NavMesh #39` |
| Вход в бой с троллями (`atlas.html#md_s5/trigger_angrytrolls`) | 25.77 | 1.07 | -28.17 | `trigger_angrytrolls` |
| Гоблины за развилкой (`atlas.html#md_s5/trigger_endgoblins`) | 42.09 | 1.07 | -40.61 | `trigger_endgoblins` |
| Западная тропа (`atlas.html#md_s5/NavMesh%20%2362`) | 12.00 | 0.70 | -19.00 | `NavMesh #62` |
| Лось (`atlas.html#md_s5/poi_moose_s5`) | 31.32 | 0.65 | -9.93 | `poi_moose_s5` |
| Начало сцены (`atlas.html#md_s5/start0`) | -8.03 | 0.52 | 3.90 | `start0` |
| Ответвление в md_s5S (`atlas.html#md_s5/trigger_mastersword`) | 12.20 | 1.55 | -39.93 | `trigger_mastersword` |
| Переход на арену md_s6BF (`atlas.html#md_s5/trigger_exit`) | 61.48 | 1.38 | -92.62 | `trigger_exit` |
| Подход к арене (`atlas.html#md_s5/NavMesh%20%232`) | 60.00 | 0.70 | -84.00 | `NavMesh #2` |
| Появление троллей (`atlas.html#md_s5/spawn_angrytrolls`) | 11.37 | 0.72 | -40.32 | `spawn_angrytrolls` |
| Узкий участок за поворотом (`atlas.html#md_s5/NavMesh%20%2310`) | 53.00 | 0.70 | -60.00 | `NavMesh #10` |

## md_s5S · Тайник с холодильником

Ответвление от md_s5. Действие у poi_open открывает холодильник. Для возвращения в md_s5 требуется только войти в trigger_goback.

- `trigger_goback` (`atlas.html#md_s5s/trigger_goback`) → md_s5 · return0 (`atlas.html#md_s5/return0`)

Открыть карту (`atlas.html#md_s5s`) · Сценарий (`../../../Content/Levels/MountainDale/md_s5S.xml`) · Все области и точки (`md_s5s.tsv`) · Треугольники навигации (`md_s5s-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение в md_s5 (`atlas.html#md_s5s/trigger_goback`) | 2.25 | 1.06 | -23.47 | `trigger_goback` |
| Вход в тайник (`atlas.html#md_s5s/move0`) | -5.69 | 0.31 | -26.23 | `move0` |
| Дверца холодильника (`atlas.html#md_s5s/poi_close`) | -23.90 | 1.05 | -41.95 | `poi_close` |
| Начало сцены (`atlas.html#md_s5s/start0`) | -0.55 | 0.29 | -23.48 | `start0` |
| Открыть холодильник (`atlas.html#md_s5s/poi_open`) | -25.85 | 1.05 | -41.36 | `poi_open` |
| Предмет в тайнике (`atlas.html#md_s5s/spawn_item0`) | -25.99 | 1.46 | -42.49 | `spawn_item0` |

## md_s6BF · Ёрмунганд

Вход в trigger_cutscene запускает встречу. В начале боя записывается контрольная точка boss. Глава завершается по событию BossDead. Позиция move_exit служит для финальной сцены.

- Возрождение `boss0` (0.25, 0.97, 19.90)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#md_s6bf`) · Сценарий (`../../../Content/Levels/MountainDale/md_s6BF.xml`) · Все области и точки (`md_s6bf.tsv`) · Треугольники навигации (`md_s6bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад на арене (`atlas.html#md_s6bf/move_vlad`) | 1.07 | 0.95 | 16.76 | `move_vlad` |
| Возрождение на арене (`atlas.html#md_s6bf/boss0`) | 0.25 | 0.97 | 19.90 | `boss0` |
| Вход в бой и начало заставки (`atlas.html#md_s6bf/trigger_cutscene`) | 7.96 | 0.74 | 30.55 | `trigger_cutscene` |
| Метка финальной сцены (`atlas.html#md_s6bf/move_exit`) | -12.25 | 1.03 | -12.04 | `move_exit` |
| Начало сцены (`atlas.html#md_s6bf/start0`) | 1.35 | 1.27 | 44.40 | `start0` |
| Появление Ёрмунганда (`atlas.html#md_s6bf/spawn_jormungandr`) | -5.29 | 0.43 | 4.51 | `spawn_jormungandr` |

## hl_s1 · Ветряная мельница и причал

Для посадки нужен волшебник в trigger_vlad и отсутствие врагов фракции evil в checkbox_end. После разговора с Владом или его пропуска сцена сменяется на hl_s2. Исход налёта на деревню отдельно не проверяется.

- Возрождение `cp_0` (71.44, 4.56, -118.38)
- По сценарию → hl_s2 · start0 (`atlas.html#hl_s2/start0`)

Открыть карту (`atlas.html#hl_s1`) · Сценарий (`../../../Content/Levels/Highlands/hl_s1.xml`) · Все области и точки (`hl_s1.tsv`) · Треугольники навигации (`hl_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#hl_s1/checkpoint_activate`) | 73.13 | 5.59 | -121.36 | `checkpoint_activate` |
| Бой у мельницы (`atlas.html#hl_s1/trigger_windmill`) | 44.16 | 4.74 | -87.43 | `trigger_windmill` |
| Ветряная мельница (`atlas.html#hl_s1/poi_windmill`) | 31.29 | 9.34 | -111.49 | `poi_windmill` |
| Возрождение у контрольной точки (`atlas.html#hl_s1/cp_0`) | 71.44 | 4.56 | -118.38 | `cp_0` |
| Встреча с Владом и посадка (`atlas.html#hl_s1/trigger_vlad`) | 117.08 | 5.51 | -183.43 | `trigger_vlad` |
| Гоблины у причала (`atlas.html#hl_s1/trigger_airship`) | 63.30 | 6.71 | -136.76 | `trigger_airship` |
| Камень у мельницы (`atlas.html#hl_s1/poi_waystone2`) | 42.05 | 4.51 | -103.62 | `poi_waystone2` |
| Камень у причала (`atlas.html#hl_s1/poi_waystone3`) | 108.96 | 4.51 | -185.02 | `poi_waystone3` |
| Начало налёта на деревню (`atlas.html#hl_s1/trigger_villageraid`) | 36.99 | 0.63 | -50.45 | `trigger_villageraid` |
| Начало сцены (`atlas.html#hl_s1/start0`) | 6.03 | 0.72 | 6.76 | `start0` |
| Область зачистки у причала (`atlas.html#hl_s1/checkbox_end`) | 96.80 | 3.60 | -181.37 | `checkbox_end` |
| Область налёта (`atlas.html#hl_s1/checkbox_village`) | 35.90 | 1.32 | -59.10 | `checkbox_village` |
| Первый путевой камень (`atlas.html#hl_s1/poi_waystone1`) | 10.19 | 0.32 | -13.40 | `poi_waystone1` |
| Пикник (`atlas.html#hl_s1/poi_picnic`) | 107.29 | 4.76 | -188.23 | `poi_picnic` |
| Поворот к причалу (`atlas.html#hl_s1/NavMesh%20%2339`) | 80.00 | 5.32 | -170.00 | `NavMesh #39` |
| Поворот перед деревней (`atlas.html#hl_s1/NavMesh%20%23182`) | 19.00 | 0.54 | -25.00 | `NavMesh #182` |
| Подход к мельнице (`atlas.html#hl_s1/NavMesh%20%23138`) | 45.00 | 0.47 | -70.00 | `NavMesh #138` |
| Позиция на дирижабле (`atlas.html#hl_s1/airship0`) | 96.27 | 4.42 | -202.36 | `airship0` |

## hl_s2 · Перелёт на дирижабле

Бой запускается автоматически. Скрипт отсчитывает интервалы между налётами. После четвёртого налёта появляется Влад. За шестым налётом идут авария и автоматический переход в hl_s3. Дверь на палубе не служит выходом.

- Возрождение `start0` (19.81, 2.16, 72.20)
- По сценарию → hl_s3 · start0 (`atlas.html#hl_s3/start0`)

Открыть карту (`atlas.html#hl_s2`) · Сценарий (`../../../Content/Levels/Highlands/hl_s2.xml`) · Все области и точки (`hl_s2.tsv`) · Треугольники навигации (`hl_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад на палубе (`atlas.html#hl_s2/spawn_vlad`) | 22.66 | 2.07 | 64.71 | `spawn_vlad` |
| Возрождение на палубе (`atlas.html#hl_s2/start0`) | 19.81 | 2.16 | 72.20 | `start0` |
| Запертая дверь (`atlas.html#hl_s2/poi_locked`) | 23.04 | 2.28 | 62.41 | `poi_locked` |
| Позиция после вступления (`atlas.html#hl_s2/move0`) | 24.53 | 2.16 | 64.93 | `move0` |

## hl_s3 · Мост и каменный круг

Вход в trigger_encounter запускает бой. Для установки exit=1 внутри этой области одновременно должно остаться ноль друидов и ноль древесных духов. Затем trigger_exit открывает переход в hl_s4.

- Возрождение `start0` (-7.24, 0.43, 9.35)
- Возрождение `cp_0` (-26.84, 0.20, -41.83)
- `trigger_exit` (`atlas.html#hl_s3/trigger_exit`) → hl_s4 · start0 (`atlas.html#hl_s4/start0`)

Открыть карту (`atlas.html#hl_s3`) · Сценарий (`../../../Content/Levels/Highlands/hl_s3.xml`) · Все области и точки (`hl_s3.tsv`) · Треугольники навигации (`hl_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#hl_s3/checkpoint_activate`) | -29.48 | 1.23 | -44.01 | `checkpoint_activate` |
| Бой на другом берегу (`atlas.html#hl_s3/trigger_otherside`) | -9.22 | 0.94 | -23.64 | `trigger_otherside` |
| Возрождение в начале сцены (`atlas.html#hl_s3/start0`) | -7.24 | 0.43 | 9.35 | `start0` |
| Возрождение у контрольной точки (`atlas.html#hl_s3/cp_0`) | -26.84 | 0.20 | -41.83 | `cp_0` |
| Вход в бой и область зачистки (`atlas.html#hl_s3/trigger_encounter`) | -36.68 | 1.48 | -75.30 | `trigger_encounter` |
| Древесный дух (`atlas.html#hl_s3/move_treespirit0`) | -21.90 | 0.27 | -77.63 | `move_treespirit0` |
| Друид в каменном круге (`atlas.html#hl_s3/move_druid0`) | -29.96 | 1.01 | -84.68 | `move_druid0` |
| Изгиб тропы за мостом (`atlas.html#hl_s3/NavMesh%20%2322`) | -16.00 | 0.45 | -33.00 | `NavMesh #22` |
| Книга Thunderb (`atlas.html#hl_s3/spawn_item0`) | -28.85 | 0.31 | -73.79 | `spawn_item0` |
| Лось (`atlas.html#hl_s3/poi_moose`) | 5.97 | 0.93 | -64.12 | `poi_moose` |
| Первый бой у моста (`atlas.html#hl_s3/trigger_bridge`) | -2.32 | 0.94 | -13.90 | `trigger_bridge` |
| Переход в hl_s4 после зачистки (`atlas.html#hl_s3/trigger_exit`) | -24.48 | 1.52 | -95.51 | `trigger_exit` |
| Позиция у каменного круга (`atlas.html#hl_s3/enc0`) | -26.79 | 0.38 | -62.41 | `enc0` |
| Появление друидов и духов (`atlas.html#hl_s3/trigger_naturefreaks`) | -21.68 | 0.94 | -45.22 | `trigger_naturefreaks` |
| Рыцарь (`atlas.html#hl_s3/poi_knight`) | -29.14 | 0.91 | -75.57 | `poi_knight` |

## hl_s4 · Руины в нагорье

У руин trigger_encounter запускает три волны. Сценарий проверяет врагов в checkbox_encounter для смены волн. Переход в hl_s5BF зависит от присутствия волшебника в trigger_exit.

- Возрождение `move0` (-4.95, 0.62, 18.57)
- Возрождение `cp_0` (20.28, 0.17, -11.78)
- `trigger_exit` (`atlas.html#hl_s4/trigger_exit`) → hl_s5BF · start0 (`atlas.html#hl_s5bf/start0`)

Открыть карту (`atlas.html#hl_s4`) · Сценарий (`../../../Content/Levels/Highlands/hl_s4.xml`) · Все области и точки (`hl_s4.tsv`) · Треугольники навигации (`hl_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#hl_s4/checkpoint_activate`) | 19.30 | 1.20 | -15.53 | `checkpoint_activate` |
| Возрождение при входе (`atlas.html#hl_s4/move0`) | -4.95 | 0.62 | 18.57 | `move0` |
| Возрождение у контрольной точки (`atlas.html#hl_s4/cp_0`) | 20.28 | 0.17 | -11.78 | `cp_0` |
| Восточная группа (`atlas.html#hl_s4/spawn_east`) | 75.55 | 5.72 | -36.64 | `spawn_east` |
| Западная группа (`atlas.html#hl_s4/spawn_west`) | 19.84 | 1.03 | -6.07 | `spawn_west` |
| Нападение зверолюдей (`atlas.html#hl_s4/trigger_beastassault`) | 10.35 | 2.12 | 7.90 | `trigger_beastassault` |
| Начало боя у руин (`atlas.html#hl_s4/trigger_encounter`) | 50.22 | 5.68 | -21.24 | `trigger_encounter` |
| Начало сцены (`atlas.html#hl_s4/start0`) | -10.45 | 0.62 | 20.18 | `start0` |
| Область проверки волн (`atlas.html#hl_s4/checkbox_encounter`) | 49.56 | 4.40 | -21.08 | `checkbox_encounter` |
| Осмотр руин (`atlas.html#hl_s4/poi_ruins`) | 25.34 | 1.75 | -2.86 | `poi_ruins` |
| Переход в hl_s5BF (`atlas.html#hl_s4/trigger_exit`) | 90.10 | 4.88 | -51.03 | `trigger_exit` |
| Поворот за руинами (`atlas.html#hl_s4/NavMesh%20%2380`) | 68.00 | 4.48 | -34.00 | `NavMesh #80` |
| Подъём к руинам (`atlas.html#hl_s4/NavMesh%20%2360`) | 41.00 | 4.48 | -16.00 | `NavMesh #60` |
| Путевой камень (`atlas.html#hl_s4/poi_waystone`) | -0.48 | 0.94 | 12.41 | `poi_waystone` |

## hl_s5BF · Оборона деревни

Победите вождя и сохраните хотя бы один из пяти домов. Потеря всех домов означает поражение. Если уцелело от одного до четырёх, после диалога save отъезд начнётся автоматически. При пяти уцелевших домах воспользуйтесь повозкой poi_cart после диалога perf или пропуска сцены.

- Возрождение `move0` (27.43, 0.62, -62.03)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#hl_s5bf`) · Сценарий (`../../../Content/Levels/Highlands/hl_s5BF.xml`) · Все области и точки (`hl_s5bf.tsv`) · Треугольники навигации (`hl_s5bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение во время обороны (`atlas.html#hl_s5bf/move0`) | 27.43 | 0.62 | -62.03 | `move0` |
| Второй дом (`atlas.html#hl_s5bf/house01`) | 47.57 | 0.05 | -75.24 | `house01` |
| Направление первой атаки (`atlas.html#hl_s5bf/spawn_raider1`) | -1.80 | 0.73 | -118.45 | `spawn_raider1` |
| Начало обороны деревни (`atlas.html#hl_s5bf/trigger_village`) | 32.66 | 1.20 | -64.76 | `trigger_village` |
| Начало сцены (`atlas.html#hl_s5bf/start0`) | 13.38 | 0.62 | -36.95 | `start0` |
| Первый дом (`atlas.html#hl_s5bf/house00`) | 43.00 | 0.05 | -88.65 | `house00` |
| Повозка для отъезда (`atlas.html#hl_s5bf/poi_cart`) | 30.63 | 0.95 | -63.47 | `poi_cart` |
| Позиция вождя при наступлении (`atlas.html#hl_s5bf/move_chieftain`) | 18.60 | 0.73 | -106.81 | `move_chieftain` |
| Позиция у повозки (`atlas.html#hl_s5bf/cart_0`) | 33.98 | 0.16 | -65.56 | `cart_0` |
| Появление вождя (`atlas.html#hl_s5bf/spawn_chieftain`) | 4.02 | 0.73 | -113.75 | `spawn_chieftain` |
| Пятый дом (`atlas.html#hl_s5bf/house04`) | 16.70 | 0.40 | -63.74 | `house04` |
| Склад (`atlas.html#hl_s5bf/poi_storage`) | 19.13 | 0.99 | -61.95 | `poi_storage` |
| Третий дом (`atlas.html#hl_s5bf/house02`) | 25.00 | 0.05 | -78.15 | `house02` |
| Четвёртый дом (`atlas.html#hl_s5bf/house03`) | 34.72 | 0.05 | -50.35 | `house03` |

## havindr_s1 · Городские ворота и трактир

У trigger_gate запускается открытие ворот. Разговор у трактира требует присутствия одного капитана. Дверь открывается во время разговора или при пропуске сцены. Для перехода в havindr_s2 нужен волшебник в trigger_exit.

- `trigger_exit` (`atlas.html#havindr_s1/trigger_exit`) → havindr_s2 · start0 (`atlas.html#havindr_s2/start0`)

Открыть карту (`atlas.html#havindr_s1`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s1.xml`) · Все области и точки (`havindr_s1.tsv`) · Треугольники навигации (`havindr_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Вход в трактир havindr_s2 (`atlas.html#havindr_s1/trigger_exit`) | 15.28 | 1.95 | -107.09 | `trigger_exit` |
| Капитан у трактира (`atlas.html#havindr_s1/move_captain`) | 28.85 | -0.91 | -99.12 | `move_captain` |
| Книга Tornado (`atlas.html#havindr_s1/spawn_item1`) | -12.95 | -1.19 | -10.05 | `spawn_item1` |
| Лось (`atlas.html#havindr_s1/poi_moose`) | -26.07 | -0.81 | -44.11 | `poi_moose` |
| Начало сцены (`atlas.html#havindr_s1/start0`) | -0.45 | -1.21 | 14.46 | `start0` |
| Открытие городских ворот (`atlas.html#havindr_s1/trigger_gate`) | 6.29 | -0.58 | -41.08 | `trigger_gate` |
| Повозка (`atlas.html#havindr_s1/hv_carriage`) | -1.21 | 0.10 | 7.36 | `hv_carriage` |
| Поворот городской улицы (`atlas.html#havindr_s1/NavMesh%20%2359`) | 12.00 | -1.27 | -67.00 | `NavMesh #59` |
| Подход к воротам (`atlas.html#havindr_s1/NavMesh%20%2313`) | 3.00 | -1.27 | -12.00 | `NavMesh #13` |
| Позиция после вступления (`atlas.html#havindr_s1/move0`) | 3.87 | -1.04 | 4.54 | `move0` |
| Разговор у трактира (`atlas.html#havindr_s1/trigger_inn`) | 23.51 | -0.56 | -92.84 | `trigger_inn` |
| Страж у ворот (`atlas.html#havindr_s1/spawn_guard_gate0`) | -0.34 | -0.94 | -42.57 | `spawn_guard_gate0` |
| Ступени трактира (`atlas.html#havindr_s1/inn0`) | 25.71 | -0.91 | -96.84 | `inn0` |
| Участок за воротами (`atlas.html#havindr_s1/trigger_snow`) | 8.35 | -0.53 | -52.78 | `trigger_snow` |

## havindr_s2 · Трактир

После вступительной сцены выход в havindr_s3 открывается при входе волшебника в trigger_exit. Шкаф и пробоины служат дополнительными ориентирами.

- `trigger_exit` (`atlas.html#havindr_s2/trigger_exit`) → havindr_s3 · start0 (`atlas.html#havindr_s3/start0`)

Открыть карту (`atlas.html#havindr_s2`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s2.xml`) · Все области и точки (`havindr_s2.tsv`) · Треугольники навигации (`havindr_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Вторая пробоина (`atlas.html#havindr_s2/poi_hole2`) | -1.08 | 0.63 | 5.33 | `poi_hole2` |
| Метка за выходом (`atlas.html#havindr_s2/exit`) | -12.07 | 0.49 | -0.88 | `exit` |
| Начало сцены (`atlas.html#havindr_s2/start0`) | -6.46 | 0.49 | 9.43 | `start0` |
| Первая пробоина (`atlas.html#havindr_s2/poi_hole1`) | 1.47 | 0.63 | 6.96 | `poi_hole1` |
| Переход в havindr_s3 (`atlas.html#havindr_s2/trigger_exit`) | -11.67 | 1.04 | 2.86 | `trigger_exit` |
| Шкаф (`atlas.html#havindr_s2/poi_closet`) | -6.12 | 1.30 | 4.41 | `poi_closet` |

## havindr_s3 · Мост и рынок

Для встречи с Владом нужно исчерпать три подкрепления у моста и очистить checkbox_bridge. Для выхода обязательна победа на рынке. После трёх волн, включая сцену с колдуном, в checkbox_encounter не должно остаться врагов фракции evil. Тогда encounter_finished=1 разрешит переход в havindr_s4.

- Возрождение `start0` (47.77, 1.41, -138.23)
- Возрождение `enc0` (156.55, -0.18, -161.23)
- `trigger_exit` (`atlas.html#havindr_s3/trigger_exit`) → havindr_s4 · start0 (`atlas.html#havindr_s4/start0`)

Открыть карту (`atlas.html#havindr_s3`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s3.xml`) · Все области и точки (`havindr_s3.tsv`) · Треугольники навигации (`havindr_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение в начале сцены (`atlas.html#havindr_s3/start0`) | 47.77 | 1.41 | -138.23 | `start0` |
| Возрождение на рынке (`atlas.html#havindr_s3/enc0`) | 156.55 | -0.18 | -161.23 | `enc0` |
| Встреча с Владом (`atlas.html#havindr_s3/trigger_vlad`) | 110.84 | -0.49 | -158.79 | `trigger_vlad` |
| Выход с рынка (`atlas.html#havindr_s3/NavMesh%20%236`) | 190.00 | -0.57 | -170.00 | `NavMesh #6` |
| Колдун на рынке (`atlas.html#havindr_s3/move_warlock`) | 180.44 | -0.98 | -166.52 | `move_warlock` |
| Начало боя на мосту (`atlas.html#havindr_s3/trigger_bridgeencounter`) | 94.62 | -0.49 | -153.90 | `trigger_bridgeencounter` |
| Начало боя на рынке (`atlas.html#havindr_s3/trigger_encounter`) | 150.24 | -0.52 | -159.85 | `trigger_encounter` |
| Область зачистки на рынке (`atlas.html#havindr_s3/checkbox_encounter`) | 166.74 | -0.49 | -157.75 | `checkbox_encounter` |
| Область подкреплений на мосту (`atlas.html#havindr_s3/checkbox_bridge`) | 105.77 | -0.95 | -157.61 | `checkbox_bridge` |
| Переход в havindr_s4 после рыночного боя (`atlas.html#havindr_s3/trigger_exit`) | 201.98 | 1.23 | -169.69 | `trigger_exit` |
| Поворот за мостом (`atlas.html#havindr_s3/NavMesh%20%2362`) | 121.00 | -0.57 | -156.00 | `NavMesh #62` |
| Появление адмирала (`atlas.html#havindr_s3/trigger_admiral`) | 137.26 | -1.00 | -161.56 | `trigger_admiral` |
| Секретная область (`atlas.html#havindr_s3/trigger_secretarea0`) | 127.83 | 3.42 | -189.58 | `trigger_secretarea0` |
| Улица перед мостом (`atlas.html#havindr_s3/checkbox_prebridge`) | 68.18 | -0.13 | -139.19 | `checkbox_prebridge` |
| Улица у горожан (`atlas.html#havindr_s3/NavMesh%20%2389`) | 75.00 | -0.70 | -144.00 | `NavMesh #89` |
| Фарфор (`atlas.html#havindr_s3/poi_porcelain1`) | 148.43 | -0.12 | -178.68 | `poi_porcelain1` |

## havindr_s4 · Улицы под обстрелом

В trigger_kill действует повторяющийся overKill для всех существ. Дом у trigger_house ведёт в havindr_s5, откуда группа вернётся в точки back. Основной выход trigger_exit ведёт в havindr_s6 без проверки посещения дома.

- Возрождение `move0` (-31.83, 0.31, 0.78)
- `trigger_house` (`atlas.html#havindr_s4/trigger_house`) → havindr_s5 · start0 (`atlas.html#havindr_s5/start0`)
- `trigger_exit` (`atlas.html#havindr_s4/trigger_exit`) → havindr_s6 · start0 (`atlas.html#havindr_s6/start0`)

Открыть карту (`atlas.html#havindr_s4`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s4.xml`) · Все области и точки (`havindr_s4.tsv`) · Треугольники навигации (`havindr_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение из дома (`atlas.html#havindr_s4/back0`) | 68.03 | 0.50 | -13.40 | `back0` |
| Возрождение после вступления (`atlas.html#havindr_s4/move0`) | -31.83 | 0.31 | 0.78 | `move0` |
| Восточная группа противников (`atlas.html#havindr_s4/checkbox_east`) | 13.57 | -0.09 | -10.76 | `checkbox_east` |
| Западная группа противников (`atlas.html#havindr_s4/checkbox_west`) | -11.34 | 0.00 | -8.47 | `checkbox_west` |
| Начало сцены (`atlas.html#havindr_s4/start0`) | -37.69 | 0.31 | 1.32 | `start0` |
| Опасность, смертельная область (`atlas.html#havindr_s4/trigger_kill`) | 1.36 | 1.54 | -11.96 | `trigger_kill` |
| Основной переход в havindr_s6 (`atlas.html#havindr_s4/trigger_exit`) | 83.36 | 1.54 | -6.58 | `trigger_exit` |
| Ответвление в дом havindr_s5 (`atlas.html#havindr_s4/trigger_house`) | 45.73 | 1.54 | -10.38 | `trigger_house` |
| Поворот за машиной (`atlas.html#havindr_s4/NavMesh%20%2351`) | 26.00 | 0.40 | 2.00 | `NavMesh #51` |
| Поворот перед машиной (`atlas.html#havindr_s4/NavMesh%20%2376`) | -10.00 | 0.40 | 1.00 | `NavMesh #76` |
| Появление боевой машины (`atlas.html#havindr_s4/trigger_grinder`) | -10.72 | 1.54 | -2.22 | `trigger_grinder` |
| Солдат зовёт на помощь (`atlas.html#havindr_s4/trigger_soldier`) | 40.07 | 1.54 | 1.26 | `trigger_soldier` |
| Улица возле дома (`atlas.html#havindr_s4/NavMesh%20%2366`) | 52.00 | 0.40 | -6.00 | `NavMesh #66` |

## havindr_s5 · Дом на городской улице

Боковая сцена. Появление воина и орков запускается у разных дверей. Вход в trigger_exit переносит группу обратно в havindr_s4, к точкам back по другую сторону дома.

- `trigger_exit` (`atlas.html#havindr_s5/trigger_exit`) → havindr_s4 · back0 (`atlas.html#havindr_s4/back0`)

Открыть карту (`atlas.html#havindr_s5`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s5.xml`) · Все области и точки (`havindr_s5.tsv`) · Треугольники навигации (`havindr_s5-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение в havindr_s4 (`atlas.html#havindr_s5/trigger_exit`) | 22.98 | 1.54 | 5.31 | `trigger_exit` |
| Воин у двойных дверей (`atlas.html#havindr_s5/trigger_warrior`) | -9.09 | 1.54 | -0.19 | `trigger_warrior` |
| Книга Conflagration (`atlas.html#havindr_s5/spawn_item0`) | -1.55 | 0.97 | 0.00 | `spawn_item0` |
| Начало сцены (`atlas.html#havindr_s5/start0`) | -17.00 | 0.52 | 13.92 | `start0` |
| Подкрепление у последней двери (`atlas.html#havindr_s5/trigger_lastdoor`) | 7.50 | 1.54 | -0.24 | `trigger_lastdoor` |
| Позиция в доме (`atlas.html#havindr_s5/move0`) | -19.05 | 0.52 | 9.18 | `move0` |
| Появление воина (`atlas.html#havindr_s5/spawn_warrior`) | -5.72 | 0.39 | -13.07 | `spawn_warrior` |

## havindr_s6 · Оборона ворот королевского зала

У trigger_encounter начинается оборона. Событие Encounter ends вызывается окончанием таймера на 180 секунд или уроном по любому из шести ящиков explosive0–5. Через пять секунд после этого события устанавливается gates_open=1. Для перехода в havindr_s7BF нужен волшебник в trigger_hall.

- Возрождение `move0` (40.63, -0.00, -37.31)
- Возрождение `cp_0` (98.00, -1.07, -105.83)
- `trigger_hall` (`atlas.html#havindr_s6/trigger_hall`) → havindr_s7BF · start0 (`atlas.html#havindr_s7bf/start0`)

Открыть карту (`atlas.html#havindr_s6`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s6.xml`) · Все области и точки (`havindr_s6.tsv`) · Треугольники навигации (`havindr_s6-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#havindr_s6/checkpoint_activate`) | 94.76 | -0.05 | -106.48 | `checkpoint_activate` |
| Бой перед воротами (`atlas.html#havindr_s6/trigger_pregates`) | 88.95 | 0.17 | -87.16 | `trigger_pregates` |
| Возрождение при входе (`atlas.html#havindr_s6/move0`) | 40.63 | -0.00 | -37.31 | `move0` |
| Возрождение у контрольной точки (`atlas.html#havindr_s6/cp_0`) | 98.00 | -1.07 | -105.83 | `cp_0` |
| Вторая группа орков (`atlas.html#havindr_s6/trigger_orcs2`) | 72.33 | -0.18 | -74.00 | `trigger_orcs2` |
| Дорога к площади (`atlas.html#havindr_s6/NavMesh%20%23145`) | 68.00 | -0.40 | -61.00 | `NavMesh #145` |
| Начало обороны ворот (`atlas.html#havindr_s6/trigger_encounter`) | 111.48 | 0.45 | -100.86 | `trigger_encounter` |
| Начало сцены (`atlas.html#havindr_s6/start0`) | 35.45 | -0.28 | -32.96 | `start0` |
| Область боя на площади (`atlas.html#havindr_s6/checkbox_encounter`) | 138.99 | -0.87 | -114.31 | `checkbox_encounter` |
| Область зачистки перед воротами (`atlas.html#havindr_s6/checkbox_pregates`) | 92.54 | 0.00 | -89.76 | `checkbox_pregates` |
| Первая атака (`atlas.html#havindr_s6/trigger_goblins`) | 48.53 | 0.17 | -40.45 | `trigger_goblins` |
| Переход в havindr_s7BF после взрыва (`atlas.html#havindr_s6/trigger_hall`) | 111.40 | 1.17 | -136.39 | `trigger_hall` |
| Поворот между домами (`atlas.html#havindr_s6/NavMesh%20%23159`) | 59.00 | -0.40 | -51.00 | `NavMesh #159` |
| Позиция у ворот (`atlas.html#havindr_s6/enc0`) | 110.31 | -0.70 | -117.12 | `enc0` |
| Проход у взрывчатки (`atlas.html#havindr_s6/NavMesh%20%236`) | 112.00 | 0.34 | -125.00 | `NavMesh #6` |
| Третья группа орков (`atlas.html#havindr_s6/trigger_orcs3`) | 75.44 | -0.27 | -77.53 | `trigger_orcs3` |
| Ящики со взрывчаткой у ворот (`atlas.html#havindr_s6/explosive_crate0`) | 114.47 | 0.17 | -133.58 | `explosive_crate0` |

## havindr_s7BF · Машина в королевском зале

После двух вступительных диалогов бой активируется автоматически. Разрушение машины запускает следующую стадию. Событие gunther_dead начинает три реплики о спасении короля. Глава завершается после kingsaved2.

- Возрождение `move0` (-17.31, -0.40, -45.27)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#havindr_s7bf`) · Сценарий (`../../../Content/Levels/Havindr/havindr_s7BF.xml`) · Все области и точки (`havindr_s7bf.tsv`) · Треугольники навигации (`havindr_s7bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение в зале (`atlas.html#havindr_s7bf/move0`) | -17.31 | -0.40 | -45.27 | `move0` |
| Капитан (`atlas.html#havindr_s7bf/move_captain0`) | -16.44 | -0.69 | -44.72 | `move_captain0` |
| Король (`atlas.html#havindr_s7bf/spawn_king`) | -18.88 | -0.87 | -52.22 | `spawn_king` |
| Машина и начало боя (`atlas.html#havindr_s7bf/spawn_themachine`) | -28.13 | -1.13 | -48.00 | `spawn_themachine` |
| Начало сцены (`atlas.html#havindr_s7bf/start0`) | -14.32 | -0.49 | -37.75 | `start0` |
| Область движения подкреплений (`atlas.html#havindr_s7bf/trigger_orc`) | -15.27 | 0.30 | -50.70 | `trigger_orc` |
| Перемещение колдуна (`atlas.html#havindr_s7bf/teleport_warlock`) | -20.07 | 0.54 | -55.70 | `teleport_warlock` |
| Позиция колдуна (`atlas.html#havindr_s7bf/move_warlock0`) | -21.67 | 0.10 | -59.83 | `move_warlock0` |

## bf_s1 · Передовая и поле боя

От лагеря к Владу, затем мимо отряда и контрольной точки к северной оконечности поля боя. Уход с поля зависит от входа в trigger_exit. Разговор с Владом и счётчики боёв отдельно в условии перехода не проверяются. Западнее первой схватки лежит книга Timewarp.

- Возрождение `cp_0` (116.55, -0.99, -146.36)
- `trigger_exit` (`atlas.html#bf_s1/trigger_exit`) → bf_s2 · start0 (`atlas.html#bf_s2/start0`)

Открыть карту (`atlas.html#bf_s1`) · Сценарий (`../../../Content/Levels/Battlefield/bf_s1.xml`) · Все области и точки (`bf_s1.tsv`) · Треугольники навигации (`bf_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#bf_s1/checkpoint_activate`) | 115.72 | -0.21 | -149.31 | `checkpoint_activate` |
| Возрождение первого игрока (`atlas.html#bf_s1/cp_0`) | 116.55 | -0.99 | -146.36 | `cp_0` |
| Встреча с Владом (`atlas.html#bf_s1/trigger_vlad`) | 97.02 | -0.69 | -89.85 | `trigger_vlad` |
| Выход в сторону фермы (`atlas.html#bf_s1/trigger_exit`) | 138.74 | 0.79 | -273.55 | `trigger_exit` |
| Дальний край поля (`atlas.html#bf_s1/trigger_northest`) | 141.97 | -1.61 | -232.77 | `trigger_northest` |
| Дорога к выходу (`atlas.html#bf_s1/NavMesh%20%23163`) | 137.00 | -0.18 | -264.00 | `NavMesh #163` |
| Западный фланг (`atlas.html#bf_s1/trigger_west`) | 109.66 | 0.23 | -139.67 | `trigger_west` |
| Засада после узкого участка (`atlas.html#bf_s1/trigger_commandos_checkpoint`) | 132.52 | 0.16 | -221.61 | `trigger_commandos_checkpoint` |
| Зона последнего отряда (`atlas.html#bf_s1/checkbox_northest`) | 132.73 | -0.44 | -255.96 | `checkbox_northest` |
| Изгиб перед первой линией боя (`atlas.html#bf_s1/NavMesh%20%2360`) | 116.00 | -0.20 | -137.00 | `NavMesh #60` |
| Катапульты у лагеря (`atlas.html#bf_s1/trigger_catapults`) | 97.72 | -0.69 | -70.21 | `trigger_catapults` |
| Книга Timewarp (`atlas.html#bf_s1/spawn_item1`) | 87.20 | -0.76 | -145.05 | `spawn_item1` |
| Начало сцены (`atlas.html#bf_s1/start0`) | 50.41 | 1.34 | -37.29 | `start0` |
| Отряд на дороге (`atlas.html#bf_s1/trigger_platoon`) | 111.04 | 0.99 | -116.66 | `trigger_platoon` |
| Первая линия боя (`atlas.html#bf_s1/trigger_first`) | 125.76 | -0.24 | -148.73 | `trigger_first` |
| Поворот от палаток к лагерю (`atlas.html#bf_s1/NavMesh%20%2316`) | 78.00 | 1.48 | -53.00 | `NavMesh #16` |
| Северное поле боя (`atlas.html#bf_s1/trigger_north`) | 137.18 | 0.27 | -182.17 | `trigger_north` |
| Узкий участок на север (`atlas.html#bf_s1/NavMesh%20%23120`) | 136.00 | -0.24 | -209.00 | `NavMesh #120` |

## bf_s2 · Дозор, ферма и берег

Первый ориентир за дозорными — ферма. Дальше дорога смещается к востоку, к контрольной точке и берегу. Сражение начинается в trigger_encounter. Для выхода к укреплениям сценарий проверяет присутствие игрока в trigger_exit.

- Возрождение `move0` (-20.98, 0.94, 95.86)
- Возрождение `cp_0` (46.03, -0.90, -42.95)
- `trigger_exit` (`atlas.html#bf_s2/trigger_exit`) → bf_s3 · start0 (`atlas.html#bf_s3/start0`)

Открыть карту (`atlas.html#bf_s2`) · Сценарий (`../../../Content/Levels/Battlefield/bf_s2.xml`) · Все области и точки (`bf_s2.tsv`) · Треугольники навигации (`bf_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#bf_s2/checkpoint_activate`) | 48.09 | 0.08 | -46.23 | `checkpoint_activate` |
| Бой на ферме (`atlas.html#bf_s2/trigger_farmenc`) | 11.06 | 0.36 | 36.09 | `trigger_farmenc` |
| Возрождение первого игрока (`atlas.html#bf_s2/move0`) | -20.98 | 0.94 | 95.86 | `move0` |
| Возрождение первого игрока (`atlas.html#bf_s2/cp_0`) | 46.03 | -0.90 | -42.95 | `cp_0` |
| Вход на арену у берега (`atlas.html#bf_s2/trigger_encounter`) | 47.73 | -0.27 | -68.92 | `trigger_encounter` |
| Выход к укреплениям (`atlas.html#bf_s2/trigger_exit`) | 66.27 | 1.00 | -188.63 | `trigger_exit` |
| Граница арены (`atlas.html#bf_s2/checkbox_encounter`) | 56.95 | -1.37 | -86.01 | `checkbox_encounter` |
| Дозорные (`atlas.html#bf_s2/trigger_lookouts`) | -11.03 | 0.08 | 76.88 | `trigger_lookouts` |
| За фермой (`atlas.html#bf_s2/trigger_postfarm`) | 19.02 | -0.21 | 15.14 | `trigger_postfarm` |
| Засада у поля (`atlas.html#bf_s2/trigger_grinder`) | 29.82 | 0.26 | -29.90 | `trigger_grinder` |
| Изгиб у дозорных (`atlas.html#bf_s2/NavMesh%20%23177`) | -3.00 | -0.48 | 63.00 | `NavMesh #177` |
| Лось (`atlas.html#bf_s2/poi_moose`) | 23.47 | -0.73 | -33.83 | `poi_moose` |
| Начало сцены (`atlas.html#bf_s2/start0`) | -22.43 | 0.94 | 102.36 | `start0` |
| Поворот на восток у поля (`atlas.html#bf_s2/NavMesh%20%2345`) | 24.00 | -0.39 | -8.00 | `NavMesh #45` |
| Подход к берегу (`atlas.html#bf_s2/trigger_shore`) | 45.00 | 0.26 | -58.86 | `trigger_shore` |
| Подход к ферме (`atlas.html#bf_s2/trigger_farm`) | 6.91 | 0.36 | 43.52 | `trigger_farm` |
| Последний отряд (`atlas.html#bf_s2/trigger_last`) | 65.67 | 1.18 | -111.38 | `trigger_last` |
| Прямой участок перед выходом (`atlas.html#bf_s2/NavMesh%20%23205`) | 69.00 | -0.20 | -172.00 | `NavMesh #205` |
| Северная часть дороги (`atlas.html#bf_s2/NavMesh%20%2312`) | 66.00 | -0.49 | -136.00 | `NavMesh #12` |

## bf_s3 · Два моста и ворота крепости

У входа включите первый мост. Второй рычаг на западе опускает основной мост и вызывает подкрепление. У восточной стены есть рычаг малых ворот. Главный рычаг poi_gatecontrol открывает крепость и вызывает защитников. После их появления нужен last_spawns=1, ни одного врага evil в checkbox_end и волшебник в checkbox_gate. После разговора с королём отряд движется сам. Область trigger_exit здесь не запускает переход.

- Возрождение `move0` (-0.98, 1.26, 10.90)
- Возрождение `cp_0` (15.77, 1.00, -96.37)
- По сценарию → bf_s4BF · start0 (`atlas.html#bf_s4bf/start0`)

Открыть карту (`atlas.html#bf_s3`) · Сценарий (`../../../Content/Levels/Battlefield/bf_s3.xml`) · Все области и точки (`bf_s3.tsv`) · Треугольники навигации (`bf_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#bf_s3/checkpoint_activate`) | 13.95 | 2.03 | -99.80 | `checkpoint_activate` |
| Бой у опущенного моста (`atlas.html#bf_s3/trigger_squad`) | -1.11 | 2.67 | -71.76 | `trigger_squad` |
| Возрождение первого игрока (`atlas.html#bf_s3/move0`) | -0.98 | 1.26 | 10.90 | `move0` |
| Возрождение первого игрока (`atlas.html#bf_s3/cp_0`) | 15.77 | 1.00 | -96.37 | `cp_0` |
| Ворота крепости (`atlas.html#bf_s3/bf_s3_misc_bf_stronghold_gate`) | 25.25 | 3.13 | -149.99 | `bf_s3_misc_bf_stronghold_gate` |
| Встать здесь после боя (`atlas.html#bf_s3/checkbox_gate`) | 28.62 | 2.22 | -139.80 | `checkbox_gate` |
| Вторая клетка троллей (`atlas.html#bf_s3/trigger_cage2`) | 37.72 | 2.67 | -143.29 | `trigger_cage2` |
| Выход подкрепления (`atlas.html#bf_s3/spawn_gate0`) | 22.39 | 1.98 | -164.36 | `spawn_gate0` |
| Главный рычаг крепости (`atlas.html#bf_s3/poi_gatecontrol`) | 50.59 | 3.98 | -105.35 | `poi_gatecontrol` |
| Группа защитников моста (`atlas.html#bf_s3/checkbox_squad`) | 14.95 | 2.67 | -86.16 | `checkbox_squad` |
| Западный подход к рычагу (`atlas.html#bf_s3/NavMesh%20%23241`) | -29.00 | -2.08 | -34.00 | `NavMesh #241` |
| Малые ворота (`atlas.html#bf_s3/bf_s3_misc_bf_woodgate`) | 49.25 | -1.38 | -84.73 | `bf_s3_misc_bf_woodgate` |
| Начало сцены (`atlas.html#bf_s3/start0`) | -0.76 | 1.26 | 17.57 | `start0` |
| Область зачистки у крепости (`atlas.html#bf_s3/checkbox_end`) | 24.92 | 2.25 | -129.50 | `checkbox_end` |
| Первая клетка троллей (`atlas.html#bf_s3/trigger_cage1`) | 13.38 | 2.67 | -135.12 | `trigger_cage1` |
| Поворот к восточной стене (`atlas.html#bf_s3/NavMesh%20%233`) | 37.00 | 1.39 | -95.00 | `NavMesh #3` |
| Подход к клеткам (`atlas.html#bf_s3/trigger_cages`) | 25.52 | 2.84 | -129.48 | `trigger_cages` |
| Подход к клеткам (`atlas.html#bf_s3/NavMesh%20%2363`) | 28.00 | 1.39 | -119.00 | `NavMesh #63` |
| Разворот перед основным мостом (`atlas.html#bf_s3/NavMesh%20%23120`) | -19.00 | 1.40 | -68.00 | `NavMesh #120` |
| Рычаг малых ворот (`atlas.html#bf_s3/poi_smallgatecontrol`) | 43.73 | 1.07 | -90.09 | `poi_smallgatecontrol` |
| Рычаг основного моста (`atlas.html#bf_s3/poi_bridgecontrol1`) | -37.93 | 4.58 | -51.93 | `poi_bridgecontrol1` |
| Рычаг первого моста (`atlas.html#bf_s3/poi_bridgecontrol0`) | -4.11 | 1.84 | 6.08 | `poi_bridgecontrol0` |

## bf_s4BF · Тронный зал военачальника

После вступления бой запускается автоматически. Победите военачальника и подойдите к трону в trigger_vlad. Если к концу его речи вы уже у трона, диалог Влада начинается сразу. Завершение главы следует за диалогом vlad_kahn.

- Возрождение `move0` (3.99, 1.00, -28.46)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#bf_s4bf`) · Сценарий (`../../../Content/Levels/Battlefield/bf_s4BF.xml`) · Все области и точки (`bf_s4bf.tsv`) · Треугольники навигации (`bf_s4bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Военачальник у трона (`atlas.html#bf_s4bf/boss_spawn`) | 0.10 | 1.11 | -37.50 | `boss_spawn` |
| Возрождение первого игрока (`atlas.html#bf_s4bf/move0`) | 3.99 | 1.00 | -28.46 | `move0` |
| Встреча с Владом после победы (`atlas.html#bf_s4bf/trigger_vlad`) | 0.09 | 1.75 | -37.94 | `trigger_vlad` |
| Начало сцены (`atlas.html#bf_s4bf/start0`) | 2.66 | 1.00 | -8.50 | `start0` |
| Начало тронного зала (`atlas.html#bf_s4bf/cameralock_boss`) | 0.25 | 2.00 | -8.03 | `cameralock_boss` |

## ew_s1 · Снежный подъём к краю мира

Тропа от старта уходит к западу в сторону демонов. В верхней части она резко поворачивает на восток к Владу. Для перехода на острова нужен вход в trigger_exit. Книга Blizzard лежит восточнее первой развилки.

- `trigger_exit` (`atlas.html#ew_s1/trigger_exit`) → ew_s2 · start0 (`atlas.html#ew_s2/start0`)

Открыть карту (`atlas.html#ew_s1`) · Сценарий (`../../../Content/Levels/EndofWorld/ew_s1.xml`) · Все области и точки (`ew_s1.tsv`) · Треугольники навигации (`ew_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад у подъёма (`atlas.html#ew_s1/spawn_vlad`) | 15.89 | 18.02 | 113.50 | `spawn_vlad` |
| Вход на тропу (`atlas.html#ew_s1/trigger_start`) | -20.33 | 3.02 | 247.95 | `trigger_start` |
| Демоны на западном участке (`atlas.html#ew_s1/trigger_daemon`) | -35.97 | 1.89 | 186.34 | `trigger_daemon` |
| Западная оконечность тропы (`atlas.html#ew_s1/NavMesh%20%2334`) | -43.00 | 1.05 | 190.00 | `NavMesh #34` |
| Изгиб подъёма на восток (`atlas.html#ew_s1/NavMesh%20%2313`) | -35.00 | 5.67 | 135.50 | `NavMesh #13` |
| Книга Blizzard (`atlas.html#ew_s1/spawn_item0`) | -3.71 | 0.67 | 243.14 | `spawn_item0` |
| Начало сцены (`atlas.html#ew_s1/start0`) | -11.40 | 0.64 | 285.13 | `start0` |
| Переход к островам (`atlas.html#ew_s1/trigger_exit`) | 16.87 | 18.86 | 108.88 | `trigger_exit` |
| Поворот на запад (`atlas.html#ew_s1/NavMesh%20%2349`) | -25.00 | 0.83 | 240.00 | `NavMesh #49` |
| Подход к Владу (`atlas.html#ew_s1/NavMesh%20%236`) | -9.00 | 13.27 | 121.00 | `NavMesh #6` |
| Разговор с Владом (`atlas.html#ew_s1/trigger_vlad`) | 7.92 | 14.65 | 120.84 | `trigger_vlad` |

## ew_s2 · Движущиеся острова и руины

У островов 0, 3 и 4 один волшебник должен быть в trigger_isleN, а в соответствующей зоне checkbox_isleN не должно остаться волшебников. На лестнице trigger_ruinstairs запускает острова 1 и 2. За первой контрольной точкой дорога отклоняется к востоку, затем возвращается к западу. Область trigger_finished прекращает последние подкрепления. Для перехода нужен trigger_exit.

- Возрождение `cp0_0` (-36.41, 21.38, -258.95)
- Возрождение `cp1_0` (-47.17, 26.01, -367.09)
- `trigger_exit` (`atlas.html#ew_s2/trigger_exit`) → ew_s3 · start0 (`atlas.html#ew_s3/start0`)

Открыть карту (`atlas.html#ew_s2`) · Сценарий (`../../../Content/Levels/EndofWorld/ew_s2.xml`) · Все области и точки (`ew_s2.tsv`) · Треугольники навигации (`ew_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение у острова 4 (`atlas.html#ew_s2/cp1_0`) | -47.17 | 26.01 | -367.09 | `cp1_0` |
| Возрождение у руин (`atlas.html#ew_s2/cp0_0`) | -36.41 | 21.38 | -258.95 | `cp0_0` |
| Восточная площадка острова 3 (`atlas.html#ew_s2/NavMesh%20%23192`) | 5.50 | 23.89 | -282.00 | `NavMesh #192` |
| Вторая контрольная точка (`atlas.html#ew_s2/checkpoint_activate1`) | -49.60 | 26.78 | -368.76 | `checkpoint_activate1` |
| Дальний край острова 2 (`atlas.html#ew_s2/trigger_isle2`) | -29.96 | 16.83 | -199.15 | `trigger_isle2` |
| Демон у первой контрольной точки (`atlas.html#ew_s2/trigger_lord`) | -17.51 | 24.51 | -263.87 | `trigger_lord` |
| Западная площадка перед боем (`atlas.html#ew_s2/NavMesh%20%23150`) | -43.00 | 21.93 | -239.00 | `NavMesh #150` |
| Западный поворот к выходу (`atlas.html#ew_s2/NavMesh%20%23283`) | -79.00 | 24.62 | -476.00 | `NavMesh #283` |
| Запуск движения первого острова (`atlas.html#ew_s2/trigger_isle0`) | -11.67 | 1.05 | -98.36 | `trigger_isle0` |
| Запуск острова 3 (`atlas.html#ew_s2/trigger_isle3`) | 20.08 | 23.40 | -298.53 | `trigger_isle3` |
| Запуск острова 4 (`atlas.html#ew_s2/trigger_isle4`) | -55.00 | 28.40 | -410.79 | `trigger_isle4` |
| Запуск островов 1 и 2 (`atlas.html#ew_s2/trigger_ruinstairs`) | -18.18 | 16.83 | -176.53 | `trigger_ruinstairs` |
| Лось (`atlas.html#ew_s2/poi_moose`) | -69.34 | 26.20 | -358.98 | `poi_moose` |
| Младшие демоны (`atlas.html#ew_s2/trigger_lessers`) | -6.38 | 5.01 | -24.52 | `trigger_lessers` |
| Начало последних волн (`atlas.html#ew_s2/trigger_last`) | -56.03 | 27.48 | -445.30 | `trigger_last` |
| Начало сцены (`atlas.html#ew_s2/start0`) | -6.60 | 0.16 | -0.73 | `start0` |
| Освободить перед движением острова 0 (`atlas.html#ew_s2/checkbox_isle0`) | 5.40 | 2.87 | -66.09 | `checkbox_isle0` |
| Освободить перед движением острова 3 (`atlas.html#ew_s2/checkbox_isle3`) | -7.59 | 23.60 | -273.80 | `checkbox_isle3` |
| Освободить перед движением острова 4 (`atlas.html#ew_s2/checkbox_isle4`) | -46.06 | 28.40 | -384.88 | `checkbox_isle4` |
| Остановка подкреплений (`atlas.html#ew_s2/trigger_finished`) | -93.42 | 26.18 | -505.86 | `trigger_finished` |
| Первая контрольная точка (`atlas.html#ew_s2/checkpoint_activate0`) | -39.42 | 22.41 | -261.40 | `checkpoint_activate0` |
| Первые руины (`atlas.html#ew_s2/trigger_first_ruins`) | -37.89 | 12.41 | -113.22 | `trigger_first_ruins` |
| Переход к Гримниру (`atlas.html#ew_s2/trigger_exit`) | -88.81 | 31.70 | -525.35 | `trigger_exit` |
| Поворот у руин (`atlas.html#ew_s2/NavMesh%20%2399`) | -33.00 | 9.08 | -131.00 | `NavMesh #99` |
| Подход к лестнице (`atlas.html#ew_s2/trigger_pre_ruinstairs`) | -37.00 | 12.77 | -136.46 | `trigger_pre_ruinstairs` |
| Подход к средней площадке (`atlas.html#ew_s2/trigger_island2`) | -45.85 | 23.30 | -213.61 | `trigger_island2` |
| Подъём за второй точкой (`atlas.html#ew_s2/NavMesh%20%23200`) | -48.00 | 26.28 | -382.00 | `NavMesh #200` |
| Средняя площадка (`atlas.html#ew_s2/trigger_middle`) | -52.82 | 24.42 | -232.53 | `trigger_middle` |

## ew_s3 · Влад у залива

После встречи с Владом двигайтесь за залив. Область trigger_exit начинает разговор Гримнира. После диалога или его пропуска сценарий переносит отряд на первую арену ew_s4.

- По сценарию → ew_s4 · starta0 (`atlas.html#ew_s4/starta0`)

Открыть карту (`atlas.html#ew_s3`) · Сценарий (`../../../Content/Levels/EndofWorld/ew_s3.xml`) · Все области и точки (`ew_s3.tsv`) · Треугольники навигации (`ew_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Встреча перед заливом (`atlas.html#ew_s3/trigger_vlad`) | -36.01 | 0.45 | -87.58 | `trigger_vlad` |
| Дальний конец залива (`atlas.html#ew_s3/trigger_finish`) | -43.62 | -5.98 | -128.66 | `trigger_finish` |
| Диалог Гримнира и переход (`atlas.html#ew_s3/trigger_exit`) | -43.62 | -5.98 | -138.84 | `trigger_exit` |
| Край залива (`atlas.html#ew_s3/trigger_bay`) | -36.01 | 0.45 | -93.37 | `trigger_bay` |
| Начало сцены (`atlas.html#ew_s3/start0`) | -77.45 | -12.19 | -35.97 | `start0` |
| Позиция Влада (`atlas.html#ew_s3/move_vlad0`) | -37.03 | 0.50 | -88.88 | `move_vlad0` |
| Позиция Гримнира (`atlas.html#ew_s3/grimnir`) | -40.59 | -0.87 | -157.76 | `grimnir` |

## ew_s4 · Шесть площадок Гримнира

Возрождение на первой площадке A. Точки от A до F обозначают отдельные площадки игрока и Гримнира. Смена сцены связана со здоровьем босса. Искать проход между площадками не требуется.

- Возрождение `starta0` (196.56, 0.84, 4.47)
- По сценарию → ew_s5 · endspawn0 (`atlas.html#ew_s5/endspawn0`)

Открыть карту (`atlas.html#ew_s4`) · Сценарий (`../../../Content/Levels/EndofWorld/ew_s4.xml`) · Все области и точки (`ew_s4.tsv`) · Треугольники навигации (`ew_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Площадка A · Гримнир (`atlas.html#ew_s4/grimnira`) | 195.14 | 3.64 | -11.76 | `grimnira` |
| Площадка A · волшебник (`atlas.html#ew_s4/starta0`) | 196.56 | 0.84 | 4.47 | `starta0` |
| Площадка B · Гримнир (`atlas.html#ew_s4/grimnirb`) | 132.93 | 3.34 | -10.10 | `grimnirb` |
| Площадка B · волшебник (`atlas.html#ew_s4/startb0`) | 133.41 | 1.33 | 0.33 | `startb0` |
| Площадка C · Гримнир (`atlas.html#ew_s4/grimnirc`) | 83.55 | 2.98 | -14.13 | `grimnirc` |
| Площадка C · волшебник (`atlas.html#ew_s4/startc0`) | 82.36 | 1.33 | 2.16 | `startc0` |
| Площадка D · Гримнир (`atlas.html#ew_s4/grimnird`) | 24.09 | 4.01 | -15.90 | `grimnird` |
| Площадка D · волшебник (`atlas.html#ew_s4/startd0`) | 22.65 | 1.33 | 8.90 | `startd0` |
| Площадка E · Гримнир (`atlas.html#ew_s4/grimnire`) | -32.94 | 3.99 | -11.99 | `grimnire` |
| Площадка E · волшебник (`atlas.html#ew_s4/starte0`) | -35.09 | 1.33 | -8.44 | `starte0` |
| Площадка F · Гримнир (`atlas.html#ew_s4/grimnirf`) | -102.45 | 2.42 | -6.66 | `grimnirf` |
| Площадка F · волшебник (`atlas.html#ew_s4/startf0`) | -96.96 | 1.80 | 12.76 | `startf0` |

## ew_s5 · Возвращение к Гримниру

Используется карта ew_s3. Группа появляется у endspawn0 в дальней части залива. После разговора начинается второй бой с Гримниром. Окончание главы привязано к диалогу Влада после появления Ассатура. Прежняя область trigger_exit в этом сценарии не используется.

- Возрождение `endspawn0` (-41.28, 0.47, -149.38)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#ew_s5`) · Сценарий (`../../../Content/Levels/EndofWorld/ew_s5.xml`) · Все области и точки (`ew_s5.tsv`) · Треугольники навигации (`ew_s5-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад у дальней площадки (`atlas.html#ew_s5/spawn_vlad1`) | -34.34 | 0.47 | -153.01 | `spawn_vlad1` |
| Вторая встреча с Гримниром (`atlas.html#ew_s5/grimnir`) | -40.59 | -0.87 | -157.76 | `grimnir` |
| Вход и возрождение на арене (`atlas.html#ew_s5/endspawn0`) | -41.28 | 0.47 | -149.38 | `endspawn0` |
| Прежний старт у залива (`atlas.html#ew_s5/start0`) | -77.45 | -12.19 | -35.97 | `start0` |

## wc2_s1 · Возвращение во двор замка

Начало главы на площадке loop0. Войдите в trigger_past у моста, чтобы отправить вперёд волшебников из прошлого. Через 7 секунд выставляется clones=1. Выход за мостом требует и этого события, и волшебника в trigger_exit. Западный секрет у ящика за разрушаемой дверью yard_door, восточный — возле алхимика. Старая точка возрождения из первой главы в этом сценарии не активируется.

- `trigger_exit` (`atlas.html#wc2_s1/trigger_exit`) → wc2_s2 · start0 (`atlas.html#wc2_s2/start0`)

Открыть карту (`atlas.html#wc2_s1`) · Сценарий (`../../../Content/Levels/WizardCastle/wc2_s1.xml`) · Все области и точки (`wc2_s1.tsv`) · Треугольники навигации (`wc2_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Алхимик (`atlas.html#wc2_s1/poi_alchemist`) | 86.64 | 0.76 | -9.58 | `poi_alchemist` |
| Берег возле моста (`atlas.html#wc2_s1/NavMesh%20%2365`) | 31.00 | 0.58 | -45.00 | `NavMesh #65` |
| Верхний пролёт (`atlas.html#wc2_s1/NavMesh%20%2341`) | -3.20 | 9.48 | 7.00 | `NavMesh #41` |
| Вход в главу на верхней площадке (`atlas.html#wc2_s1/loop0`) | 88.66 | 19.91 | -17.59 | `loop0` |
| Выход в лагерь (`atlas.html#wc2_s1/trigger_exit`) | 42.19 | 1.42 | -93.91 | `trigger_exit` |
| Дальний берег (`atlas.html#wc2_s1/NavMesh%20%2323`) | 29.00 | 0.62 | -63.00 | `NavMesh #23` |
| Запертая дверь во дворе (`atlas.html#wc2_s1/poi_sturdy`) | -20.82 | 10.44 | 3.98 | `poi_sturdy` |
| Запуск сцены с двойниками (`atlas.html#wc2_s1/trigger_past`) | 35.98 | 1.27 | -52.87 | `trigger_past` |
| Книга Teleport (`atlas.html#wc2_s1/spawn_teleport`) | 40.63 | 20.13 | -17.59 | `spawn_teleport` |
| Мост (`atlas.html#wc2_s1/poi_bridge`) | 32.77 | 1.08 | -48.77 | `poi_bridge` |
| Открываемый ящик (`atlas.html#wc2_s1/poi_box`) | -26.91 | 9.98 | 7.18 | `poi_box` |
| Прежний старт у дверей замка (`atlas.html#wc2_s1/start0`) | -9.48 | 10.28 | -16.37 | `start0` |
| Разрушаемая дверь перед секретом (`atlas.html#wc2_s1/yard_door`) | -21.43 | 9.40 | 4.44 | `yard_door` |
| Секрет у алхимика (`atlas.html#wc2_s1/trigger_secretarea1`) | 82.04 | 0.62 | -15.93 | `trigger_secretarea1` |
| Секрет у ящика (`atlas.html#wc2_s1/trigger_secretarea0`) | -27.46 | 9.87 | 9.02 | `trigger_secretarea0` |

## wc2_s2 · Западные ворота лагеря

У западной калитки poi_smallgate есть действие. За ней находится секрет. На основной дороге идите к trigger_troll. После разговора с солдатом ворота открываются. Если солдат погиб, подойдите к trigger_opengates. Для завершения главы нужна западная область trigger_hard. В зависимости от выживших солдат глава завершается сразу или после их разговора. Восточный выход первой главы здесь не действует.

- По сценарию → Завершение главы

Открыть карту (`atlas.html#wc2_s2`) · Сценарий (`../../../Content/Levels/WizardCastle/wc2_s2.xml`) · Все области и точки (`wc2_s2.tsv`) · Треугольники навигации (`wc2_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Гоблины и пауки (`atlas.html#wc2_s2/trigger_goblinspiders`) | 31.59 | 0.81 | -17.96 | `trigger_goblinspiders` |
| Западный выход из главы (`atlas.html#wc2_s2/trigger_hard`) | 38.19 | 1.00 | -159.92 | `trigger_hard` |
| Изгиб лесной дороги (`atlas.html#wc2_s2/NavMesh%20%2370`) | 34.00 | 0.56 | -69.00 | `NavMesh #70` |
| Место засады (`atlas.html#wc2_s2/trigger_ambush`) | 35.43 | 0.81 | -5.15 | `trigger_ambush` |
| Начало сцены (`atlas.html#wc2_s2/start0`) | 56.31 | 0.26 | 41.48 | `start0` |
| Открыть ворота без солдата (`atlas.html#wc2_s2/trigger_opengates`) | 42.99 | 1.09 | -142.28 | `trigger_opengates` |
| Открыть калитку (`atlas.html#wc2_s2/poi_smallgate`) | 5.49 | 0.79 | 8.73 | `poi_smallgate` |
| Пауки на дороге (`atlas.html#wc2_s2/trigger_spiders`) | 27.89 | 0.81 | -44.06 | `trigger_spiders` |
| Поворот за первой площадкой (`atlas.html#wc2_s2/NavMesh%20%23167`) | 32.50 | 0.29 | 10.00 | `NavMesh #167` |
| Подход к солдатам (`atlas.html#wc2_s2/trigger_soldierchat`) | 40.43 | 1.42 | -99.09 | `trigger_soldierchat` |
| Развилка за воротами (`atlas.html#wc2_s2/NavMesh%20%2317`) | 46.00 | 0.43 | -145.50 | `NavMesh #17` |
| Развилка у лагеря (`atlas.html#wc2_s2/trigger_girlie`) | 20.52 | 0.81 | 17.54 | `trigger_girlie` |
| Разговор об уходе на запад (`atlas.html#wc2_s2/trigger_troll`) | 46.77 | 1.67 | -122.99 | `trigger_troll` |
| Секрет за калиткой (`atlas.html#wc2_s2/trigger_secretarea0`) | -45.09 | 2.51 | 3.22 | `trigger_secretarea0` |

## mi_s1 · Горная дорога и два подъёмных моста

У каждого подъёмного моста уничтожьте механизм drawbridge_phys0 или drawbridge_phys1. После разрушения соответствующий мост опускается. За первым мостом тропа расходится к гнезду и к лагерю. У входа в шахту подорвите любой из семи ящиков и бочек у дверей. Сценарий Kill door убирает и остальные заряды, и дверь. За ней находится переход.

- Возрождение `cp1_0` (43.20, 0.17, -36.07)
- Возрождение `cp_0` (80.83, 0.23, -150.09)
- `trigger_exit` (`atlas.html#mi_s1/trigger_exit`) → mi_s2 · start0 (`atlas.html#mi_s2/start0`)

Открыть карту (`atlas.html#mi_s1`) · Сценарий (`../../../Content/Levels/Mines/mi_s1.xml`) · Все области и точки (`mi_s1.tsv`) · Треугольники навигации (`mi_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Бочка у дверей (`atlas.html#mi_s1/spawn_explosive6`) | 51.28 | 0.09 | -273.82 | `spawn_explosive6` |
| Возрождение перед развилкой (`atlas.html#mi_s1/cp1_0`) | 43.20 | 0.17 | -36.07 | `cp1_0` |
| Возрождение у второго моста (`atlas.html#mi_s1/cp_0`) | 80.83 | 0.23 | -150.09 | `cp_0` |
| Встреча на дороге (`atlas.html#mi_s1/trigger_greeting`) | -30.39 | 2.00 | 50.87 | `trigger_greeting` |
| Встреча с троллями (`atlas.html#mi_s1/trigger_trolls`) | 94.02 | 1.42 | -90.42 | `trigger_trolls` |
| Вторая контрольная точка (`atlas.html#mi_s1/checkpoint_activate`) | 82.32 | 1.28 | -153.27 | `checkpoint_activate` |
| Вход в лагерь (`atlas.html#mi_s1/trigger_camp1`) | 62.38 | 1.15 | -180.83 | `trigger_camp1` |
| Вход на арену у моста (`atlas.html#mi_s1/trigger_encounter`) | 70.41 | 2.92 | -51.96 | `trigger_encounter` |
| Дальняя часть лагеря (`atlas.html#mi_s1/trigger_camp3`) | 53.16 | 1.15 | -213.04 | `trigger_camp3` |
| Двери шахты (`atlas.html#mi_s1/mine_doors`) | 51.51 | 0.09 | -275.12 | `mine_doors` |
| Изгиб горной тропы (`atlas.html#mi_s1/NavMesh%20%23258`) | 84.00 | 0.74 | -122.00 | `NavMesh #258` |
| Книга SPhoenix (`atlas.html#mi_s1/spawn_item1`) | 136.24 | 7.36 | -48.47 | `spawn_item1` |
| Книга Thunders (`atlas.html#mi_s1/spawn_item0`) | -21.99 | -0.44 | 8.30 | `spawn_item0` |
| Малый мост у водопада (`atlas.html#mi_s1/trigger_smallbridge`) | -4.13 | 1.37 | 4.62 | `trigger_smallbridge` |
| Начало сцены (`atlas.html#mi_s1/start0`) | -42.99 | 1.43 | 70.09 | `start0` |
| Область боя на развилке (`atlas.html#mi_s1/checkbox_encounter`) | 73.54 | 1.17 | -54.94 | `checkbox_encounter` |
| Опора наблюдательной вышки (`atlas.html#mi_s1/watchtower`) | 67.61 | 0.00 | -163.48 | `watchtower` |
| Осмотреть мёртвого колдуна (`atlas.html#mi_s1/poi_dead_warlock`) | 134.81 | 7.60 | -50.38 | `poi_dead_warlock` |
| Первая контрольная точка (`atlas.html#mi_s1/checkpoint1_activate`) | 42.18 | 1.20 | -39.34 | `checkpoint1_activate` |
| Поворот возле статуи (`atlas.html#mi_s1/NavMesh%20%23338`) | -27.50 | 0.74 | 18.00 | `NavMesh #338` |
| Подход к шахте (`atlas.html#mi_s1/NavMesh%20%23117`) | 56.00 | 0.56 | -245.00 | `NavMesh #117` |
| Развилка на восток к гнезду (`atlas.html#mi_s1/NavMesh%20%23374`) | 92.00 | 0.61 | -63.00 | `NavMesh #374` |
| Разрушить механизм второго моста (`atlas.html#mi_s1/drawbridge_phys1`) | 70.25 | 1.32 | -164.49 | `drawbridge_phys1` |
| Разрушить механизм первого моста (`atlas.html#mi_s1/drawbridge_phys0`) | 28.19 | 1.59 | -17.88 | `drawbridge_phys0` |
| Секрет у гнезда (`atlas.html#mi_s1/trigger_secretarea0`) | 132.44 | 6.50 | -50.97 | `trigger_secretarea0` |
| Спуск в шахту (`atlas.html#mi_s1/trigger_exit`) | 52.50 | 0.99 | -277.80 | `trigger_exit` |
| Участок за первым мостом (`atlas.html#mi_s1/NavMesh%20%236`) | 35.00 | 0.86 | -31.00 | `NavMesh #6` |
| Ящик для подрыва дверей (`atlas.html#mi_s1/spawn_explosive0`) | 47.91 | 0.09 | -273.49 | `spawn_explosive0` |

## mi_s2 · Шахтный коридор и бочки

После длинного коридора поверните на восток у завала. В следующем зале разрушение конкретной бочки explosive_barrel запускает движение моста. За восточной стороной зала отмечена секретная область. Дверь у poi_door осматривается отдельно. Чтобы пройти через неё, освободите проход у разрушаемого объекта mines_door.

- Возрождение `move0` (-2.15, 1.20, -6.16)
- `trigger_exit` (`atlas.html#mi_s2/trigger_exit`) → mi_s3 · start0 (`atlas.html#mi_s3/start0`)

Открыть карту (`atlas.html#mi_s2`) · Сценарий (`../../../Content/Levels/Mines/mi_s2.xml`) · Все области и точки (`mi_s2.tsv`) · Треугольники навигации (`mi_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Бочка, которая приводит мост в движение (`atlas.html#mi_s2/explosive_barrel`) | 60.28 | 1.04 | -100.80 | `explosive_barrel` |
| Возрождение первого игрока (`atlas.html#mi_s2/move0`) | -2.15 | 1.20 | -6.16 | `move0` |
| Вход в зал с бочками (`atlas.html#mi_s2/trigger2`) | 51.08 | 5.74 | -86.82 | `trigger2` |
| Выход в зал (`atlas.html#mi_s2/NavMesh%20%238`) | 49.00 | 1.40 | -88.00 | `NavMesh #8` |
| Выход в следующую шахту (`atlas.html#mi_s2/trigger_exit`) | 56.16 | 5.47 | -145.35 | `trigger_exit` |
| Завал (`atlas.html#mi_s2/poi_blocked`) | 15.95 | 2.19 | -93.24 | `poi_blocked` |
| Инструменты у входа (`atlas.html#mi_s2/poi_tools1`) | -7.07 | 0.75 | -13.24 | `poi_tools1` |
| Начало изгиба коридора (`atlas.html#mi_s2/NavMesh%20%2336`) | 4.00 | 1.40 | -53.00 | `NavMesh #36` |
| Начало сцены (`atlas.html#mi_s2/start0`) | -2.15 | 1.20 | -0.09 | `start0` |
| Осмотреть дверь (`atlas.html#mi_s2/poi_door`) | 58.02 | 2.26 | -140.07 | `poi_door` |
| Первая площадка (`atlas.html#mi_s2/trigger0`) | -0.45 | 5.47 | -15.39 | `trigger0` |
| Поворот перед завалом (`atlas.html#mi_s2/trigger1`) | 10.69 | 5.63 | -63.04 | `trigger1` |
| Подход к двери (`atlas.html#mi_s2/NavMesh%20%2387`) | 58.00 | 1.40 | -132.00 | `NavMesh #87` |
| Разворот на восток (`atlas.html#mi_s2/NavMesh%20%2325`) | 16.00 | 1.40 | -77.00 | `NavMesh #25` |
| Разрушаемая дверь (`atlas.html#mi_s2/mines_door`) | 58.29 | 0.76 | -139.35 | `mines_door` |
| Секрет в восточной части зала (`atlas.html#mi_s2/trigger_secretarea0`) | 75.97 | 2.58 | -111.67 | `trigger_secretarea0` |

## mi_s3 · Помосты и развилка в шахте

За первой встречей с пауками тропа уходит на запад. У шатких строительных лесов осмотр poi_wobbly даёт подсказку. Разрушение опоры wobbly обрушает помост и создаёт наклонный спуск. Секрет лежит западнее. После контрольной точки выход на востоке ведёт в mi_s4. У trigger_hard в этой версии нет активного перехода.

- Возрождение `move0` (12.64, 0.69, -1.66)
- Возрождение `cp_0` (-41.08, 0.38, -73.83)
- `trigger_exit` (`atlas.html#mi_s3/trigger_exit`) → mi_s4 · start0 (`atlas.html#mi_s4/start0`)

Открыть карту (`atlas.html#mi_s3`) · Сценарий (`../../../Content/Levels/Mines/mi_s3.xml`) · Все области и точки (`mi_s3.tsv`) · Треугольники навигации (`mi_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#mi_s3/checkpoint_activate`) | -42.97 | 1.41 | -77.22 | `checkpoint_activate` |
| Арена (`atlas.html#mi_s3/encounter`) | -35.80 | 2.70 | -14.73 | `encounter` |
| Возрождение первого игрока (`atlas.html#mi_s3/move0`) | 12.64 | 0.69 | -1.66 | `move0` |
| Возрождение первого игрока (`atlas.html#mi_s3/cp_0`) | -41.08 | 0.38 | -73.83 | `cp_0` |
| Восточный проход к выходу (`atlas.html#mi_s3/NavMesh%20%23206`) | -19.00 | 4.10 | -71.00 | `NavMesh #206` |
| Выход к запертым воротам (`atlas.html#mi_s3/trigger_exit`) | 16.78 | 6.96 | -82.04 | `trigger_exit` |
| За контрольной точкой (`atlas.html#mi_s3/trigger4`) | -30.23 | 1.69 | -69.42 | `trigger4` |
| Западный поворот к арене (`atlas.html#mi_s3/NavMesh%20%23110`) | -24.50 | 1.06 | -7.50 | `NavMesh #110` |
| Изгиб к контрольной точке (`atlas.html#mi_s3/NavMesh%20%2348`) | -55.00 | 1.04 | -33.50 | `NavMesh #48` |
| Начало сцены (`atlas.html#mi_s3/start0`) | 13.29 | 0.69 | 5.78 | `start0` |
| Осмотреть шаткую конструкцию (`atlas.html#mi_s3/poi_wobbly`) | -53.31 | 0.69 | 6.29 | `poi_wobbly` |
| Пауки у помостов (`atlas.html#mi_s3/trigger_spiders1`) | -56.87 | 2.97 | -11.32 | `trigger_spiders1` |
| Пауки у развилки (`atlas.html#mi_s3/trigger_spiders0`) | -5.27 | 2.97 | -13.61 | `trigger_spiders0` |
| Первая развилка (`atlas.html#mi_s3/trigger1`) | 5.24 | -0.07 | -16.86 | `trigger1` |
| Переход к секрету (`atlas.html#mi_s3/mi_s3_bridge01`) | -59.30 | 0.19 | 6.48 | `mi_s3_bridge01` |
| Подход к арене (`atlas.html#mi_s3/trigger2`) | -37.84 | 2.97 | -16.56 | `trigger2` |
| Последний бой перед выходом (`atlas.html#mi_s3/trigger5`) | 1.89 | 4.82 | -71.02 | `trigger5` |
| Разрушить опору помоста (`atlas.html#mi_s3/wobbly`) | -53.48 | 0.41 | 10.27 | `wobbly` |
| Северная часть шахты (`atlas.html#mi_s3/trigger3`) | -49.28 | 2.97 | -48.02 | `trigger3` |
| Секрет за помостом (`atlas.html#mi_s3/trigger_secretarea0`) | -68.25 | 4.16 | 7.88 | `trigger_secretarea0` |

## mi_s4 · Мост над водой и большой замок

Восточная тропа идёт к малому мосту и контрольной точке, западная ветка — к пещере троллей. Разрушьте бочку explosive_barrel у перехода через воду, чтобы опустить мост. Пока он поднят, сценарий может посылать дополнительные волны. Войдите в trigger_encounter, уничтожьте большой замок spawn_lockphys и дождитесь открытия ворот. За ними trigger_exit ведёт на арену культа.

- Возрождение `move0` (-0.65, 0.85, -8.35)
- Возрождение `cp_0` (32.26, 0.20, -61.52)
- `trigger_exit` (`atlas.html#mi_s4/trigger_exit`) → mi_s5bf · start0 (`atlas.html#mi_s5bf/start0`)

Открыть карту (`atlas.html#mi_s4`) · Сценарий (`../../../Content/Levels/Mines/mi_s4.xml`) · Все области и точки (`mi_s4.tsv`) · Треугольники навигации (`mi_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация большого замка (`atlas.html#mi_s4/trigger_encounter`) | 28.67 | 1.00 | -107.87 | `trigger_encounter` |
| Активация контрольной точки (`atlas.html#mi_s4/checkpoint_activate`) | 33.25 | 1.23 | -65.27 | `checkpoint_activate` |
| Бочка для опускания моста (`atlas.html#mi_s4/explosive_barrel`) | 25.26 | 0.15 | -70.59 | `explosive_barrel` |
| Возрождение первого игрока (`atlas.html#mi_s4/move0`) | -0.65 | 0.85 | -8.35 | `move0` |
| Возрождение первого игрока (`atlas.html#mi_s4/cp_0`) | 32.26 | 0.20 | -61.52 | `cp_0` |
| Вход в пещеру троллей (`atlas.html#mi_s4/trigger_trollcave`) | -6.19 | 1.00 | -77.18 | `trigger_trollcave` |
| Вход в шахтный зал (`atlas.html#mi_s4/trigger_intruders`) | 2.33 | 0.46 | -12.66 | `trigger_intruders` |
| Выход на арену культа (`atlas.html#mi_s4/trigger_exit`) | 38.22 | 7.49 | -142.77 | `trigger_exit` |
| Граница арены (`atlas.html#mi_s4/checkbox_encounter`) | 28.81 | 1.01 | -108.20 | `checkbox_encounter` |
| Западная ветка у воды (`atlas.html#mi_s4/trigger_water`) | 4.18 | 1.00 | -65.74 | `trigger_water` |
| Малый мост (`atlas.html#mi_s4/trigger_smallbridge`) | 13.91 | 1.00 | -41.17 | `trigger_smallbridge` |
| Начало сцены (`atlas.html#mi_s4/start0`) | -0.60 | 0.85 | -2.80 | `start0` |
| Переход через воду (`atlas.html#mi_s4/mi_s4_bridge`) | 25.60 | 0.05 | -75.15 | `mi_s4_bridge` |
| Подход к арене (`atlas.html#mi_s4/trigger_preencounter`) | 31.53 | 1.00 | -90.97 | `trigger_preencounter` |
| Подъём за воротами (`atlas.html#mi_s4/NavMesh%20%23143`) | 38.00 | 2.12 | -133.00 | `NavMesh #143` |
| Проход от моста к воротам (`atlas.html#mi_s4/NavMesh%20%23122`) | 30.00 | 0.23 | -93.00 | `NavMesh #122` |
| Развилка перед малым мостом (`atlas.html#mi_s4/NavMesh%20%2327`) | 8.50 | 0.23 | -40.00 | `NavMesh #27` |
| Разрушить большой замок (`atlas.html#mi_s4/spawn_lockphys`) | 34.24 | -0.12 | -121.28 | `spawn_lockphys` |
| Секрет на верхнем ярусе (`atlas.html#mi_s4/trigger_secretarea0`) | 31.73 | 7.37 | -50.20 | `trigger_secretarea0` |
| Тупик (`atlas.html#mi_s4/trigger_deadend`) | -2.00 | 0.46 | -48.72 | `trigger_deadend` |
| Ящик, вызывающий обвал (`atlas.html#mi_s4/explosive_crate4`) | 12.32 | -0.07 | -99.63 | `explosive_crate4` |

## mi_s4H · Запасная сцена пещер

Сцена указана в Mines.lvl. В активном XML основной кампании нет входа в неё из mi_s3. Её собственный выход ведёт в mi_s5HBF, которой нет в списке сцен и локальных файлах уровней. Карта показывает имеющиеся ориентиры. Для основной ветки используйте mi_s4.

- `trigger_exit` (`atlas.html#mi_s4h/trigger_exit`) → `mi_s5HBF` (нет в списке карт)

Открыть карту (`atlas.html#mi_s4h`) · Сценарий (`../../../Content/Levels/Mines/mi_s4H.xml`) · Все области и точки (`mi_s4h.tsv`) · Треугольники навигации (`mi_s4h-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Боковая пещера (`atlas.html#mi_s4h/trigger_stingcave`) | -34.15 | 0.76 | -35.90 | `trigger_stingcave` |
| Восточный коридор (`atlas.html#mi_s4h/trigger_east`) | -58.73 | 0.23 | -66.28 | `trigger_east` |
| Выход к отсутствующей сцене (`atlas.html#mi_s4h/trigger_exit`) | -128.80 | -10.68 | -194.86 | `trigger_exit` |
| Западный коридор (`atlas.html#mi_s4h/trigger_west`) | -78.85 | 0.57 | -72.45 | `trigger_west` |
| Засада на входе (`atlas.html#mi_s4h/trigger_amb0`) | -58.58 | 0.56 | -31.90 | `trigger_amb0` |
| Книга Charm (`atlas.html#mi_s4h/spawn_item0`) | -30.34 | -0.96 | -54.35 | `spawn_item0` |
| Начало сцены (`atlas.html#mi_s4h/start0`) | -0.74 | -0.33 | 0.21 | `start0` |
| Осмотр пещеры (`atlas.html#mi_s4h/poi_hobbits`) | -96.74 | -1.10 | -129.19 | `poi_hobbits` |
| Перекрытый коридор (`atlas.html#mi_s4h/trigger_blocked`) | -72.85 | 0.00 | -67.07 | `trigger_blocked` |
| Поток (`atlas.html#mi_s4h/trigger_stream`) | -49.28 | 0.75 | -86.47 | `trigger_stream` |
| Провал у потока (`atlas.html#mi_s4h/trigger_hole`) | -46.42 | 0.11 | -97.14 | `trigger_hole` |
| Стража на севере (`atlas.html#mi_s4h/trigger_guards`) | -133.02 | 0.35 | -176.57 | `trigger_guards` |

## mi_s5BF · Бой с культом

После вступительной сцены отряд оказывается у входа на арену. Победите культ и пройдите в trigger_exit на противоположной стороне. Проверяются событие boss_defeated и присутствие волшебника в области выхода.

- Возрождение `boss0` (-4.74, 0.77, 12.38)
- `trigger_exit` (`atlas.html#mi_s5bf/trigger_exit`) → Завершение главы

Открыть карту (`atlas.html#mi_s5bf`) · Сценарий (`../../../Content/Levels/Mines/mi_s5BF.xml`) · Все области и точки (`mi_s5bf.tsv`) · Треугольники навигации (`mi_s5bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение на арене (`atlas.html#mi_s5bf/boss0`) | -4.74 | 0.77 | 12.38 | `boss0` |
| Завершение главы после победы (`atlas.html#mi_s5bf/trigger_exit`) | 6.54 | 2.75 | -18.73 | `trigger_exit` |
| Начало сцены (`atlas.html#mi_s5bf/start0`) | -9.14 | -5.95 | 24.83 | `start0` |
| Центр боя с культом (`atlas.html#mi_s5bf/spawn_warlock5`) | 0.93 | 0.76 | -1.44 | `spawn_warlock5` |

## sw_s1 · Тропа через болото

За Владом и Мюрреем тропа уходит на восток. После контрольной точки она сворачивает к северу. За тремя группами зомби и засадой находится арена некроманта. Для перехода к кладбищу нужен игрок в trigger_exit.

- Возрождение `cp_0` (9.85, 0.13, -68.17)
- `trigger_exit` (`atlas.html#sw_s1/trigger_exit`) → sw_s2 · start0 (`atlas.html#sw_s2/start0`)

Открыть карту (`atlas.html#sw_s1`) · Сценарий (`../../../Content/Levels/Swamp/sw_s1.xml`) · Все области и точки (`sw_s1.tsv`) · Треугольники навигации (`sw_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#sw_s1/checkpoint_activate`) | 7.77 | 0.45 | -71.24 | `checkpoint_activate` |
| Арена некроманта (`atlas.html#sw_s1/checkbox_necromancer`) | 29.88 | 0.61 | -186.09 | `checkbox_necromancer` |
| Болотное существо (`atlas.html#sw_s1/trigger_swampthing`) | -11.88 | 0.31 | -52.15 | `trigger_swampthing` |
| Возрождение первого игрока (`atlas.html#sw_s1/cp_0`) | 9.85 | 0.13 | -68.17 | `cp_0` |
| Вторая группа зомби (`atlas.html#sw_s1/trigger_zombies1`) | 17.32 | 0.31 | -94.40 | `trigger_zombies1` |
| Выход в сторону кладбища (`atlas.html#sw_s1/trigger_exit`) | 44.86 | 0.31 | -209.49 | `trigger_exit` |
| Дальний край арены (`atlas.html#sw_s1/NavMesh%20%23166`) | 39.00 | 0.53 | -195.00 | `NavMesh #166` |
| Засада (`atlas.html#sw_s1/trigger_ambush`) | 21.16 | 0.31 | -150.60 | `trigger_ambush` |
| Изгиб перед контрольной точкой (`atlas.html#sw_s1/NavMesh%20%23213`) | -17.00 | 0.53 | -49.00 | `NavMesh #213` |
| Мюррей (`atlas.html#sw_s1/poi_murray`) | -59.85 | 1.02 | -7.70 | `poi_murray` |
| Начало сцены (`atlas.html#sw_s1/start0`) | -59.00 | 2.56 | 32.50 | `start0` |
| Начало участка с гулями (`atlas.html#sw_s1/trigger_ghouls`) | -53.62 | 0.56 | -20.57 | `trigger_ghouls` |
| Первая встреча с Владом (`atlas.html#sw_s1/trigger_vlad`) | -56.99 | 1.06 | 10.89 | `trigger_vlad` |
| Первая группа зомби (`atlas.html#sw_s1/trigger_zombies`) | 13.93 | 0.31 | -72.64 | `trigger_zombies` |
| Поворот от Мюррея на восток (`atlas.html#sw_s1/NavMesh%20%23248`) | -54.00 | 0.53 | -23.00 | `NavMesh #248` |
| Подход к некроманту (`atlas.html#sw_s1/trigger_necromancer`) | 25.85 | 0.31 | -168.15 | `trigger_necromancer` |
| Третья группа зомби (`atlas.html#sw_s1/trigger_zombies2`) | 21.16 | 0.31 | -128.75 | `trigger_zombies2` |
| Узкая часть тропы (`atlas.html#sw_s1/NavMesh%20%2381`) | 20.00 | 0.53 | -108.00 | `NavMesh #81` |

## sw_s2 · Кладбище, склеп и монастырь

После входа на кладбище разбейте объект doors_phys у дверей монастыря. Событие Graveyard Finished отпирает монастырь и склеп. Секретный склеп открывается через trigger_crypt при graveyard=0 и crypt=0. Вернувшись к back0, идите к trigger_monastery. Выход из монастыря возвращает в post0 по другую сторону. Дальше ориентируйтесь на Влада и восточный trigger_exit.

- Возрождение `move0` (-26.28, 0.64, 45.07)
- Возрождение `cp_0` (-42.97, 0.27, -27.95)
- `trigger_crypt` (`atlas.html#sw_s2/trigger_crypt`) → sw_s2S · start0 (`atlas.html#sw_s2s/start0`)
- `trigger_monastery` (`atlas.html#sw_s2/trigger_monastery`) → sw_s3 · start0 (`atlas.html#sw_s3/start0`)
- `trigger_exit` (`atlas.html#sw_s2/trigger_exit`) → sw_s4 · start0 (`atlas.html#sw_s4/start0`)

Открыть карту (`atlas.html#sw_s2`) · Сценарий (`../../../Content/Levels/Swamp/sw_s2.xml`) · Все области и точки (`sw_s2.tsv`) · Треугольники навигации (`sw_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#sw_s2/checkpoint_activate`) | -45.69 | 1.30 | -30.04 | `checkpoint_activate` |
| Болотные существа (`atlas.html#sw_s2/trigger_swampthings`) | -20.25 | 2.61 | 19.77 | `trigger_swampthings` |
| Возвращение из монастыря (`atlas.html#sw_s2/post0`) | 7.29 | 0.96 | -87.47 | `post0` |
| Возвращение из склепа (`atlas.html#sw_s2/back0`) | -29.63 | 0.96 | -62.44 | `back0` |
| Возрождение первого игрока (`atlas.html#sw_s2/move0`) | -26.28 | 0.64 | 45.07 | `move0` |
| Возрождение первого игрока (`atlas.html#sw_s2/cp_0`) | -42.97 | 0.27 | -27.95 | `cp_0` |
| Войти в монастырь (`atlas.html#sw_s2/trigger_monastery`) | -14.13 | 1.24 | -75.37 | `trigger_monastery` |
| Войти в секретный склеп (`atlas.html#sw_s2/trigger_crypt`) | -32.38 | 1.27 | -63.61 | `trigger_crypt` |
| Восточная тропа к деревне (`atlas.html#sw_s2/trigger_exit`) | 37.95 | 2.46 | -96.35 | `trigger_exit` |
| Встреча за монастырём (`atlas.html#sw_s2/trigger_vlad`) | 19.02 | 1.67 | -87.16 | `trigger_vlad` |
| Граница кладбища (`atlas.html#sw_s2/checkbox_graveyard`) | -18.05 | -1.62 | -55.43 | `checkbox_graveyard` |
| За монастырём на восток (`atlas.html#sw_s2/NavMesh%20%23242`) | 32.00 | 1.29 | -95.00 | `NavMesh #242` |
| Западный поворот к контрольной точке (`atlas.html#sw_s2/NavMesh%20%2351`) | -43.50 | 0.69 | -11.00 | `NavMesh #51` |
| Запуск боя на кладбище (`atlas.html#sw_s2/trigger_graveyard`) | -33.51 | 2.61 | -41.01 | `trigger_graveyard` |
| Начало сцены (`atlas.html#sw_s2/start0`) | -27.20 | 0.64 | 51.12 | `start0` |
| Осмотреть обломки (`atlas.html#sw_s2/poi_xwing`) | -10.43 | -0.09 | 28.51 | `poi_xwing` |
| Развилка у кладбища (`atlas.html#sw_s2/NavMesh%20%2372`) | -32.00 | 0.75 | -47.00 | `NavMesh #72` |
| Разрушить запор монастыря (`atlas.html#sw_s2/doors_phys`) | -14.81 | 0.36 | -72.01 | `doors_phys` |

## sw_s2S · Секретный склеп

В склепе можно осмотреть poi_miss_croft. Возвращение через trigger_exit ведёт на кладбище в sw_s2 к группе back.

- `trigger_exit` (`atlas.html#sw_s2s/trigger_exit`) → sw_s2 · back0 (`atlas.html#sw_s2/back0`)

Открыть карту (`atlas.html#sw_s2s`) · Сценарий (`../../../Content/Levels/Swamp/sw_s2S.xml`) · Все области и точки (`sw_s2s.tsv`) · Треугольники навигации (`sw_s2s-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение на кладбище (`atlas.html#sw_s2s/trigger_exit`) | 10.68 | 4.08 | 11.17 | `trigger_exit` |
| Начало сцены (`atlas.html#sw_s2s/start0`) | 7.93 | 3.07 | 9.43 | `start0` |
| Осмотреть находку (`atlas.html#sw_s2s/poi_miss_croft`) | -0.61 | 0.81 | 5.56 | `poi_miss_croft` |
| Спуск в склеп (`atlas.html#sw_s2s/move0`) | 4.91 | 0.49 | 6.30 | `move0` |

## sw_s3 · Монастырь и три некроманта

В первом бою появляются три некроманта. Для завершения уберите всех некромантов на уровне. Тогда monastery_fight становится равным нулю и открывается выход справа. Он возвращает в sw_s2 к группе post. Книга SUndead лежит у дальней стены.

- Возрождение `intro0` (5.80, 1.29, -17.38)
- `trigger_exit` (`atlas.html#sw_s3/trigger_exit`) → sw_s2 · post0 (`atlas.html#sw_s2/post0`)

Открыть карту (`atlas.html#sw_s3`) · Сценарий (`../../../Content/Levels/Swamp/sw_s3.xml`) · Все области и точки (`sw_s3.tsv`) · Треугольники навигации (`sw_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение за монастырь (`atlas.html#sw_s3/trigger_exit`) | 31.25 | 1.75 | -16.02 | `trigger_exit` |
| Второй некромант (`atlas.html#sw_s3/spawn_necro1`) | 38.31 | 1.34 | -12.13 | `spawn_necro1` |
| Книга SUndead (`atlas.html#sw_s3/spawn_item0`) | 14.41 | 1.94 | -39.92 | `spawn_item0` |
| Начало сцены (`atlas.html#sw_s3/start0`) | -1.94 | 1.29 | 1.18 | `start0` |
| Первый некромант (`atlas.html#sw_s3/spawn_necro0`) | 13.25 | 1.34 | -36.72 | `spawn_necro0` |
| Позиция после вступления (`atlas.html#sw_s3/intro0`) | 5.80 | 1.29 | -17.38 | `intro0` |
| Третий некромант (`atlas.html#sw_s3/spawn_necro2`) | -3.35 | 1.34 | 8.78 | `spawn_necro2` |

## sw_s4 · Болотная дорога на восток

Миновав первые дома, двигайтесь к встрече с некромантом. Запертые двери дают только диалог. За двумя изгибами тропы продолжается проход мимо болотных существ и гулей. Восточный край карты ведёт в деревню.

- Возрождение `move0` (-15.39, 0.25, 3.79)
- `trigger_exit` (`atlas.html#sw_s4/trigger_exit`) → sw_s5 · start0 (`atlas.html#sw_s5/start0`)

Открыть карту (`atlas.html#sw_s4`) · Сценарий (`../../../Content/Levels/Swamp/sw_s4.xml`) · Все области и точки (`sw_s4.tsv`) · Треугольники навигации (`sw_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение первого игрока (`atlas.html#sw_s4/move0`) | -15.39 | 0.25 | 3.79 | `move0` |
| Восточная часть болота (`atlas.html#sw_s4/trigger_swampthing2`) | 141.13 | 1.54 | -45.59 | `trigger_swampthing2` |
| Встреча с некромантом (`atlas.html#sw_s4/trigger_necro`) | 69.37 | 2.07 | -18.98 | `trigger_necro` |
| Вторая группа гулей (`atlas.html#sw_s4/trigger_ghouls1`) | 156.13 | 1.73 | -47.57 | `trigger_ghouls1` |
| Выход в деревню (`atlas.html#sw_s4/trigger_exit`) | 199.17 | 2.07 | -62.29 | `trigger_exit` |
| Дом у развилки (`atlas.html#sw_s4/poi_locked1`) | 55.94 | 0.75 | 3.00 | `poi_locked1` |
| Западная кромка болота (`atlas.html#sw_s4/trigger_swampthing0`) | 110.64 | 1.91 | -33.15 | `trigger_swampthing0` |
| Изгиб у некроманта (`atlas.html#sw_s4/NavMesh%20%2374`) | 78.00 | 0.16 | -21.00 | `NavMesh #74` |
| Между первыми домами (`atlas.html#sw_s4/NavMesh%20%2336`) | 14.00 | 0.16 | 2.00 | `NavMesh #36` |
| Начало сцены (`atlas.html#sw_s4/start0`) | -21.70 | 1.28 | 5.56 | `start0` |
| Первая группа гулей (`atlas.html#sw_s4/trigger_ghouls0`) | 131.84 | 1.31 | -56.32 | `trigger_ghouls0` |
| Первый дом (`atlas.html#sw_s4/poi_locked0`) | 7.13 | 0.75 | -10.53 | `poi_locked0` |
| Последний поворот к выходу (`atlas.html#sw_s4/NavMesh%20%2398`) | 181.00 | 0.26 | -59.00 | `NavMesh #98` |
| Северная ветка тропы (`atlas.html#sw_s4/NavMesh%20%23133`) | 114.00 | 0.49 | -39.50 | `NavMesh #133` |
| Северная часть болота (`atlas.html#sw_s4/trigger_swampthing1`) | 116.57 | 1.91 | -58.90 | `trigger_swampthing1` |

## sw_s5 · Шесть жителей у замка

Вылечите всех шестерых до полного здоровья и дайте им собраться. На карте отмечены их начальные позиции. Если кто-то погиб, подойдите к Владу у замка. После его выговора сценарий заново расставит жителей. Когда вся группа соберётся у дверей, дождитесь открытия створки и войдите в trigger_hard за ней.

- Возрождение `move0` (-19.20, 0.21, -1.06)
- `trigger_hard` (`atlas.html#sw_s5/trigger_hard`) → sw_s6 · start0 (`atlas.html#sw_s6/start0`)

Открыть карту (`atlas.html#sw_s5`) · Сценарий (`../../../Content/Levels/Swamp/sw_s5.xml`) · Все области и точки (`sw_s5.tsv`) · Треугольники навигации (`sw_s5-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад у входа (`atlas.html#sw_s5/trigger_vlad_intro`) | -12.56 | 1.69 | -9.06 | `trigger_vlad_intro` |
| Влад у замка и повтор при неудаче (`atlas.html#sw_s5/trigger_vlad_castle`) | 23.63 | 3.52 | -87.23 | `trigger_vlad_castle` |
| Возрождение первого игрока (`atlas.html#sw_s5/move0`) | -19.20 | 0.21 | -1.06 | `move0` |
| Вход в деревню (`atlas.html#sw_s5/trigger_entry`) | -6.16 | 3.22 | -20.74 | `trigger_entry` |
| Вход в замок (`atlas.html#sw_s5/trigger_hard`) | 23.39 | 4.46 | -92.36 | `trigger_hard` |
| Двери замка (`atlas.html#sw_s5/poi_castle`) | 23.53 | 3.46 | -90.64 | `poi_castle` |
| Житель 1 · ViMN9 (`atlas.html#sw_s5/spawn_villager0`) | 4.48 | 0.39 | -43.98 | `spawn_villager0` |
| Житель 2 · ViFN9 (`atlas.html#sw_s5/spawn_villager1`) | 28.51 | 0.39 | -54.97 | `spawn_villager1` |
| Житель 3 · ViFN2 (`atlas.html#sw_s5/spawn_villager2`) | 19.22 | 0.39 | -60.10 | `spawn_villager2` |
| Житель 4 · ViMN6 (`atlas.html#sw_s5/spawn_villager3`) | 21.80 | 0.37 | -45.02 | `spawn_villager3` |
| Житель 5 · ViMN4 (`atlas.html#sw_s5/spawn_villager4`) | -3.82 | 0.39 | -45.35 | `spawn_villager4` |
| Житель 6 · ViMN2 (`atlas.html#sw_s5/spawn_villager5`) | 16.33 | 0.39 | -49.05 | `spawn_villager5` |
| Начало сцены (`atlas.html#sw_s5/start0`) | -23.07 | 0.21 | 6.08 | `start0` |
| Поворот на деревенскую площадь (`atlas.html#sw_s5/NavMesh%20%2397`) | 2.00 | 0.26 | -38.00 | `NavMesh #97` |
| Сбор группы перед дверями (`atlas.html#sw_s5/checkbox_mob`) | 23.34 | 3.19 | -85.36 | `checkbox_mob` |
| Сбор жителей в деревне (`atlas.html#sw_s5/checkbox_villager0`) | 19.33 | 0.12 | -45.49 | `checkbox_villager0` |
| Узкий подъём к замку (`atlas.html#sw_s5/NavMesh%20%2350`) | 23.00 | 2.51 | -72.00 | `NavMesh #50` |

## sw_s6 · Лестницы замка

В обеих ветках лестницы есть область встречи с Владом. На карте отмечены книги Fear и Charm. Поднимитесь к общей верхней площадке и войдите в trigger_exit.

- Возрождение `move0` (0.55, 0.53, -1.40)
- `trigger_exit` (`atlas.html#sw_s6/trigger_exit`) → sw_s7BF · start0 (`atlas.html#sw_s7bf/start0`)

Открыть карту (`atlas.html#sw_s6`) · Сценарий (`../../../Content/Levels/Swamp/sw_s6.xml`) · Все области и точки (`sw_s6.tsv`) · Треугольники навигации (`sw_s6-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад на второй лестнице (`atlas.html#sw_s6/trigger_vlad2`) | 28.79 | 3.76 | -13.65 | `trigger_vlad2` |
| Влад на первой лестнице (`atlas.html#sw_s6/trigger_vlad1`) | 14.04 | 4.32 | -28.54 | `trigger_vlad1` |
| Возрождение первого игрока (`atlas.html#sw_s6/move0`) | 0.55 | 0.53 | -1.40 | `move0` |
| Зеркало (`atlas.html#sw_s6/poi_mirror`) | 3.62 | 1.57 | -25.09 | `poi_mirror` |
| Книга Charm (`atlas.html#sw_s6/spawn_item1`) | 22.01 | 0.65 | -0.60 | `spawn_item1` |
| Книга Fear (`atlas.html#sw_s6/spawn_item0`) | -3.49 | 1.54 | -17.35 | `spawn_item0` |
| Лось (`atlas.html#sw_s6/poi_moose`) | -0.06 | 1.40 | -19.90 | `poi_moose` |
| Начало сцены (`atlas.html#sw_s6/start0`) | -1.55 | 0.53 | 0.70 | `start0` |
| Переход на арену Влада (`atlas.html#sw_s6/trigger_exit`) | 26.47 | 8.35 | -27.78 | `trigger_exit` |

## sw_s7BF · Арена Влада

Войдите на арену у trigger_enter. Бой начинается после вступления или его пропуска. По завершении боя и разговора с Владом сценарий завершает главу.

- Возрождение `vlad0` (14.33, 0.53, -15.18)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#sw_s7bf`) · Сценарий (`../../../Content/Levels/Swamp/sw_s7BF.xml`) · Все области и точки (`sw_s7bf.tsv`) · Треугольники навигации (`sw_s7bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад (`atlas.html#sw_s7bf/boss_spawn`) | 25.29 | 0.89 | -22.55 | `boss_spawn` |
| Возрождение на арене (`atlas.html#sw_s7bf/vlad0`) | 14.33 | 0.53 | -15.18 | `vlad0` |
| Вход на арену (`atlas.html#sw_s7bf/trigger_enter`) | 8.14 | 2.45 | -7.48 | `trigger_enter` |
| Начало сцены (`atlas.html#sw_s7bf/start0`) | -7.81 | 0.53 | 6.96 | `start0` |
| Осмотреть Саймона (`atlas.html#sw_s7bf/poi_simon`) | 0.41 | 0.53 | -3.40 | `poi_simon` |
| Разговор после боя (`atlas.html#sw_s7bf/vlad_dialogue`) | 19.01 | 0.89 | -25.68 | `vlad_dialogue` |

## nh_s1 · Снежное поле Нифльхейма

После вступления и разговора с Владом точка возрождения находится у западного края поля. Выход на северо-востоке. Область trigger_exit проверяет присутствие игрока без отдельного условия на число противников.

- Возрождение `move0` (-33.48, 0.36, 30.06)
- `trigger_exit` (`atlas.html#nh_s1/trigger_exit`) → nh_s2 · start0 (`atlas.html#nh_s2/start0`)

Открыть карту (`atlas.html#nh_s1`) · Сценарий (`../../../Content/Levels/Niflheim/nh_s1.xml`) · Все области и точки (`nh_s1.tsv`) · Треугольники навигации (`nh_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение первого игрока (`atlas.html#nh_s1/move0`) | -33.48 | 0.36 | 30.06 | `move0` |
| Встреча с Владом (`atlas.html#nh_s1/spawn_vlad`) | -36.84 | 0.36 | 27.95 | `spawn_vlad` |
| Лось на востоке (`atlas.html#nh_s1/poi_moose`) | 61.83 | 0.36 | 31.09 | `poi_moose` |
| Начало сцены (`atlas.html#nh_s1/start0`) | -77.15 | 0.36 | 30.06 | `start0` |
| Поворот к выходу (`atlas.html#nh_s1/NavMesh%20%2319`) | 55.00 | 0.85 | -24.00 | `NavMesh #19` |
| Подход к северному проходу (`atlas.html#nh_s1/NavMesh%20%236`) | 71.00 | 0.99 | -44.00 | `NavMesh #6` |
| Северо-восточная группа (`atlas.html#nh_s1/spawn_northeast`) | 38.64 | 2.23 | -11.68 | `spawn_northeast` |
| Северо-восточный выход (`atlas.html#nh_s1/trigger_exit`) | 71.24 | 2.23 | -53.06 | `trigger_exit` |
| Северо-западная группа (`atlas.html#nh_s1/spawn_northwest`) | -37.55 | 2.23 | -9.31 | `spawn_northwest` |
| Юго-восточная группа (`atlas.html#nh_s1/spawn_southeast`) | 36.36 | 2.23 | 36.38 | `spawn_southeast` |
| Юго-западная группа (`atlas.html#nh_s1/spawn_southwest`) | -37.00 | 2.23 | 37.28 | `spawn_southwest` |
| Южная часть поля (`atlas.html#nh_s1/NavMesh%20%2369`) | 2.00 | 0.99 | 30.00 | `NavMesh #69` |

## nh_s2 · Дорога скелетов

Вступление запускается у trigger_cutscene. После него пройдите две площадки скелетов и мост, за которым находится третья группа. Дальше дорога отклоняется к востоку, к выходу на арену Смерти.

- Возрождение `move0` (2.21, 0.36, 19.63)
- `trigger_exit` (`atlas.html#nh_s2/trigger_exit`) → nh_s3BF · start0 (`atlas.html#nh_s3bf/start0`)

Открыть карту (`atlas.html#nh_s2`) · Сценарий (`../../../Content/Levels/Niflheim/nh_s2.xml`) · Все области и точки (`nh_s2.tsv`) · Треугольники навигации (`nh_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возрождение первого игрока (`atlas.html#nh_s2/move0`) | 2.21 | 0.36 | 19.63 | `move0` |
| Вступительная сцена (`atlas.html#nh_s2/trigger_cutscene`) | 4.90 | 1.79 | 38.01 | `trigger_cutscene` |
| Вторая группа скелетов (`atlas.html#nh_s2/trigger_skeletons1`) | 4.90 | 1.79 | -14.93 | `trigger_skeletons1` |
| Группа за мостом (`atlas.html#nh_s2/trigger_skeletons2`) | 13.94 | 1.86 | -81.43 | `trigger_skeletons2` |
| Изгиб за мостом (`atlas.html#nh_s2/NavMesh%20%237`) | 18.00 | 0.40 | -103.00 | `NavMesh #7` |
| Начало сцены (`atlas.html#nh_s2/start0`) | 3.74 | 2.32 | 46.35 | `start0` |
| Первая группа скелетов (`atlas.html#nh_s2/trigger_skeletons0`) | 4.90 | 1.79 | 5.13 | `trigger_skeletons0` |
| Переход к трону Смерти (`atlas.html#nh_s2/trigger_exit`) | 25.55 | 1.79 | -122.64 | `trigger_exit` |
| Подход к мосту (`atlas.html#nh_s2/trigger_prebridge`) | 7.85 | 1.42 | -40.32 | `trigger_prebridge` |
| Узкий участок на мосту (`atlas.html#nh_s2/NavMesh%20%2350`) | 7.00 | 0.83 | -55.00 | `NavMesh #50` |

## nh_s3BF · Трон Смерти

Минуйте Влада и подойдите к trigger_intro_death. В области checkbox_death начинается разговор со Смертью, затем бой. После победы и заключительного диалога глава завершится автоматически.

- Возрождение `death0` (4.58, 3.25, -2.87)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#nh_s3bf`) · Сценарий (`../../../Content/Levels/Niflheim/nh_s3BF.xml`) · Все области и точки (`nh_s3bf.tsv`) · Треугольники навигации (`nh_s3bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Воздушный шар (`atlas.html#nh_s3bf/poi_balloon`) | 2.12 | 1.36 | 49.51 | `poi_balloon` |
| Возрождение на арене (`atlas.html#nh_s3bf/death0`) | 4.58 | 3.25 | -2.87 | `death0` |
| Встреча с Владом (`atlas.html#nh_s3bf/trigger_vlad`) | 9.62 | 1.12 | 50.18 | `trigger_vlad` |
| Вход в диалог на арене (`atlas.html#nh_s3bf/checkbox_death`) | 6.13 | 3.16 | -7.32 | `checkbox_death` |
| Начало сцены (`atlas.html#nh_s3bf/start0`) | 6.04 | 0.69 | 61.15 | `start0` |
| Осмотр хлама (`atlas.html#nh_s3bf/poi_junk`) | 1.41 | 0.77 | 32.26 | `poi_junk` |
| Подход к трону (`atlas.html#nh_s3bf/trigger_intro_death`) | 0.51 | 3.16 | 2.23 | `trigger_intro_death` |
| Смерть у трона (`atlas.html#nh_s3bf/death_spawn`) | 5.90 | 2.74 | -10.06 | `death_spawn` |

## ru_s1 · Три огня у ворот

На подступах к воротам зажгите три механизма fire0, fire1 и fire2. Каждое срабатывание burn_ticker увеличивает счётчик. При трёх открываются ворота. Перейдите из checkbox_outside в checkbox_exit. В группе никто не должен оставаться снаружи. Если отряд уже оказался внутри до открытия, XML разрешает отдельный переход NextSceneTeleport.

- `checkbox_exit` (`atlas.html#ru_s1/checkbox_exit`) при отсутствии волшебников в `checkbox_outside` → ru_s2 · start0 (`atlas.html#ru_s2/start0`)
- `checkbox_exit` (`atlas.html#ru_s1/checkbox_exit`) → ru_s2 · start0 (`atlas.html#ru_s2/start0`)

Открыть карту (`atlas.html#ru_s1`) · Сценарий (`../../../Content/Levels/Ruins/ru_s1.xml`) · Все области и точки (`ru_s1.tsv`) · Треугольники навигации (`ru_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад у входа (`atlas.html#ru_s1/trigger_vlad`) | -0.34 | 1.50 | 7.05 | `trigger_vlad` |
| Второй огонь (`atlas.html#ru_s1/fire1`) | 64.96 | 4.25 | -92.43 | `fire1` |
| Дождаться выхода всей группы из этой области (`atlas.html#ru_s1/checkbox_outside`) | 63.21 | 2.01 | -75.46 | `checkbox_outside` |
| Изгиб к статуям (`atlas.html#ru_s1/NavMesh%20%2327`) | 49.00 | 0.30 | -40.00 | `NavMesh #27` |
| Книга Invisibility (`atlas.html#ru_s1/spawn_item0`) | 37.52 | -6.41 | -1.05 | `spawn_item0` |
| Начало сцены (`atlas.html#ru_s1/start0`) | 2.96 | -0.81 | 3.27 | `start0` |
| Первый огонь (`atlas.html#ru_s1/fire0`) | 66.31 | 4.25 | -83.65 | `fire0` |
| Первый поворот в скалах (`atlas.html#ru_s1/NavMesh%20%2369`) | 19.00 | 0.97 | -25.00 | `NavMesh #69` |
| Подсказка об огне (`atlas.html#ru_s1/poi_fire`) | 68.09 | 4.37 | -88.55 | `poi_fire` |
| Подход к воротам (`atlas.html#ru_s1/trigger_gate`) | 68.59 | 5.65 | -90.24 | `trigger_gate` |
| Проход между скалами (`atlas.html#ru_s1/trigger_passage`) | 44.08 | 1.50 | -33.64 | `trigger_passage` |
| Сбор за воротами (`atlas.html#ru_s1/checkbox_exit`) | 78.89 | 5.80 | -118.37 | `checkbox_exit` |
| Секрет ниже тропы (`atlas.html#ru_s1/trigger_secretarea0`) | 39.29 | -5.81 | -4.91 | `trigger_secretarea0` |
| Снежный склон (`atlas.html#ru_s1/trigger_skifree`) | 12.44 | 1.50 | -13.84 | `trigger_skifree` |
| Статуи (`atlas.html#ru_s1/trigger_statues`) | 57.07 | 0.19 | -56.78 | `trigger_statues` |
| Третий огонь (`atlas.html#ru_s1/fire2`) | 72.89 | 4.25 | -89.64 | `fire2` |
| Узкий проход за воротами (`atlas.html#ru_s1/NavMesh%20%2379`) | 71.00 | 4.43 | -104.00 | `NavMesh #79` |

## ru_s2 · Два яруса руин

На нижнем ярусе идите к trigger_exit, он ведёт в ru_s3. Возвращение из ru_s3 приводит к upper0 на высоте около 8,6. От верхней площадки мимо скалолазов идите на юго-запад к trigger_exit2. Он ведёт в ru_s4.

- Возрождение `move0` (33.52, -1.84, 20.18)
- `trigger_exit` (`atlas.html#ru_s2/trigger_exit`) → ru_s3 · start0 (`atlas.html#ru_s3/start0`)
- `trigger_exit2` (`atlas.html#ru_s2/trigger_exit2`) → ru_s4 · start0 (`atlas.html#ru_s4/start0`)

Открыть карту (`atlas.html#ru_s2`) · Сценарий (`../../../Content/Levels/Ruins/ru_s2.xml`) · Все области и точки (`ru_s2.tsv`) · Треугольники навигации (`ru_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Верхний выход в ru_s4 (`atlas.html#ru_s2/trigger_exit2`) | 3.51 | 10.05 | -40.29 | `trigger_exit2` |
| Возвращение из ru_s3 на верхний ярус (`atlas.html#ru_s2/upper0`) | 17.62 | 8.59 | -71.23 | `upper0` |
| Возрождение первого игрока (`atlas.html#ru_s2/move0`) | 33.52 | -1.84 | 20.18 | `move0` |
| Восточная сторона нижнего яруса (`atlas.html#ru_s2/trigger2`) | 54.71 | -1.79 | -14.39 | `trigger2` |
| Встреча с наблюдателем (`atlas.html#ru_s2/trigger_beholder`) | 42.96 | -0.99 | -33.59 | `trigger_beholder` |
| Дальний участок нижнего яруса (`atlas.html#ru_s2/trigger4`) | 38.99 | -0.99 | -46.17 | `trigger4` |
| Западная сторона нижнего яруса (`atlas.html#ru_s2/trigger1`) | 18.95 | -1.21 | -12.50 | `trigger1` |
| Изгиб верхней дороги (`atlas.html#ru_s2/NavMesh%20%2387`) | 12.00 | 7.83 | -51.50 | `NavMesh #87` |
| Лось на нижнем ярусе (`atlas.html#ru_s2/poi_moose`) | 20.02 | -2.43 | -23.68 | `poi_moose` |
| Начало сцены (`atlas.html#ru_s2/start0`) | 32.33 | -1.84 | 26.94 | `start0` |
| Нижний выход в ru_s3 (`atlas.html#ru_s2/trigger_exit`) | 45.49 | 1.80 | -68.60 | `trigger_exit` |
| Поворот на нижней дороге (`atlas.html#ru_s2/NavMesh%20%2337`) | 41.00 | -1.91 | -22.00 | `NavMesh #37` |
| Скалолазы (`atlas.html#ru_s2/trigger_climbers`) | 15.07 | 9.63 | -54.93 | `trigger_climbers` |
| Узкий проход перед выходом (`atlas.html#ru_s2/NavMesh%20%2315`) | 43.00 | 0.21 | -58.00 | `NavMesh #15` |

## ru_s3 · Гномы и тайные ворота

Обогните нижнюю часть зала и поднимитесь на верхнюю. Для секрета зажгите три огня у poi_fire. Счётчик fire_door=3 открывает ворота. Войдите в trigger_secret, когда secret=0. После возвращения из тайника пройдите в trigger_exit на верхнем ярусе, чтобы попасть к upper0 в ru_s2.

- Возрождение `move0` (47.89, 1.05, 6.55)
- `trigger_secret` (`atlas.html#ru_s3/trigger_secret`) → ru_s3s · start0 (`atlas.html#ru_s3s/start0`)
- `trigger_exit` (`atlas.html#ru_s3/trigger_exit`) → ru_s2 · upper0 (`atlas.html#ru_s2/upper0`)

Открыть карту (`atlas.html#ru_s3`) · Сценарий (`../../../Content/Levels/Ruins/ru_s3.xml`) · Все области и точки (`ru_s3.tsv`) · Треугольники навигации (`ru_s3-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение в ru_s2 на верхний ярус (`atlas.html#ru_s3/trigger_exit`) | 34.71 | 3.92 | -18.01 | `trigger_exit` |
| Возвращение из тайника (`atlas.html#ru_s3/back0`) | 15.26 | 3.84 | -72.50 | `back0` |
| Возрождение первого игрока (`atlas.html#ru_s3/move0`) | 47.89 | 1.05 | 6.55 | `move0` |
| Встреча с гномами (`atlas.html#ru_s3/trigger_dwarfs`) | 52.43 | 1.26 | -9.27 | `trigger_dwarfs` |
| Вторая группа гномов (`atlas.html#ru_s3/trigger_more`) | 49.11 | 3.92 | -51.33 | `trigger_more` |
| Второй огонь (`atlas.html#ru_s3/fire1`) | 20.78 | 3.12 | -68.45 | `fire1` |
| Вход в тайную комнату (`atlas.html#ru_s3/trigger_secret`) | 15.50 | 4.29 | -73.65 | `trigger_secret` |
| Дорога к выходу (`atlas.html#ru_s3/NavMesh%20%2365`) | 36.00 | 3.12 | -28.00 | `NavMesh #65` |
| Начало сцены (`atlas.html#ru_s3/start0`) | 47.41 | 1.05 | 10.18 | `start0` |
| Первый огонь (`atlas.html#ru_s3/fire0`) | 26.94 | 3.54 | -66.64 | `fire0` |
| Поворот у восточной стены (`atlas.html#ru_s3/NavMesh%20%2318`) | 65.00 | 1.35 | -40.00 | `NavMesh #18` |
| Подкрепление на востоке (`atlas.html#ru_s3/trigger_backup`) | 70.74 | 3.13 | -31.63 | `trigger_backup` |
| Подсказка у тайных ворот (`atlas.html#ru_s3/poi_fire`) | 23.38 | 3.85 | -65.96 | `poi_fire` |
| Развилка к тайнику (`atlas.html#ru_s3/NavMesh%20%2346`) | 39.00 | 2.98 | -51.00 | `NavMesh #46` |
| Третий огонь (`atlas.html#ru_s3/fire2`) | 22.18 | 3.11 | -62.41 | `fire2` |

## ru_s3s · Тайная комната за тремя огнями

В комнате появляется книга SElemental. Возвращайтесь через trigger_exit к группе back в ru_s3. Перед повторным входом счётчик secret сбрасывается с задержкой в три секунды.

- `trigger_exit` (`atlas.html#ru_s3s/trigger_exit`) → ru_s3 · back0 (`atlas.html#ru_s3/back0`)

Открыть карту (`atlas.html#ru_s3s`) · Сценарий (`../../../Content/Levels/Ruins/ru_s3s.xml`) · Все области и точки (`ru_s3s.tsv`) · Треугольники навигации (`ru_s3s-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Книга SElemental (`atlas.html#ru_s3s/spawn_item0`) | 0.00 | 2.45 | 0.00 | `spawn_item0` |
| Место после входа (`atlas.html#ru_s3s/move0`) | 9.49 | 1.33 | 6.58 | `move0` |
| Начало сцены (`atlas.html#ru_s3s/start0`) | 13.13 | 1.33 | 8.40 | `start0` |
| Обратно в верхний зал (`atlas.html#ru_s3s/trigger_exit`) | 17.89 | 2.13 | 10.30 | `trigger_exit` |

## ru_s4 · Армия и секретная кузница

У trigger_army открываются ворота и начинается марш. После совета Влада активируется возрождение cp_0. Для укрытия есть комната checkbox_fvladroom на востоке. В основном зале боковой проход trigger_smith при smith=0 ведёт в кузницу. Из неё вы вернётесь к back0. Выход к драконам находится на северо-западе в trigger_exit.

- Возрождение `cp_0` (-1.62, 0.58, 0.30)
- `trigger_exit` (`atlas.html#ru_s4/trigger_exit`) → ru_s5 · start0 (`atlas.html#ru_s5/start0`)
- `trigger_smith` (`atlas.html#ru_s4/trigger_smith`) → ru_s4s · start0 (`atlas.html#ru_s4s/start0`)

Открыть карту (`atlas.html#ru_s4`) · Сценарий (`../../../Content/Levels/Ruins/ru_s4.xml`) · Все области и точки (`ru_s4.tsv`) · Треугольники навигации (`ru_s4-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Боковая комната для укрытия (`atlas.html#ru_s4/checkbox_fvladroom`) | 12.01 | 1.55 | -17.75 | `checkbox_fvladroom` |
| Большой зал (`atlas.html#ru_s4/checkbox_hall`) | -42.64 | 1.55 | -41.06 | `checkbox_hall` |
| Возвращение из кузницы (`atlas.html#ru_s4/back0`) | -32.82 | 0.46 | -54.76 | `back0` |
| Возрождение после совета Влада (`atlas.html#ru_s4/cp_0`) | -1.62 | 0.58 | 0.30 | `cp_0` |
| Вход в секретную кузницу (`atlas.html#ru_s4/trigger_smith`) | -28.23 | 2.34 | -57.81 | `trigger_smith` |
| Коридор на пути армии (`atlas.html#ru_s4/checkbox_corridor0`) | -15.13 | 1.55 | -14.12 | `checkbox_corridor0` |
| Начало сцены (`atlas.html#ru_s4/start0`) | 11.93 | 0.58 | 13.86 | `start0` |
| Осмотр комнаты (`atlas.html#ru_s4/poi_princesses`) | 23.24 | 0.74 | -18.56 | `poi_princesses` |
| Поворот за первой комнатой (`atlas.html#ru_s4/NavMesh%20%2316`) | -16.00 | 1.44 | -16.00 | `NavMesh #16` |
| Подход к большому залу (`atlas.html#ru_s4/NavMesh%20%233`) | -37.00 | 1.44 | -35.00 | `NavMesh #3` |
| Появление армии (`atlas.html#ru_s4/trigger_army`) | -2.21 | 2.34 | -2.61 | `trigger_army` |
| Северо-западный выход (`atlas.html#ru_s4/trigger_exit`) | -64.73 | 2.73 | -64.17 | `trigger_exit` |
| Уход от кузницы к выходу (`atlas.html#ru_s4/NavMesh%20%2356`) | -53.00 | 1.44 | -54.00 | `NavMesh #56` |

## ru_s4s · Кузница

После входа срабатывает секретная область и запускается встреча с кузнецом. Выход через trigger_exit возвращает к группе back в большом зале ru_s4.

- `trigger_exit` (`atlas.html#ru_s4s/trigger_exit`) → ru_s4 · back0 (`atlas.html#ru_s4/back0`)

Открыть карту (`atlas.html#ru_s4s`) · Сценарий (`../../../Content/Levels/Ruins/ru_s4s.xml`) · Все области и точки (`ru_s4s.tsv`) · Треугольники навигации (`ru_s4s-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Возвращение в большой зал (`atlas.html#ru_s4s/trigger_exit`) | -6.08 | 3.46 | 4.96 | `trigger_exit` |
| Клинок у кузницы (`atlas.html#ru_s4s/blunt_sword1`) | 13.58 | 1.34 | -10.48 | `blunt_sword1` |
| Кузнец (`atlas.html#ru_s4s/spawn_smith`) | 7.13 | 0.37 | -10.41 | `spawn_smith` |
| Место у кузнеца (`atlas.html#ru_s4s/move_catch`) | 2.45 | 0.21 | -3.63 | `move_catch` |
| Начало сцены (`atlas.html#ru_s4s/start0`) | -2.41 | 0.52 | -0.29 | `start0` |

## ru_s5 · Долина огненных драконов

Уходите от ворот на запад. За первой группой драконов контрольная точка находится на X≈11. Севернее есть предмет weapon_light_saber. Основная дорога уходит к северо-западной стороне долины. Встреча с Владом и переход к Фафниру находятся рядом, для перехода нужен trigger_exit.

- Возрождение `cp_0` (14.37, 0.23, -22.19)
- `trigger_exit` (`atlas.html#ru_s5/trigger_exit`) → ru_s6BF · start0 (`atlas.html#ru_s6bf/start0`)

Открыть карту (`atlas.html#ru_s5`) · Сценарий (`../../../Content/Levels/Ruins/ru_s5.xml`) · Все области и точки (`ru_s5.tsv`) · Треугольники навигации (`ru_s5-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Активация контрольной точки (`atlas.html#ru_s5/checkpoint_activate`) | 10.70 | 1.25 | -23.44 | `checkpoint_activate` |
| Влад у выхода (`atlas.html#ru_s5/trigger_vlad`) | -85.18 | 0.91 | -115.30 | `trigger_vlad` |
| Военачальник у дальней стены (`atlas.html#ru_s5/poi_warlord`) | -38.65 | 1.24 | -154.27 | `poi_warlord` |
| Возрождение первого игрока (`atlas.html#ru_s5/cp_0`) | 14.37 | 0.23 | -22.19 | `cp_0` |
| Дракон севернее контрольной точки (`atlas.html#ru_s5/spawn_firedrake8`) | 13.08 | 0.86 | -50.93 | `spawn_firedrake8` |
| Западный изгиб (`atlas.html#ru_s5/NavMesh%20%2364`) | -5.00 | 0.41 | -47.00 | `NavMesh #64` |
| Монах (`atlas.html#ru_s5/poi_monk`) | 24.07 | 1.24 | -67.87 | `poi_monk` |
| Начало сцены (`atlas.html#ru_s5/start0`) | 80.07 | 0.52 | -31.72 | `start0` |
| От ворот в долину (`atlas.html#ru_s5/NavMesh%20%23211`) | 56.50 | 0.37 | -12.00 | `NavMesh #211` |
| Первая группа за воротами (`atlas.html#ru_s5/trigger_another`) | 26.10 | 1.87 | -0.36 | `trigger_another` |
| Переход к Фафниру (`atlas.html#ru_s5/trigger_exit`) | -95.29 | 0.91 | -118.74 | `trigger_exit` |
| Поворот в северную часть (`atlas.html#ru_s5/NavMesh%20%2342`) | -26.00 | 0.45 | -86.00 | `NavMesh #42` |
| Подкрепление на севере (`atlas.html#ru_s5/trigger_more`) | 27.21 | 1.87 | -41.53 | `trigger_more` |
| Подход к Владу (`atlas.html#ru_s5/NavMesh%20%23225`) | -64.00 | 0.40 | -119.00 | `NavMesh #225` |
| Подход к контрольной точке (`atlas.html#ru_s5/NavMesh%20%233029`) | 25.00 | -1.33 | -22.00 | `NavMesh #3029` |
| Световой клинок (`atlas.html#ru_s5/spawn_item1`) | 41.15 | -0.32 | -76.87 | `spawn_item1` |

## ru_s6BF · Фафнир

После входа в trigger_move сценарий подведёт отряд к move2_0 и активирует Фафнира. Победите дракона и дождитесь завершения разговора с Владом. После fafnirdefeat2 глава заканчивается автоматически.

- Возрождение `move0` (-1.05, 0.16, 0.77)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#ru_s6bf`) · Сценарий (`../../../Content/Levels/Ruins/ru_s6BF.xml`) · Все области и точки (`ru_s6bf.tsv`) · Треугольники навигации (`ru_s6bf-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад после боя (`atlas.html#ru_s6bf/spawn_vlad`) | 8.08 | 0.85 | -30.79 | `spawn_vlad` |
| Возрождение первого игрока (`atlas.html#ru_s6bf/move0`) | -1.05 | 0.16 | 0.77 | `move0` |
| Вход на арену (`atlas.html#ru_s6bf/trigger_move`) | -0.30 | 1.68 | -14.68 | `trigger_move` |
| Начало сцены (`atlas.html#ru_s6bf/start0`) | -0.61 | -0.05 | 7.63 | `start0` |
| Позиция перед боем (`atlas.html#ru_s6bf/move2_0`) | -1.05 | 0.78 | -24.33 | `move2_0` |
| Фафнир (`atlas.html#ru_s6bf/fafnir_spawn`) | -2.30 | 1.03 | -38.50 | `fafnir_spawn` |

## ew2_s1 · Влад, Гримнир и Ассатур

Вступление переносит группу к teleport0. После схватки с Владом активируется возрождение move_0. Область checkbox_vlad внизу проверяет падение самого Влада. Игроку нужно перейти к trigger_finish, который запускает бой с Гримниром. После появления Ассатура следуйте подсказке Влада о материализации. Переход на последнюю арену запускает разговор с Ассатуром или его пропуск.

- Возрождение `move_0` (-37.84, 0.50, -90.22)
- По сценарию → ew2_s2 · start0 (`atlas.html#ew2_s2/start0`)

Открыть карту (`atlas.html#ew2_s1`) · Сценарий (`../../../Content/Levels/EndofWorld/ew2_s1.xml`) · Все области и точки (`ew2_s1.tsv`) · Треугольники навигации (`ew2_s1-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Влад из будущего (`atlas.html#ew2_s1/spawn_futurevlad0`) | -36.45 | 0.50 | -76.43 | `spawn_futurevlad0` |
| Влад на первой арене (`atlas.html#ew2_s1/move_vlad0`) | -37.03 | 0.50 | -88.88 | `move_vlad0` |
| Возрождение после Влада (`atlas.html#ew2_s1/move_0`) | -37.84 | 0.50 | -90.22 | `move_0` |
| Вход в бой с Гримниром (`atlas.html#ew2_s1/trigger_finish`) | -43.62 | -5.98 | -128.66 | `trigger_finish` |
| Гримнир (`atlas.html#ew2_s1/grimnir`) | -40.59 | -0.87 | -157.76 | `grimnir` |
| Область падения босса под площадкой (`atlas.html#ew2_s1/checkbox_vlad`) | -38.00 | -10.26 | -112.00 | `checkbox_vlad` |
| Первое появление Влада в бою (`atlas.html#ew2_s1/spawn_vlad0`) | -37.03 | 0.50 | -94.63 | `spawn_vlad0` |
| Перенос группы во вступлении (`atlas.html#ew2_s1/teleport0`) | -37.23 | 0.50 | -70.35 | `teleport0` |
| Позиция до вступления (`atlas.html#ew2_s1/start0`) | -77.45 | -12.19 | -35.97 | `start0` |
| Позиция на второй арене (`atlas.html#ew2_s1/endspawn0`) | -41.28 | 0.47 | -149.38 | `endspawn0` |
| Позиция после пропуска встречи с Владом (`atlas.html#ew2_s1/loop_0`) | -37.23 | 0.50 | -77.17 | `loop_0` |
| Появление Ассатура (`atlas.html#ew2_s1/assatur`) | -40.59 | 0.82 | -162.51 | `assatur` |
| Узкий проход между аренами (`atlas.html#ew2_s1/NavMesh%20%2317`) | -40.00 | 0.29 | -109.00 | `NavMesh #17` |

## ew2_s2 · Последняя арена

Ассатур активируется через шесть секунд. Точка возрождения находится у старта. После победы дождитесь заключительного разговора с Владом. Завершение кампании запускается сценарием.

- Возрождение `start0` (-4.11, 0.00, 0.86)
- По сценарию → Завершение главы

Открыть карту (`atlas.html#ew2_s2`) · Сценарий (`../../../Content/Levels/EndofWorld/ew2_s2.xml`) · Все области и точки (`ew2_s2.tsv`) · Треугольники навигации (`ew2_s2-nav.tsv`)

| Ориентир | X | Y | Z | Метка |
|---|---:|---:|---:|---|
| Ассатур (`atlas.html#ew2_s2/assatur_spawn`) | -4.68 | 0.07 | -10.37 | `assatur_spawn` |
| Влад из будущего (`atlas.html#ew2_s2/spawn_futurevlad`) | 2.00 | 0.00 | -1.88 | `spawn_futurevlad` |
| Восточная позиция босса (`atlas.html#ew2_s2/assatur_move0`) | 6.13 | 0.07 | -9.81 | `assatur_move0` |
| Вход и возрождение (`atlas.html#ew2_s2/start0`) | -4.11 | 0.00 | 0.86 | `start0` |
| Западная позиция босса (`atlas.html#ew2_s2/assatur_move1`) | -11.65 | 0.07 | -9.81 | `assatur_move1` |
| Лось в заключительной сцене (`atlas.html#ew2_s2/poi_moose`) | -5.15 | 0.22 | -3.63 | `poi_moose` |
