# KCD Neural Edition — комплект регрессионной проверки AMD (Radeon RX 9070)

Этот комплект предназначен для независимой проверки на первом компьютере (Windows x64, Radeon RX 9070, Kingdom Come: Deliverance 1.9.8 Steam), где ранее была подтверждена рабочая конфигурация AMDNR 0.3.5.8.32 + Mochi 0.1.1 + FSR 4.1.2.

Важно: аппаратное тестирование AMD на втором компьютере (RTX 3070) не проводилось. Все проверки AMD в рамках текущего этапа являются **программными/интеграционными** (генерация конфигураций, выбор backend, изоляция AMD/NVIDIA, mock-определение GPU). Этот комплект нужен, чтобы подтвердить поведение установщика на реальной RX 9070.

## Состав комплекта

| Файл | Назначение |
|---|---|
| `KCD-Neural-Edition.exe` | Приложение (GUI + CLI в одном файле, self-contained, .NET 10 не требуется) |
| `START-AMD-TEST.cmd` | Поиск игры и GPU, статус, список профилей, dry-run планы `amd-fsr-only` и `amd-quality`, проверка целостности |
| `COLLECT-RESULTS.cmd` | Сбор статуса, проверки, диагностического ZIP и архив результатов |
| `RESTORE.cmd` | Полный откат: удаление добавленных файлов и восстановление изменённых из проверенной резервной копии |
| `licenses\` | Лицензии и уведомления |

## Порядок проверки

1. Убедитесь, что игра закрыта. Распакуйте комплект в отдельную папку (не в папку игры и не в `Bin\Win64`).
2. Запустите `START-AMD-TEST.cmd` (без аргументов). Скрипт **ничего не меняет** в игре:
   - `--detect` — должен найти игру (Steam 1.9.8, Supported), GPU `AMD Radeon RX 9070`, PCI `0x1002:0x7550`, 16 ГБ VRAM, и предложить профиль `amd-quality` (для 4K) или `amd-foveated`;
   - `--list-profiles` — профили AMD должны быть Supported (RX 9070) / Experimental (прочие Radeon), профили NVIDIA — Unsupported (изоляция backend);
   - `--install --profile amd-fsr-only --dry-run --adopt-existing` — план без изменений: компоненты `kcddlss-amd`, `amdnr-main`, `amdnr-mochi`; существующие файлы AMD Reference (KCDDLSS.asi, version.dll, ...) распознаются как известные и берутся под управление с резервной копией;
   - `--install --profile amd-quality --dry-run --adopt-existing` — то же + пользовательский компонент `mochi-model-weights` (4 `.bin`).
   - Результаты сохраняются в `results\*.json`.
3. Реальная проверка установки (по желанию; изменяет игру, но полностью обратима):
   - Запустите: `START-AMD-TEST.cmd apply "<папка с 4 .bin весами>"`.
   - Веса не входят в комплект и не скачиваются. Это ваши файлы `CC_SILVER_AARDWOLD.bin`, `CC_SILVER_AARDWOLD_OPTIMIZED.bin`, `CC_SILVER_AARDWOLD_OPTIMIZED_INT4.bin`, `CC_SMALL_FP8.bin` (SHA-256 перечислены в `manifests/components.json` внутри исходного репозитория и проверяются приложением). Подойдёт папка `%LOCALAPPDATA%\AMDNR\mochi-0.0.9-models`, если в ней лежат все четыре файла, либо папка, куда вы распакуете `staging\AMDNR\dlssnr-amd\*.bin` из AMD Reference.
   - Приложение скачает официальные архивы KCDDLSS 2.0.5 (OptiScaler-пакет), AMDNR 0.3.5.8.32 и AMDNR-Mochi-0.1.1-component с GitHub, проверит SHA-256, создаст резервную копию существующих файлов и применит `amd-quality`: `KCDDLSS.ini` (`Mode=Performance`, `NgxDll=AMDNR\OptiScaler.dll`, `FrameGeneration=0`) и `AMDNR\OptiScaler.ini` (все управляемые ключи профиля 03 из AMD Reference, комментарии и пользовательские ключи сохраняются).
   - Запустите игру (главное меню), затем закройте её и выполните `COLLECT-RESULTS.cmd`.
   - Ожидаемые признаки: в `KCDDLSS.log` — `NGX provider from KCDDLSS.ini NgxDll: ...AMDNR\OptiScaler.dll`, `CreateFeature ... -> 3840x2160 Performance`, 0 ошибок; в `AMDNR\dlssnr_mochi010.log` — `network CC_SILVER_AARDWOLD ... ACTIVE`, GPU avg около 7,2 мс (главное меню, 4K); в `OptiScaler.log` — `FSR upscaler in use: '4.1.2'`, `[AMDNR-PIPELINE-SNAP] rt=mochi009 ... place=before ... fg=none`.
   - Приложение различает состояния Installed → Configured → Runtime Verified и не объявляет профиль работающим без подтверждения в логах.
4. Откат: `RESTORE.cmd` (подтвердите `y`). Будут удалены только добавленные приложением и неизменённые файлы; ранее существовавшие файлы (включая конфигурацию AMD Reference) восстановятся из резервной копии с проверкой SHA-256. Пользовательские изменения и посторонние моды сохраняются и перечисляются в отчёте. После отката можно запустить игру и убедиться, что прежняя конфигурация работает.

## Ограничения и честные ожидания

- Комплект не заменяет исходный `KCD-NR-Integration`: он не переносит бинарники и веса, а скачивает официальные архивы и берёт веса у пользователя.
- Если на первом компьютере установлен неизвестный `version.dll` или `dxgi.dll`, приложение остановится с конфликтом и ничего не изменит.
- Если автоматическое распознавание игры не сработало, передайте путь явно: `KCD-Neural-Edition.exe --detect --game-path "путь\к\KingdomComeDeliverance"`.
- Сборка диагностического ZIP обезличивает имена пользователя, компьютера и личные пути; веса, бинарники игры и сохранения в архив не включаются.
- Сравнение «до/после» удобно делать по `results\status-before.json`, `results\status-after.json`, `results\dryrun-*.json` и `results\diagnostics-*.zip`.

## Ручные команды (эквивалент скриптов)

```powershell
.\KCD-Neural-Edition.exe --detect
.\KCD-Neural-Edition.exe --status
.\KCD-Neural-Edition.exe --list-profiles --json
.\KCD-Neural-Edition.exe --install --profile amd-quality --dry-run --adopt-existing
.\KCD-Neural-Edition.exe --install --profile amd-quality --adopt-existing --user-weights "D:\weights"
.\KCD-Neural-Edition.exe --diagnose --output results\diagnostics.zip
.\KCD-Neural-Edition.exe --verify
.\KCD-Neural-Edition.exe --restore
```
