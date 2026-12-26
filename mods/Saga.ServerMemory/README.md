# Saga Server Memory

Для владельца выделенного сервера Valheim с тяжёлыми модами. Подготовьте ресурсы заранее на диске и проверьте, как изменилась анонимная память процесса. Клиент ничего не устанавливает.

**Версия 0.1.1.** В комплект входят плагин, загрузчик BepInEx 5 и инструменты подготовки. Игра, чужие бандлы и готовый кэш в комплект не входят. Основные проверки рассчитаны на выделенный сервер Linux.

## Что удалось измерить

На предыдущей сборке этого же алгоритма в Docker под Linux, Valheim 1.0.32 и 198 модулей, средний RssAnon на четырёх запусках составил 8,40 ГиБ без кэша и 6,23 ГиБ с профилем exact. Разница 2,17 ГиБ, около 26%. RssAnon не учитывает файловые страницы. Это не общий расход контейнера и не требование к размеру оперативной памяти.

В том опыте входил один настоящий клиент. В отдельной нагрузочной проверке моделировались восемь направлений пересылки данных. Одновременный бой восьми игроков не измеряли. Результат зависит от модов и способа загрузки бандлов.

**Проверка версии 0.1.1.** В отдельном тесте на Linux без игроков с четырьмя модами анонимная память контейнера составила 2307 МБ без кэша и 1831 МБ с exact. Это один запуск на режим, другая конфигурация и другая метрика. Кэш выдал три бандла без ошибок. Мир сохранился и открылся заново. Вход персонажа в этом тесте не проверяли.

## Подготовка

1. Завершите работу тестового сервера и сохраните резервную копию профиля и мира. Установите Valheim Dedicated Server, BepInEx 5 для Valheim и нужные серверные моды. Для ручной установки объедините папку `BepInEx` из архива с папкой в корне сервера. Сохраните обе DLL, в `patchers` и в `plugins`.
2. Найдите папку `tools/saga-server-bundles` рядом с `Saga.ServerMemory.dll`. В ручной установке она расположена по пути ниже. У менеджера может быть дополнительная папка с именем автора. Запускайте команды **из корня сервера** на машине с Python 3.13 и доступом к его каталогу `BepInEx/plugins`. Для варианта ниже нужна оболочка Linux с модулем venv.
3. Подготовьте новый каталог. Если `ServerBundles` уже существует, используйте новое имя, например `ServerBundles.next`, и при запуске укажите его полный путь в `SAGA_SERVER_BUNDLES`. Сборщик не затирает существующее хранилище.

```sh
set -eu
tools="BepInEx/plugins/Saga.ServerMemory/tools/saga-server-bundles"
python3 -m venv .saga-tools
.saga-tools/bin/python -m pip install -r "$tools/requirements.txt"
.saga-tools/bin/python "$tools/build_store.py" build BepInEx/plugins BepInEx/ServerBundles --profile exact --workers 2
.saga-tools/bin/python "$tools/build_store.py" verify BepInEx/ServerBundles
```

4. Запустите тестовый сервер с доступным каталогом. В журнале найдите `RPMEM store profile=exact` и `RPMEM hooks installed`. Проверьте статистику попаданий, вход клиента, сохранение, остановку и повторное открытие мира. Если запустился только счётчик памяти, проверьте загрузчик в `BepInEx/patchers` и файл `ServerBundles/index.tsv`.
5. Сравните с запуском на копии того же мира с переменной среды `SAGA_SERVER_MEMORY=off`. Она отключает подмену бандлов. Для честного сравнения в обоих запусках укажите `Enabled = false` в секции `Sweep` файла `BepInEx/config/saga.fjord.servermemory.cfg`. Сравнивайте RssAnon после одинакового времени прогрева, следите также за памятью контейнера и подкачкой.

## Режимы и обслуживание

- **exact** перепаковывает контейнеры в блоки LZ4 с сохранением данных. Если подходящей записи нет, остаётся обычная загрузка. Без подготовленного хранилища ожидать ту же экономию нельзя.
- После обновления списка модов заново соберите и проверьте кэш. В контейнере путь к нему должен существовать внутри контейнера. Используйте только файлы, подготовленные из собственных доверенных установок. Не раздавайте кэш другим игрокам.
- Автоочистка по умолчанию разрешена на пустом сервере. `GrowthWithPlayersMiB = 0` отключает плановую очистку при игроках. Оставьте `CloseAfterStart` пустым. Профиль light экспериментальный и в инструкцию для обычной игры не входит.
- Чтобы отключить всё, остановите сервер, уберите обе DLL и вернитесь к предыдущему профилю. Сам по себе флаг `off` не отключает статистику и очистку. Кэш можно отдельно отложить до проверки отката.

## English

**Dedicated server only. No client install.** Install both the preloader patcher and the plugin under BepInEx 5. The manual archive places the Python helper beside the plugin. Run the shell snippet above from the server root after installing the server mods. With a mod manager, adjust the path to the folder containing build_store.py. Use a fresh output directory and verify it before starting the server. Rebuild after mod updates. No game bundles or prebuilt cache are distributed.

Look for `RPMEM store profile=exact` and `RPMEM hooks installed`. A custom store path is set with `SAGA_SERVER_BUNDLES`. Set `SAGA_SERVER_MEMORY=off` for a baseline with bundle substitution disabled. Disable automatic sweeps in the config for both runs. Compare RssAnon on the same world after the same warm-up. Test a client join, save and reopen. Remove both components while the server is stopped to fully disable the mod. Use exact. The light profile is experimental.

Earlier benchmark of the algorithm on Linux, Docker, 198 modules and four runs, before repackaging the public build. Mean RssAnon fell from 8.40 to 6.23 GiB. This is per-process anonymous memory. It excludes file-backed pages. Results vary and eight live players were not tested.

**Version 0.1.1 smoke test.** On a separate Linux server running four other mods and no players, container anonymous memory was 2307 MB with the cache disabled and 1831 MB with exact. One run per mode. The configuration and the metric differ from the earlier benchmark. The cache served three bundles with no misses or failures. The world was saved and reopened. This run did not test a client connection.

Бесплатный неофициальный мод для Valheim. При создании кода, графики и описания применялся генеративный ИИ.

Free unofficial Valheim mod. Generative AI was used for code, visual identity and page materials. No affiliation with Iron Gate or Coffee Stain.


[MIT](../../LICENSE) · Copyright (c) 2026 Eg0rS.
