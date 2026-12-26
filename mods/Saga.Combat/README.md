# Saga Combat

У тролля поднялась дубина. Отступите в сторону, дайте ему ударить в землю и используйте паузу для ответа. У каменного голема другой замах и другое время восстановления. Противник со щитом может сам встретить вас блоком.

**Версия 0.1.0 для клиента и сервера.** Самостоятельный мод для ближнего боя. Работает отдельно от других модулей Saga.

## Как меняется бой

Мод распознаёт конкретного противника, его оружие и анимацию. Для знакомых сочетаний он добавляет подготовку удара, движения корпуса и звуковые подсказки, а после промаха оставляет окно для ответа. Некоторые противники умеют блокировать и контратаковать.

В таблице 42 профиля восьми типов. В число профилей входят варианты одних и тех же существ и противники из дополнительных модов. Устанавливать их все не нужно. Если соответствующего существа в игре нет, его профиль не используется.

## Установка и проверка

1. В отдельном профиле установите BepInEx для Valheim и Jötunn. Ориентиры для проверки указаны ниже. Поставьте одинаковую версию Saga Combat на сервер и все клиенты.
2. При ручной установке перенесите папку `BepInEx` из архива в корень профиля. При установке менеджером не копируйте файлы второй раз.
3. Проверьте бой с троллем и каменным големом. Если консоль уже включена, команда `saga_rhythm` покажет статистику текущего мира. Команда не создаёт врагов.
4. Настройка `EnemyRhythm / Enabled` находится в `BepInEx/config/saga.fjord.combat.cfg`. Для удаления остановите игру и сервер, удалите каталог мода из `BepInEx/plugins` на обеих сторонах.

Для тестового профиля выбраны BepInExPack Valheim 5.4.2360 и Jötunn 2.30.3. Моды, меняющие те же атаки, блоки и анимации, проверяйте отдельно. Переупакованная версия прошла тесты логики, полноценный сетевой бой в этой редакции ещё не проверен.

## English

Read the wind-up, sidestep the blow and counter while the enemy recovers. Certain shield users can guard and counterattack. The 42 profiles span eight fighting styles, including variants and optional mod creatures. Profiles activate for matching enemies and moves. This mod does not add the creatures themselves.

Install BepInExPack Valheim 5.4.2360 and Jötunn 2.30.3, then install the same Saga Combat version on every client and the server. For manual installation merge the BepInEx folder into a fresh profile. Test against a troll and a stone golem. `saga_rhythm` prints statistics in the game console. Remove the plugin on all peers while offline. No other Saga modules required. Other combat overhauls and live multiplayer need separate testing.

Бесплатный неофициальный мод для Valheim. При создании кода, графики и описания применялся генеративный ИИ.

Free unofficial Valheim mod. Generative AI was used for code, visual identity and page materials. No affiliation with Iron Gate or Coffee Stain.


[MIT](../../LICENSE) · Copyright (c) 2026 Eg0rS.
