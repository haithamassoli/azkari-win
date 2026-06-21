# Azkari (أذكاري)

A tiny **Windows** tray app that pops a remembrance (ذِكر) into the screen corner at a set
interval. Ships with authentic adhkar; add / edit / delete your own. **C# + WPF, zero NuGet
dependencies** (tray via in-box WinForms `NotifyIcon`, JSON via `System.Text.Json`, startup via
the registry, chime via `SystemSounds`).

> Note: this must be **built and run on Windows** (.NET SDK 8 or newer). It cannot compile on
> macOS/Linux because WPF is Windows-only.

## Build & run

```bash
dotnet run                 # launches into the system tray
dotnet run -- --selftest   # runs the logic self-checks, prints PASS/FAIL (run from a terminal)
```

Single self-contained .exe:

```bash
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## Use

- **Tray menu** (right-click): إظهار الآن (show now) · إدارة الأذكار (manage) · إيقاف مؤقت/استئناف
  (pause/resume) · التشغيل عند بدء Windows (run at startup) · خروج (exit). Double-click = show now.
- **Popup**: tap the text or the chip to count (tasbih) · ↻ next · ✕ close. It auto-fades after a
  few seconds; hover to keep it open.
- **Manage window**: edit the list, and set interval, popup duration, sound, whether translation
  and the count chip appear in the popup, startup, and the morning/evening hour windows used to
  choose the right adhkar by time of day.

## Where data lives

Editable JSON under `%AppData%\Azkari\`:

- `azkar.json` — your list (delete it to restore the built-in set)
- `settings.json` — interval, sound, time windows, etc.

## Files

| File | Purpose |
|------|---------|
| `App.xaml(.cs)` | entry point: single-instance, tray icon + menu, scheduler timer |
| `PopupWindow.xaml(.cs)` | corner popup: slide/fade, RTL text, next/close, tasbih |
| `ManagerWindow.xaml(.cs)` | tabbed editor: azkar list + settings |
| `Data.cs` | models, JSON store, category picker, startup registry, `--selftest` |
| `azkar.seed.json` | built-in adhkar (embedded, copied on first run) |
