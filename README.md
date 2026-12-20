# DesktopIconToggle

> **[🇷🇺 Русский](#-русский)** | **[🇬🇧 English](#-english)**

[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-0078D6?style=flat-square&logo=windows)](https://github.com/Plauz0/DesktopIconToggle/releases/latest)
[![Language](https://img.shields.io/badge/C%23-Win32%20API-239120?style=flat-square)](Program.cs)
[![Idle CPU](https://img.shields.io/badge/Idle%20CPU-0%25-00c853?style=flat-square)](#)
[![License](https://img.shields.io/badge/License-MIT-yellow?style=flat-square)](LICENSE)

---

## 🇷🇺 Русский

**DesktopIconToggle** — сверхлёгкая нативная утилита для Windows (C# + прямой Win32 API, **~40 КБ**), которая скрывает значки рабочего стола и плавно показывает их по клику на пустую область, оставляя рабочий стол чистым с **0% нагрузки на CPU в простое**.

### Возможности
- **Скрытие и показ по клику:** клик по пустому месту рабочего стола плавно показывает или скрывает иконки (не мешает перетаскиванию, выделению рамкой, переименованию и контекстному меню).
- **Автоскрытие:**
  - при переключении на любое другое окно;
  - по таймеру бездействия (`Выкл.`, `5`, `10`, `15`, `30` секунд).
- **Анимации клика (в стиле Apple):**
  - **Apple Liquid Glass** (белое стекло),
  - **Акцентный цвет Windows**,
  - **Минималистичная точка**;
  - опциональный режим **«Анимация ЛКМ во всех окнах»**;
  - **Game Mode:** автоматическое отключение анимаций в играх и полноэкранных приложениях;
  - поддержка **Per-Monitor DPI v2** и пула из 3 одновременных анимаций.
- **0% CPU в простое:** событийная архитектура (Win32 hooks + message loop), все таймеры полностью останавливаются в режиме ожидания, встроенный тримминг памяти.
- **Удобство и надёжность:** иконка в системном трее (активный режим / пауза), автовосстановление при перезапуске `explorer.exe`, защита от двойного запуска (`Mutex`), сохранение настроек в реестре (`HKCU\Software\DesktopIconToggle`), опция **Автозапуск с Windows** и автоматический возврат значков при выходе.

### Скачивание и запуск
1. Скачайте готовый портативный файл **`DesktopIconToggle.exe`** со страницы [Releases](https://github.com/Plauz0/DesktopIconToggle/releases/latest).
2. Запустите `DesktopIconToggle.exe` — установка и дополнительные зависимости не требуются.
3. Все параметры и автозапуск настраиваются через правый клик по иконке в системном трее.

### Сборка из исходников
Никаких сторонних SDK или NuGet-пакетов не требуется — используется встроенный в Windows компилятор `.NET Framework 4.x` (`csc.exe`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Скрипт при необходимости сгенерирует иконки (`make_icon.ps1`) и соберёт `DesktopIconToggle.exe` в корне папки.

---

## 🇬🇧 English

**DesktopIconToggle** is an ultra-lightweight native Windows tray utility (pure C# + Win32 API, **~40 KB**) that keeps your desktop clean by hiding desktop icons and smoothly revealing them on an empty desktop click — with **0% idle CPU usage**.

### Features
- **Click-to-Toggle Desktop Icons:** clicking an empty area of the desktop smoothly fades icons in or out without interfering with drag-and-drop, selection boxes, icon renaming, or context menus.
- **Smart Auto-Hide:**
  - automatically hide icons when switching to another window;
  - optional inactivity timer (`Off`, `5s`, `10s`, `15s`, `30s`).
- **Apple-Inspired Click Animations:**
  - **Apple Liquid Glass**,
  - **Windows Accent Color**,
  - **Minimal Dot**;
  - optional **Global LMB Ripple** across all windows;
  - **Game Mode Auto-Suppress:** automatically pauses click animations in fullscreen apps and games;
  - **Per-Monitor DPI v2** aware with a 3-slot concurrent ripple pool.
- **0% Idle CPU:** pure event-driven Win32 message loop — all internal timers stop when idle, plus startup working-set trimming.
- **Polished System Integration:** active & paused tray icons, automatic recovery after `explorer.exe` restarts, single-instance `Mutex`, persistent settings in `HKCU\Software\DesktopIconToggle`, **Start with Windows** toggle, and clean icon restoration on exit.

### Download & Usage
1. Download the standalone portable **`DesktopIconToggle.exe`** from [Releases](https://github.com/Plauz0/DesktopIconToggle/releases/latest).
2. Run `DesktopIconToggle.exe` — no installation or runtime downloads required.
3. Right-click the tray icon to configure behavior, animation theme, auto-hide timer, and Windows autostart.

### Build from Source
No external SDKs or packages are required — it compiles directly with Windows' built-in `.NET Framework 4.x` compiler (`csc.exe`):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This generates `app.ico` / `app_paused.ico` (via `make_icon.ps1`) if missing and outputs `DesktopIconToggle.exe`.

---

### Author
**Artyom Kraynov (`Plauz0`)** — [Portfolio](https://plauz0.github.io/bio/) · [GitHub](https://github.com/Plauz0) · [Telegram](https://t.me/stapblu)
