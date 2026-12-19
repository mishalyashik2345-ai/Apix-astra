# Apix 0.11.3 — исходный проект

В этом архиве находятся **исходники**, а не готовый EXE: игровой аддон Apix 0.6.6
для WoW Legion 7.3.5 и экспериментальное приложение `Desktop/` на .NET 8 / WPF.

```
Apix/
├── Addon/Apix/            Lua-аддон (встраивается в EXE при сборке)
├── Desktop/
│   ├── Apix.sln
│   ├── Apix.Core/         импорт, цвета, профили, планировщик ввода, установка аддона
│   ├── Apix.App/          WPF-окно, Win32-ввод, DPAPI, хоткей, обучение экранов
│   ├── Apix.Core.Tests/   консольные проверки ядра
│   ├── tests/             статические проверки XAML/кода
│   └── fixtures/          обезличенный экспорт для тестов
├── tests/                 Lua 5.1 mock-тесты (нужен `lupa`)
├── README.md              документация проекта
├── ЗАМЕНЫ.md              таблица замен способностей
└── КАК-РЕДАКТИРОВАТЬ.md  где что менять
```

## Сборка и проверка (Linux/macOS/Windows)

Нужен .NET 8 SDK. WPF собирается кросс-компиляцией (`EnableWindowsTargeting=true`),
но **запускать приложение можно только в Windows** с .NET 8 Desktop Runtime x64.

```bash
dotnet restore Apix/Desktop/Apix.sln
dotnet build   Apix/Desktop/Apix.sln -c Release
dotnet run --project Apix/Desktop/Apix.Core.Tests/Apix.Core.Tests.csproj -c Release
python3 Apix/Desktop/tests/test_ui_structure.py
python3 -m pip install lupa && python3 Apix/tests/test_addon.py
```

Под Windows: `dotnet run --project Apix/Desktop/Apix.App/Apix.App.csproj -c Release`.
Публикация: `dotnet publish Apix/Desktop/Apix.App/Apix.App.csproj -c Release -r win-x64 --self-contained false -o publish`.

CI (`.github/workflows/ci.yml`) выполняет все эти шаги на `ubuntu-latest`.

## Статус проверки

| Проверка | Результат |
|---|---|
| `dotnet build Apix.sln -c Release` | 0 ошибок, 0 предупреждений (`TreatWarningsAsErrors=true`) |
| `Apix.Core.Tests` | **207/207 проверок** |
| `test_ui_structure.py` | **6/6 статических контрактов** |
| `test_addon.py` (Lua 5.1 mocks) | OK |

**Не проверялось** (нет Windows/WoW): WPF-окно в рантайме, `SendInput`, DPAPI,
GDI-захват кадра, глобальный хоткей, установка аддона в реальный клиент, автовход,
переподключение и вход последним персонажем. Новые функции проверены только
логическими тестами ядра, синтетическими кадрами и статическими контрактами XAML.

## Новые возможности этой редакции

- **Автопереподключение** (opt-in): после потери сигнала identity ввод
  останавливается, затем выполняется обычный автовход с сохранёнными DPAPI-данными.
  Лимит попыток, паузы, отмена `Ctrl+F12`, без обхода кодов/CAPTCHA.
- **Выбор последнего персонажа** (opt-in): третий обучаемый экран с проверкой
  уникального образца; персонажа выбирает сам клиент.
- **Обучение независимо от размера окна**: нормализованные координаты,
  расширенный набор масштабов и двухэтапный поиск образца; клик без совпадения
  образца по-прежнему запрещён.
- Возобновление ввода после переподключения — отдельный флажок, по умолчанию выключен.

Все режимы экспериментальны и не проверены в реальном Windows/WoW. Подробности:
`Apix/Desktop/README.md` и `НОВЫЕ-ФУНКЦИИ.md`.

Часть клавиатурных OEM-клавиш (`MINUS`, `GRAVE`, …) доступна как хоткей, но
**намеренно не отправляется как действие** — `Native.CanSend` и
`TriggerRow.ToTrigger` отклоняют их с явным сообщением. Это решение, а не дефект.

Подробности и ограничения безопасности — в `Apix/README.md` и
`Apix/Desktop/README.md`. Автоматизация действий может нарушать правила сервера;
проверьте их перед использованием.
