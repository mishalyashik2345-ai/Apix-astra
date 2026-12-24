# Apix 0.12.0 — исходный проект

В этом архиве находятся **исходники**, а не готовый EXE: игровой аддон Apix 0.6.7
для WoW Legion 7.3.5 и экспериментальное приложение на .NET 8 / WPF.

```
Apix/ (корень репозитория, плоская структура)
├── Apix.sln, Apix.App.csproj, Apix.Core.csproj, Apix.Core.Tests.csproj
├── App.xaml(.cs), MainWindow.xaml(.cs), Native.cs, TriggerRow.cs, ProfileCard.cs   WPF-окно и Win32-ввод
├── Models.cs, Palette.cs, ExportImporter.cs, PixelLocator.cs, ProfileLibrary.cs    импорт, цвета, профили
├── ProfileStartup.cs, FocusPolicy.cs, ClickSchedule.cs, HotkeySpec.cs, InputPlan.cs, WindowDiscoveryRules.cs, AddonInstaller.cs
├── Utils.lua … Core.lua, Apix.toc            Lua-аддон (встраивается в EXE при сборке)
├── apix.ico, apix.png, hero.jpg              ресурсы окна
├── test_ui_structure.py                      статические проверки XAML/кода
├── test_addon.py / test_addon_lua51.py       Lua 5.1 mock-тесты (нужен `lupa`)
├── Program.cs                                консольные проверки ядра
├── sanitized-export.txt                      обезличенный экспорт для тестов
├── README.md                                 документация Desktop
├── README (1).md                             документация аддона
├── ЗАМЕНЫ.md                                 таблица замен способностей
└── КАК-РЕДАКТИРОВАТЬ.md                      где что менять
```

## Сборка и проверка (Linux/macOS/Windows)

Нужен .NET 8 SDK. WPF собирается кросс-компиляцией (`EnableWindowsTargeting=true`),
но **запускать приложение можно только в Windows** с .NET 8 Desktop Runtime x64.

```bash
dotnet restore Apix.sln
dotnet build   Apix.sln -c Release
dotnet run --project Apix.Core.Tests.csproj -c Release
python3 test_ui_structure.py
python3 -m pip install lupa && python3 test_addon.py
```

Под Windows: `dotnet run --project Apix.App.csproj -c Release`.
Публикация: `dotnet publish Apix.App.csproj -c Release -r win-x64 --self-contained false -o publish`.

CI (`.github/workflows/ci.yml`) выполняет все эти шаги на `ubuntu-latest`.

## Статус проверки

| Проверка | Результат |
|---|---|
| `dotnet build Apix.sln -c Release` | 0 ошибок, 0 предупреждений (`TreatWarningsAsErrors=true`) |
| `Apix.Core.Tests` | проверки импорта, цветов, identity, профилей, установки аддона |
| `test_ui_structure.py` | статические контракты навигации/страниц |
| `test_addon.py` (Lua 5.1 mocks) | OK, включая тесты identity-цветов |

**Не проверялось** (нет Windows/WoW): WPF-окно в рантайме, `SendInput`,
GDI-захват кадра, глобальный хоткей, установка аддона в реальный клиент.
Проверки выполнены логическими тестами ядра, синтетическими кадрами и
статическими контрактами XAML.

## Изменения этой редакции

- **Удалены автовход и обучение экранов** (вместе с переподключением, выбором
  последнего персонажа и хранением учётных данных DPAPI): убраны страница
  «Аккаунты», `LoginUI.cs`, `LoginProfiles.cs`, `LoginCalibrationWindow.cs`,
  `WindowsSecrets.cs`, `CalibrationGeometry.cs`, `ScreenScaling.cs`,
  `ReconnectPolicy.cs` и все соответствующие кнопки/настройки.
- **Identity без конфликтов**: аддон автоматически подбирает непересекающийся
  цвет персонажа (включая случай двух монков одного спека), Desktop при чтении
  кадра выбирает единственный наиболее близкий профиль, а при точном равенстве
  расстояний не угадывает — требуется ручной выбор.
- **Надёжный автовыбор**: повреждённые и задублированные файлы библиотеки больше
  не блокируют выбор валидных профилей; ручное закрепление делает только кнопка
  «Выбрать».
- **Обновлённый интерфейс** в едином тёмном стиле, версия Desktop 0.12.0 /
  аддон 0.6.7.

Часть клавиатурных OEM-клавиш (`MINUS`, `GRAVE`, …) доступна как хоткей, но
**намеренно не отправляется как действие** — `Native.CanSend` и
`TriggerRow.ToTrigger` отклоняют их с явным сообщением. Это решение, а не дефект.

Подробности и ограничения безопасности — в `README.md` и `README (1).md`.
Автоматизация действий может нарушать правила сервера; проверьте их перед использованием.
