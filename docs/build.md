# Build and test

Requirements include Python 3.13, the .NET 8 SDK or newer with a net8.0 test runtime, a Valheim client with BepInEx 5 for client-side builds, and Linux dedicated server assemblies for Server Memory. Combat looks for Jotunn.dll under `BepInEx/plugins/Jotunn`. Point `--loader` at BepInEx/core if the Linux server libraries and loader are separate.

Set VALHEIM_DIR to the client directory, VALHEIM_SERVER_DIR to the Linux dedicated server root and optionally VALHEIM_LOADER to the server's BepInEx/core directory. Alternatively use `--client`, `--server`, `--loader`. Run from this repository's root in a Python virtual environment.

```sh
python -m pip install -r tools/saga-server-bundles/requirements-dev.txt
python tools/build.py --test
python tools/package.py
```

For development you can select a single module.

```sh
python tools/build.py --only KeepOpen --test
python tools/build.py --only Combat --test
python tools/build.py --only ServerMemory --test
```

The package command needs all four DLLs. It produces three manual archives, three Thunderstore packages and checksums under build/packages. Server Memory has a preloader and a plugin. The build reads local references, writes outside game installations and does not upload anything. The optional `--nuget-source` points to an offline package directory. The packager accepts `--website` and `--media` for a project URL and an optional public, versioned HTTPS media base containing covers. Without a media URL the package uses its own icon.

## По-русски

Соберите плагины на своих библиотеках клиента и сервера. Для Keep Open и Combat нужен каталог с valheim_Data, для Server Memory каталог с valheim_server_Data. Задайте пути через переменные окружения, перечисленные выше, либо параметры командной строки. Скрипт не копирует ничего в игру. Результат по умолчанию попадает в build.

При включении `--test` проверяются методы боевой системы, две операции чтения и сброса действия Use, тесты логики боя, управления памятью и сборщика кэша. Проверка точек подключения читает метаданные игры. Она не воспроизводит действия игрока. Для упаковки сначала соберите все три мода. Отдельно выполните [проверки в игре](playtest.md).
