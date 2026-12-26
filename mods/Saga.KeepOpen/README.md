# Saga Keep Open

Перекладываете вещи в сундук, случайно нажимаете **E** и теряете открытое окно. Keep Open убирает это закрытие. Можно продолжать сортировку.

**Версия 0.1.0. Только клиент.** Работает с действием взаимодействия, поэтому учитывает переназначенную клавишу. Закрытие через Tab, Esc и штатные кнопки геймпада остаётся прежним. Мод не сортирует, не переносит и не удаляет предметы.

## Установка

1. В отдельном профиле Valheim установите BepInEx. Ориентир для проверки 5.4.2360 из BepInExPack Valheim. Сервер, Jötunn и остальные модули Saga не требуются.
2. При ручной установке перенесите каталог `BepInEx` из ZIP в корень профиля. Если используете менеджер, установите мод только один раз.
3. Откройте сундук, нажмите взаимодействие, затем закройте окно клавишей Tab. Повторите с Esc. Если используете геймпад, проверьте и его.
4. Для отключения выберите `Enabled = false` в секции `InventoryKeys` файла `BepInEx/config/saga.fjord.keepopen.cfg`. Для удаления закройте игру и уберите каталог мода из `BepInEx/plugins`.

Проверена точка изменения в библиотеке игры. Проверка поведения в запущенной игре и совместимости с другими модами инвентаря ещё нужна. Если подходящий вызов отсутствует, мод оставляет штатное управление и пишет предупреждение в лог.

## English

Accidentally pressed Use while sorting a chest? Keep Open leaves the window open. It follows your remapped Use action. Tab, Escape and normal gamepad closing controls remain available. No item sorting or transfers are performed.

Client only. Install BepInExPack Valheim 5.4.2360 and merge the BepInEx folder into a fresh profile, or use a mod manager. No server install, Jötunn or other Saga modules required. Open a chest, press Use, then check Tab and Escape. Set `InventoryKeys / Enabled` to false in `saga.fjord.keepopen.cfg` to disable. Quit the game before removing the plugin. The hook was checked against the installed game assembly. Live input and inventory overhaul compatibility still need testing.

Бесплатный неофициальный мод для Valheim. При создании кода, графики и описания применялся генеративный ИИ.

Free unofficial Valheim mod. Generative AI was used for code, visual identity and page materials. No affiliation with Iron Gate or Coffee Stain.


[MIT](../../LICENSE) · Copyright (c) 2026 Eg0rS.
