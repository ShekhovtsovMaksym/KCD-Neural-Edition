# KCD Neural Edition

[English](README.md) | **Русский** | [Français](README.fr.md)

![KCD Neural Edition](docs/branding/banner.png)

[![Платформа: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D6?logo=windows&logoColor=white)](#системные-требования)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](#сборка-из-исходников)
[![Лицензия: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)
[![Статус: alpha](https://img.shields.io/badge/status-0.1.0--alpha.4-orange.svg)](CHANGELOG.md)
[![Последний релиз](https://img.shields.io/github/v/release/ShekhovtsovMaksym/KCD-Neural-Edition?include_prereleases&label=release)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/releases)
[![Сборка](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/build.yml)
[![Тесты](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/tests.yml)

KCD Neural Edition — бесплатный открытый Windows-установщик и менеджер графики для **Kingdom Come: Deliverance
(2018)**. Он помогает устанавливать и настраивать графические модификации сообщества в одном приложении: нативный
NVIDIA DLSS Super Resolution и DLAA для GeForce RTX, а также AMDNR с FSR 4 (и опциональным neural rendering) для
Radeon.

> **Статус: alpha (`0.1.0-alpha.4`).** Это alpha-релиз для тестирования и отзывов сообщества, а не стабильная версия.
> NVIDIA DLSS/DLAA аппаратно проверены на GeForce RTX 3070. AMD-часть установщика аппаратно проверена на Radeon
> RX 9070 (проверка владельцем установщика alpha.3, 2027-01-01) и покрыта программными тестами с реальными
> официальными архивами. Перед установкой прочитайте [таблицу совместимости](#таблица-совместимости).

[Скачать](../../releases) · [Установка](#установка) · [Совместимость](#таблица-совместимости) · [Решение проблем](#решение-проблем) · [Сборка из исходников](#сборка-из-исходников)

![Главный экран KCD Neural Edition](docs/screenshots/dashboard-ru.png)

## Обзор

Kingdom Come: Deliverance работает на CryEngine и DirectX 11 и не имеет встроенных DLSS или FSR. Проекты сообщества
[KCDDLSS](https://github.com/qahtni/kcd1-dlss), [AMDNR](https://github.com/3zwr1/AMD-NR---OptiScaler) и
[OptiScaler](https://github.com/optiscaler/OptiScaler) добавляют современное масштабирование, но ручная настройка
требует правки INI-файлов, подбора версий и проверки контрольных сумм.

KCD Neural Edition делает эту работу за вас:

1. Определяет установленную игру и видеокарту (по vendor/device ID через DXGI, а не только по названию).
2. Выбирает подходящий backend и рекомендованный профиль.
3. Скачивает только официальные компоненты из их GitHub-релизов по вашему запросу, проверяет SHA-256 и размер и
   извлекает только разрешённые файлы.
4. Создаёт резервные копии всего, что заменяет, и применяет изменения транзакционно с журналом упреждающей записи.
   Любая ошибка или отмена откатывают папку игры назад.
5. Проверяет результат и умеет анализировать логи игры, чтобы подтвердить, что апскейлинг действительно работал.
6. Позволяет отменить любое изменение прямо из приложения.

**Чем проект не является:** он не автор DLSS/FSR/neural rendering. Он не содержит сторонних бинарников, нейросетевых
весов или файлов игры и не связан с Warhorse Studios, Deep Silver, NVIDIA, AMD, Intel или авторами компонентов
сообщества. Все заслуги принадлежат им — см. [Credits](#благодарности-credits).

## Возможности

- **Одно приложение для NVIDIA и AMD** — backend выбирается автоматически по vendor/device ID видеокарты.
- **NVIDIA backend:** нативные DLSS Super Resolution и DLAA через KCDDLSS 2.0.5; NGX загружается из установленного
  драйвера NVIDIA. OptiScaler или AMDNR для NVIDIA-профилей не устанавливаются.
- **AMD backend:** AMDNR 0.3.5.8.32 как провайдер, FSR 4.1.2 через мост DX11→DX12 и neural rendering Mochi 0.1.1
  (Before Upscaling, After Upscaling, Foveated) — если вы предоставите собственные веса модели.
- **Frame Generation всегда выключен** — не устанавливается, не извлекается и отклоняется валидацией манифеста.
- **Профили** с совместимостью, относительным качеством/нагрузкой, ограничениями и ожидаемыми разрешениями;
  пользовательские профили можно создавать, дублировать, экспортировать и импортировать со строгой проверкой.
- **Проверяемые загрузки** с закреплёнными версиями, SHA-256, докачкой/повторами/отменой, офлайн-кэшем, импортом
  локального архива и мастером импорта нейромодели (проверка SHA-256, данные никуда не отправляются).
- **Транзакционная установка** со staging, обнаружением конфликтов, проверяемым бэкапом, журналом, откатом и
  восстановлением после сбоя.
- **Обратимость** — удаление убирает только добавленные и неизменённые файлы и восстанавливает существовавшие ранее
  файлы из проверенных бэкапов.
- **Честная диагностика** — *Installed → Configured → Runtime Verified*; DLL на диске никогда не считается работающей.
  Устаревшие логи, записанные до текущей установки, игнорируются.
- **Тёмный WPF-интерфейс** на английском, русском и французском языках плюс скриптовый CLI с JSON-выводом в том же EXE.
- **Опциональная проверка обновлений** — только если вы сами задали ленту; она сообщает и никогда не устанавливает
  ничего автоматически.

## Скриншоты

| Главный экран | Мастер установки |
|---|---|
| ![Главный экран](docs/screenshots/dashboard.png) | ![Мастер установки](docs/screenshots/install-wizard.png) |

| Настройки custom-установки | Профили |
|---|---|
| ![Custom-установка](docs/screenshots/custom-install.png) | ![Профили](docs/screenshots/profiles.png) |

| Компоненты | Диагностика |
|---|---|
| ![Компоненты](docs/screenshots/components.png) | ![Диагностика](docs/screenshots/diagnostics.png) |

| Резервные копии и восстановление | Настройки |
|---|---|
| ![Резервные копии](docs/screenshots/backup-restore.png) | ![Настройки](docs/screenshots/settings.png) |

Локализованные главные экраны: [Русский](docs/screenshots/dashboard-ru.png) · [Français](docs/screenshots/dashboard-fr.png).
Скриншоты сделаны с изолированной демонстрационной папкой игры и каталогом данных; личные пути не показаны.

## Быстрый старт

1. Скачайте `KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe` на странице [Releases](../../releases).
2. Запустите файл. EXE автономный: **устанавливать .NET не нужно**. Windows SmartScreen может предупредить, так как
   alpha-сборка не подписана — сверьте SHA-256 с `SHA256SUMS.txt` перед запуском.
3. Главный экран покажет найденную игру, видеокарту, дисплей и рекомендованный профиль.
4. Нажмите **Quick Install** и подтвердите. Если не хватает весов AMD Neural Rendering, приложение сначала спросит:
   *Install FSR Only*, *Import Neural Model...* или *Cancel*.
5. Запустите игру, откройте **Options → Advanced Graphics** (или оверлей AMDNR клавишей `Insert`) и убедитесь, что
   апскейлинг активен. Затем откройте **Diagnostics** в приложении, чтобы подтвердить состояние по логам игры.

## Системные требования

- Windows 10 x64 (1903 или новее) либо Windows 11 x64.
- Поддерживаемая видеокарта (см. ниже). Права администратора не нужны.
- Kingdom Come: Deliverance (2018) версии 1.9.8. Другие версии по умолчанию блокируются, чтобы не повредить игру.
- Доступ в интернет для загрузки компонентов (каждый архив проверяется по SHA-256). Поддерживаются офлайн-кэш и
  импорт локального архива.
- Для опубликованного EXE установка .NET Runtime не требуется.

## Таблица совместимости

Обозначения статусов:

- **HARDWARE VERIFIED** — проверено на физическом оборудовании именно этой модели; доказательства и их ограничения
  задокументированы.
- **SOFTWARE TESTED** — пройдены автоматические тесты, включая реальные официальные архивы, без заявлений о запуске на
  физической видеокарте.
- **EXPERIMENTAL** — реализовано и ожидается работоспособным, но проектом не проверялось.
- **EXPECTED COMPATIBLE** — вышестоящий компонент поддерживает этот класс оборудования; проект его не тестировал.
- **NOT TESTED** — доказательств пока нет.
- **UNSUPPORTED** — установщик это не предлагает.

### Видеокарты

| Устройство | DLSS Super Resolution | DLAA | FSR 4 | Neural Rendering (Mochi) |
|---|---|---|---|---|
| NVIDIA GeForce RTX 3070 (8 ГБ) | **HARDWARE VERIFIED** (через установщик, главное меню, 1000 кадров за запуск) | **HARDWARE VERIFIED** | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 30 (другие модели) | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 20 | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 40 | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 50 | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED (DLSS 5 NR не предлагается) |
| GeForce GTX 10 / 16 | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED |
| AMD Radeon RX 9070 (16 ГБ, RDNA 4) | UNSUPPORTED | UNSUPPORTED | **HARDWARE VERIFIED** этим установщиком (аппаратная проверка владельцем 2027-01-01) и в прежней эталонной интеграции (только главное меню) | **HARDWARE VERIFIED** этим установщиком (аппаратная проверка владельцем 2027-01-01, нужны свои веса) и в прежней эталонной интеграции (только главное меню) |
| AMD Radeon RX 9000 (другие модели) | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (нужны свои веса) |
| AMD Radeon RX 7000 | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (нужны свои веса) |
| AMD Radeon RX 6000 | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (нужны свои веса) |
| Intel Arc / встроенная графика / старые карты | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED |

Важные ограничения этих данных:

- Результат RTX 3070 относится только к этой карте и не доказывает поддержку всех моделей RTX. Аппаратные запуски
  выполнялись на дисплее 1920×1080 в главном меню (игровые FPS-бенчмарки не заявляются).
- Для Radeon RX 9070 владелец 2027-01-01 подтвердил, что установщик alpha.3 работает на физической RX 9070
  (статус HARDWARE VERIFIED). Исходная графическая модификация и neural rendering также были проверены ранее в
  отдельной эталонной интеграции (только главное меню, дисплей 4K), а backend установщика прошёл программные тесты с
  реальными официальными архивами (3 260 файлов установлено, проверено и удалено). Подробные логи профиля/драйвера
  с RX 9070 в репозитории пока не архивированы.
- Поддержка AMD RX 6000/7000 экспериментальна и проектом не проверялась.
- NVIDIA DLSS 5 Neural Rendering не предоставляется этим проектом ни на одной видеокарте. На RTX 30 он не
  поддерживается; профиль `nvidia-nr-experimental` помечен как неподдерживаемый/неустанавливаемый.

### Технологии на поддерживаемых GPU

| Технология | Где применяется | Статус |
|---|---|---|
| DLSS Super Resolution | NVIDIA RTX 20+ | HARDWARE VERIFIED на RTX 3070; EXPECTED COMPATIBLE на других RTX 20/30/40/50 |
| DLAA | NVIDIA RTX 20+ | HARDWARE VERIFIED на RTX 3070; EXPECTED COMPATIBLE на других RTX 20/30/40/50 |
| FSR 3 | Не предлагается установщиком | UNSUPPORTED |
| FSR 4 (4.1.2 через мост DX11→DX12) | Профили AMD RDNA 2+ | HARDWARE VERIFIED на RX 9070 этим установщиком (проверка владельцем 2027-01-01) и в прежней эталонной интеграции; EXPERIMENTAL на RX 6000/7000 |
| Neural Rendering (Mochi 0.1.1) | Профили AMD RDNA 2+ с весами пользователя | HARDWARE VERIFIED на RX 9070 этим установщиком (проверка владельцем 2027-01-01) и в прежней эталонной интеграции; EXPERIMENTAL на RX 6000/7000 |
| Before Upscaling | Размещение neural rendering (`amd-quality`, `amd-foveated`) | Тот же статус, что у Neural Rendering |
| After Upscaling | Размещение neural rendering (`amd-after-upscaling`) | Тот же статус, что у Neural Rendering |
| Foveated Neural Rendering | Профиль `amd-foveated` | Тот же статус, что у Neural Rendering |

### Поддерживаемые версии игры

| Платформа | Версия | Статус |
|---|---|---|
| Steam (App ID 379430) | 1.9.8, buildid 22623230 | **Supported** |
| GOG | Совместимая с 1.9.8 | Experimental (определяется) |
| Epic Games Store | Совместимая с 1.9.8 (`Bin\Win64MasterMasterEpicPGO`) | Experimental (определяется) |
| Steam / любая | Другие сборки | Unknown — установка блокируется |
| Steam | Kingdom Come: Deliverance II (App ID 1771300) | Unsupported — никогда не затрагивается |

## Установка

**Мастер установки** (боковое меню → Install) проходит шаги: Welcome → Game Detection → Hardware Detection →
Recommended Configuration → Components → Neural Model Import (только AMD neural-профили) → License Information →
Summary → Download & Installation → Finish. Ничего в папке игры не меняется до нажатия Install.

Перед записью движок проверяет игру, совместимость оборудования, запущенные процессы игры, права на запись и свободное
место; разрешает зависимости; скачивает (или берёт из кэша/офлайн/локального импорта); готовит файлы по явным правилам
извлечения; ищет конфликты; создаёт проверенные бэкапы; применяет изменения по журналу; проверяет результат и пишет
манифест установки. Любая ошибка или отмена откатывает всё уже применённое.

Тот же функционал доступен из командной строки встроенной в тот же EXE:

```text
KcdNeuralEdition.exe --detect
KcdNeuralEdition.exe --status
KcdNeuralEdition.exe --diagnose
KcdNeuralEdition.exe --verify
KcdNeuralEdition.exe --list-profiles
KcdNeuralEdition.exe --install
KcdNeuralEdition.exe --install --profile nvidia-dlaa --dry-run
KcdNeuralEdition.exe --profile amd-quality --user-weights "D:\weights"
KcdNeuralEdition.exe --repair
KcdNeuralEdition.exe --backup
KcdNeuralEdition.exe --recover
KcdNeuralEdition.exe --restore
KcdNeuralEdition.exe --uninstall
KcdNeuralEdition.exe --offline --game-path "D:\Games\KingdomComeDeliverance" --json
KcdNeuralEdition.exe --help
```

## Рекомендуемые профили

| ПК | Дисплей | Рекомендуемый профиль | Render → Output | Примечания |
|---|---|---|---|---|
| RTX 3070 / другие RTX 20–40 | 1920×1080 | `nvidia-quality` (NVIDIA-03) | 1280×720 → 1920×1080 | Transformer preset K на RTX 20/30; Frame Generation OFF |
| RTX 20–40 | 1440p / ultrawide | `nvidia-quality` | Оптимальные размеры NGX (оценка до подтверждения в логе) | Переключитесь на Balanced/Performance при нехватке производительности |
| RTX 40/50 | 4K | `nvidia-performance` (рекомендуется при ≥ 4K) или `nvidia-quality` | 1920×1080 → 3840×2160 | DLAA — если есть запас производительности |
| RTX 30/40 | любой | `nvidia-dlaa` (NVIDIA-01) | native → native | Лучшее качество, наибольшая нагрузка |
| Radeon RX 9070 | 4K | `amd-quality` (AMD-02) | 1920×1080 → 3840×2160, NR 100% Before Upscaling | Нужны веса Mochi от пользователя |
| Radeon RX 9070 | 1440p / легче | `amd-foveated` (AMD-03) | NR-работа 1536×832 при render 1080p | Меньше работы neural rendering, чем в полнокадровом режиме |
| Radeon RDNA 2+ | любой | `amd-fsr-only` (AMD-01) | Только FSR 4.1.2 | Веса не требуются |

Приложение никогда не меняет разрешение Windows и не снижает игровые настройки графики. Значения `KCDDLSS.ini`
(например, `Mode`) записывает установщик — править их вручную не нужно.

## NVIDIA DLSS и DLAA

- Компоненты загружаются с официальных источников и проверяются: **KCDDLSS 2.0.5** (The Unlicense; также даёт
  **Ultimate ASI Loader 10.0.2** как `version.dll` и текст лицензии NVIDIA) и **NVIDIA DLSS 310.9.1**
  (`nvngx_dlss.dll`), который скачивается **напрямую из официального GitHub-релиза NVIDIA** `NVIDIA/DLSS` v310.9.1
  (`ngx_dlss_demo_windows.zip`). Копия `nvngx_dlss.dll` из архива KCDDLSS не извлекается, папка `FrameGeneration`
  не извлекается никогда.
- Устанавливаемые файлы: `KCDDLSS.asi`, `nvngx_dlss.dll`, `version.dll`, сгенерированный `KCDDLSS.ini` и тексты лицензий.
- NGX загружается из установленного драйвера NVIDIA (`_nvngx.dll`). Диагностика ожидает строки лога
  `NVSDK_NGX_D3D11_Init_ProjectID: result 0x1` и `CreateFeature … result 0x1`.
- В игре: **Options → Advanced Graphics** — DLSS/Upscaling, Sharpening и DLSS Model (Transformer/CNN). Команда
  `r_DLSSInfo 1` (клавиша консоли слева от `1`) показывает статус в реальном времени.

Технические детали: [docs/08-nvidia-integration.md](docs/08-nvidia-integration.md) и [docs/NVIDIA-SETUP.md](docs/NVIDIA-SETUP.md).

## AMD FSR

- Компоненты: основные файлы **KCDDLSS 2.0.5** из пакета `KCDDLSS-2.0.5-OptiScaler.7z` (извлекаются только
  `KCDDLSS.asi`, `version.dll` и лицензия загрузчика; OptiScaler из этого архива не устанавливается), **AMDNR
  0.3.5.8.32** и компонент **AMDNR Mochi 0.1.1** — всё скачивается по запросу из официальных GitHub-релизов и
  проверяется по SHA-256.
- Схема работы: `KCDDLSS.asi` загружает `AMDNR\OptiScaler.dll`; AMDNR загружает FSR 4.1.2 из своей папки; мост
  DX11→DX12 предоставляет AMDNR. Профили используют FSR 4.1.2 (`Dx11Upscaler = ffx_12`). FSR 3 не предлагается.
- В игре: `Insert` открывает оверлей AMDNR; `Home` включает/выключает neural rendering на лету, если он включён в профиле.
- AMD backend аппаратно проверен на Radeon RX 9070 (проверка владельцем установщика alpha.3, 2027-01-01) и интеграционно
  проверен с реальными официальными архивами — см. [docs/19-amd-hardware-testing.md](docs/19-amd-hardware-testing.md).

Технические детали: [docs/07-amd-integration.md](docs/07-amd-integration.md) и [docs/AMD-SETUP.md](docs/AMD-SETUP.md).

## Neural Rendering

«Neural Rendering» в этом проекте означает две разные вещи:

1. **AMDNR + Mochi 0.1.1 на AMD Radeon** — реализовано и предлагается в профилях `amd-quality`, `amd-after-upscaling`
   и `amd-foveated`. Нужны **ваши собственные** веса Mochi (см. ниже). В прежней эталонной интеграции RX 9070
   (измерения в главном меню, не игровые бенчмарки): Before Upscaling работал при входе 1920×1080, ~7,2 мс GPU;
   After Upscaling при 3840×2160 — ~29,8 мс; Foveated — ~4,6 мс. Mochi 0.1.1 не уменьшает сеть для NR Resolution ниже
   100%, поэтому профили 85%/70% не предлагаются.
2. **NVIDIA DLSS 5 Neural Rendering на GeForce RTX** — **не поддерживается и не распространяется этим проектом.**
   Он рассчитан на оборудование класса RTX 50, требует компонентов NVIDIA, которые проект не размещает, и официально
   не поддерживается на RTX 30. Никакие runtime NVIDIA, зеркала, заглушки или извлечённые веса не предоставляются.

### Before vs After Upscaling

- **Before Upscaling (`amd-quality`, `amd-foveated`)** запускает нейросеть на изображении меньшего разрешения до
  апскейлинга FSR. Это более лёгкий и рекомендуемый вариант по умолчанию.
- **After Upscaling (`amd-after-upscaling`)** запускает сеть в выходном разрешении после апскейлинга. Он тяжелее
  (работа сети в 3840×2160 в прежнем эталонном измерении).

### Foveated Neural Rendering

Профиль `amd-foveated` выполняет Before Upscaling neural rendering на уменьшенной рабочей области (например, 1536×832
при размере рендера 1080p) — примерно на 38% меньше пикселей neural rendering в прежнем эталонном измерении. Он
предназначен для 1440p или случаев, когда полнокадровый neural rendering слишком дорог.

### Импорт нейромодели

Для AMD neural-профилей нужны четыре файла весов `.bin`, которые **не** входят в приложение. Если они у вас уже есть,
используйте **Import Neural Model...** в мастере или `--import-weights <папка>`. Приложение проверяет SHA-256 всех
четырёх файлов и копирует их локально; оно никогда не загружает их в сеть и исключает из диагностики. Если файлов нет,
выберите **Install FSR Only** (или профиль `amd-fsr-only`). См. [docs/09-neural-rendering.md](docs/09-neural-rendering.md).

## Резервное копирование и восстановление

- Перед заменой любого существующего файла установщик создаёт проверенную резервную копию (с проверкой SHA-256).
- Раздел **Backup & Restore** в GUI (или `--backup`, `--restore`, `--list-backups`) позволяет вручную создать снимок
  управляемых файлов игры и восстановить исходное состояние.
- Резервные копии привязаны к пути игры, компьютеру и производителю GPU; восстановление NVIDIA-бэкапа на AMD или
  другом ПК отклоняется по замыслу.
- Если транзакция прервана (сбой, отключение питания, убитый процесс), журнал обнаруживается при следующем запуске и
  автоматически откатывается; `--recover` делает то же явно.

## Удаление

- GUI: **Backup & Restore → Restore original game** (или Dashboard → Uninstall).
- CLI: `KcdNeuralEdition.exe --uninstall` или `--restore` (при необходимости `--backup-id <id>`).

Удаляются только файлы из манифеста установки, всё ещё совпадающие по SHA-256 с установленными. Файлы, существовавшие
до установки, восстанавливаются из проверенных бэкапов. Изменённые вами после установки файлы, другие моды, сохранения
и неизвестные файлы сохраняются и показываются в отчёте. Оригинальные исполняемые файлы игры никогда не изменяются.

## Решение проблем

| Симптом | Что проверить |
|---|---|
| «Game installation not found» | Укажите папку игры явно: `--game-path` или Settings → Game selection. Скопированная отдельно папка `Bin\Win64` отклоняется намеренно. |
| «Conflicting files were found» | Найден неизвестный `version.dll`, `dxgi.dll`, `KCDDLSS.asi` и т. п. Приложение никогда не перезаписывает неизвестные файлы. Подробности: `--install --dry-run`. |
| «Adoption required» | Есть известные файлы KCDDLSS/Ultimate ASI Loader от прежней ручной установки. Подтвердите adoption в GUI или добавьте `--adopt-existing`; сначала создаётся бэкап. |
| Игра запускается, но апскейлинга нет | Запустите `KcdNeuralEdition.exe --diagnose`; проверьте в `KCDDLSS.log` строку `CreateFeature … result 0x1` и выберите режим DLSS/Upscaling в Options → Advanced Graphics. |
| AMD-профиль просит веса | Импортируйте четыре файла `.bin` (проверяются по SHA-256) или используйте `amd-fsr-only`. |
| Диагностика пишет «Installed (configured, not runtime-verified)» | Это нормально сразу после установки. Запустите игру один раз и снова откройте Diagnostics. Если лог старый (до текущей установки), будет «Not tested». |
| Предупреждение SmartScreen | Ожидаемо для неподписанной alpha. Сверьте `SHA256SUMS.txt` из релиза. |
| Хочется увидеть все изменения | Запустите `--verify`; манифест установки открывается из Settings → Application data. |

## Известные проблемы

- NVIDIA DLSS 5 Neural Rendering недоступен на GeForce RTX 30 и не предлагается проектом ни на одной GPU.
- AMD-часть установщика аппаратно проверена на Radeon RX 9070 (проверка владельцем, 2027-01-01); другие модели Radeon
  остаются экспериментальными. Для новых отчётов используйте указания из [docs/HARDWARE-TESTING.md](docs/HARDWARE-TESTING.md).
- KCDDLSS 2.0.5 не поддерживает произвольный пользовательский масштаб рендера DLSS.
- Размеры рендера для разрешений, отличных от 1920×1080, являются оценкой по таблице коэффициентов до подтверждения в логе.
- EXE пока не подписан; Windows SmartScreen может предупреждать.
- Полный список: [docs/17-known-issues.md](docs/17-known-issues.md).

## FAQ

**Это законно / изменяет ли это файлы игры?** Приложение никогда не изменяет `KingdomCome.exe`, `WHGame.dll` и другие
оригинальные файлы игры. Оно добавляет файлы модов рядом с ними и всё восстанавливает при удалении. Сторонние
компоненты скачиваются из их официальных GitHub-релизов только по вашему запросу; веса моделей предоставляете вы. См.
[docs/DISTRIBUTION-POLICY.md](docs/DISTRIBUTION-POLICY.md) и [docs/LICENSE-AUDIT.md](docs/LICENSE-AUDIT.md).

**Включает ли оно Frame Generation?** Нет. Frame Generation отключён политикой во всех профилях и проверяется тестами.

**Будет ли работать с Kingdom Come: Deliverance II?** Нет. Вторая игра определяется и отклоняется.

**Отправляет ли приложение данные куда-либо?** Нет телеметрии, рекламы, регистрации и сервера. Диагностические ZIP
создаются только по нажатию Export, очищаются (имена пользователя/хоста и личные пути заменяются) и никуда не
загружаются.

**Гарантирует ли оно рост FPS?** Нет. Апскейлинг меняет разрешение рендера на производительность; результат зависит от
GPU, CPU, разрешения и настроек. Игровые бенчмарки не заявляются.

**Моего вопроса здесь нет.** Откройте issue с диагностическим отчётом (`KcdNeuralEdition.exe --diagnose --output report.zip`).

## Сборка из исходников

Требования: Windows x64, .NET 10 SDK и по желанию Git. Visual Studio, права администратора и установленная игра для
сборки и 171 автоматических non-GUI тестов не нужны. GUI-тесты (FlaUI) дополнительно требуют рабочий стол, реальные
бинарники игры 1.9.8 для изолированной копии-фикстуры и закэшированный официальный архив `KCDDLSS-2.0.5.7z` и архив NVIDIA DLSS SDK `ngx_dlss_demo_windows-310.9.1.zip`.

```powershell
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1      # окружение, сборка, тесты, следующие шаги
powershell -ExecutionPolicy Bypass -File tools\build.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1            # 171 non-GUI тестов
powershell -ExecutionPolicy Bypass -File tools\test-ui.ps1         # 9 GUI-тестов (при наличии предпосылок)
powershell -ExecutionPolicy Bypass -File tools\publish.ps1         # EXE, portable ZIP, тест-паки, SBOM, SHA256SUMS
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
```

См. [docs/BUILDING-FROM-SOURCE.md](docs/BUILDING-FROM-SOURCE.md), [docs/DEVELOPMENT-SETUP.md](docs/DEVELOPMENT-SETUP.md)
и [AGENTS.md](AGENTS.md) (правила для разработчиков и AI-агентов, продолжающих проект).

## Участие в разработке

Мы рады вкладу — сообщениям об ошибках, отчётам о совместимости, документации, переводам и коду. Сначала прочитайте
[CONTRIBUTING.md](CONTRIBUTING.md), [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md), [SECURITY.md](SECURITY.md) и [AGENTS.md](AGENTS.md).
Никогда не прикрепляйте к issue или pull request файлы игры, сторонние бинарники, веса нейросетей, сохранения, логи с
личными путями или архивы бэкапов. Перед отправкой запустите `tools\test.ps1` и `tools\verify-portability.ps1`.

## Планы

См. [docs/23-roadmap.md](docs/23-roadmap.md). Главное: физическая регрессия на Radeon RX 9070, отчёты сообщества по
RTX 20/40/50 и RDNA 2/3, опциональная подпись кода, дальнейшая локализация и исследование пользовательского масштаба
рендера. Дополнительные runtime добавляются только после лицензионной проверки и аппаратного подтверждения.

## Благодарности (Credits)

KCD Neural Edition существует благодаря этим проектам сообщества и компаниям (это не подразумевает одобрения с их стороны):

- **KCDDLSS** — mrtaxerman ([qahtni/kcd1-dlss](https://github.com/qahtni/kcd1-dlss)), The Unlicense.
- **AMDNR** — 3zwr1 и участники ([3zwr1/AMD-NR---OptiScaler](https://github.com/3zwr1/AMD-NR---OptiScaler)), репозиторий
  GPL-3.0 с дополнительными уведомлениями внутри пакета. Проектом не распространяется.
- **OptiScaler** — команда OptiScaler ([optiscaler/OptiScaler](https://github.com/optiscaler/OptiScaler)), GPL-3.0.
  Используется внутри AMDNR; отдельно этим приложением не устанавливается.
- **Ultimate ASI Loader** — ThirteenAG, MIT.
- **Mochi neural rendering runtime** — mochizuki0323 и проект AMDNR.
- **NVIDIA DLSS / NGX / Streamline** — NVIDIA Corporation, NVIDIA RTX SDKs License / MIT-части.
- **AMD FidelityFX SDK / FSR** — Advanced Micro Devices, Inc., лицензия FidelityFX.
- **Intel XeSS** — Intel Corporation, лицензия Intel XeSS SDK (поставляется внутри AMDNR, не используется на NVIDIA-пути).
- **SharpCompress** — Adam Hathcock и участники, MIT. **.NET** — .NET Foundation и участники, MIT.
- **Kingdom Come: Deliverance** © Warhorse Studios / Deep Silver.

## Лицензии третьих сторон

- Собственный исходный код и документация этого репозитория: **MIT** — см. [LICENSE](LICENSE).
- Сторонние компоненты и уведомления: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md),
  [docs/LICENSE-AUDIT.md](docs/LICENSE-AUDIT.md), [docs/DISTRIBUTION-POLICY.md](docs/DISTRIBUTION-POLICY.md),
  [docs/DEPENDENCIES.md](docs/DEPENDENCIES.md).
- Тексты лицензий для удобства: `licenses/third-party/`.
- В репозитории и в EXE нет сторонних бинарников, архивов, весов моделей или файлов игры. Открытые лицензионные вопросы
  честно записаны в аудите лицензий.

## Отказ от ответственности

KCD Neural Edition — независимый некоммерческий открытый проект. Он не связан с Warhorse Studios, Deep Silver, NVIDIA,
AMD, Intel, Nexus Mods или авторами KCDDLSS, AMDNR, OptiScaler, Mochi, Ultimate ASI Loader и любых других сторонних
компонентов, не спонсируется и не одобряется ими. Все товарные знаки принадлежат их владельцам. ПО предоставляется
«как есть», без гарантий. Используйте на свой риск и храните резервные копии (приложение создаёт их для вас).
