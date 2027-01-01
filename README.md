# TallyPane

A quiet time tracker that lives on your Windows desktop. Named timers, one running at a time, a calendar, an Excel log, and no internet connection at all.

![The TallyPane widget with six timers](docs/widget.png)

The widget sits on the desktop, underneath your windows, so it never covers your work. Press **Start** and the day's total for that timer keeps growing. Press **Pause**, come back an hour later, and it picks up where it left off. At midnight every timer starts again from zero, and the finished day goes into the calendar.

## Features

- **Up to nine timers** with any names you like. Starting one pauses the others, so an hour is never counted twice.
- **One total per day.** Every session on the same day adds up.
- **Calendar** with the time for each day, monthly totals, and manual corrections for the day you forgot to press Pause.
- **Excel log** with daily, weekly and monthly sheets, updated automatically.
- **Sleep aware.** When the computer sleeps or shuts down, the timer pauses. It never resumes by itself.
- **Private.** Everything stays in the program's own folder. The program has no network code.
- **Light.** One small exe, nothing to install, and next to no CPU use while no timer runs.
- **English and Ukrainian** interface.

## Getting started

You need Windows 11, or Windows 10 version 1803 or later.

1. Create a folder for the program, for example `C:\Tools\TallyPane`. Avoid `Program Files`, because the program saves your data next to itself and cannot write there.
2. Download [`TallyPane.exe`](TallyPane.exe) into that folder and run it.
3. The widget appears in the top right corner of the desktop with a single timer named *Timer*. Rename it or add your own.

The exe is not code-signed, so Windows may show a SmartScreen warning the first time. Choose **More info**, then **Run anyway**, or [build it yourself](#building).

## Using it

| To do this | Do that |
| --- | --- |
| Add a timer | Press **+** on the widget |
| Rename, delete or erase a timer | Right-click its tile |
| Move the widget | Drag it by any spot that is not a button |
| See it when windows cover it | Press Win+D |
| Hide it or bring it back | Press **–** to hide it, click the tray icon to show it |
| Start or pause without the widget | Right-click the tray icon and pick a timer |
| Correct the time | Open the calendar, pick a day, press **Edit time** |
| Change the language | Tray icon → **Language** |
| Start it with Windows | Tray icon → **Start with Windows** |

![The calendar with a selected day](docs/calendar.png)

### Deleting and erasing

**Delete** takes a timer off the widget but keeps its time in the calendar and in Excel. Add a timer with the same name later and it continues the same history. **Erase with history** removes the timer and all its time for good.

## The Excel log

`TallyPane.xlsx` has three sheets:

- **Daily**: one row per day with work, one column per timer.
- **Weekly**: totals per week, Monday to Sunday.
- **Monthly**: totals per calendar month.

The workbook is always in English, and your timer names appear exactly as you typed them. Columns of deleted timers stay, with a gray title.

The program rebuilds this file from its own data, so changes made in Excel are overwritten. Correct times in the calendar instead. If the workbook is open in Excel, it updates after you close it.

## Your data

The program creates these files next to the exe:

| File | What it is |
| --- | --- |
| `data/time-data.txt` | Your timers and times, in plain text |
| `data/time-data.txt.bak` | The previous copy, used if the main file is damaged |
| `data/settings.txt` | Widget position and language |
| `TallyPane.xlsx` | The Excel log |
| `error-log.txt` | Appears only if something goes wrong |

While a timer runs, the data file is saved every 30 seconds, so a crash costs you half a minute at most.

**Moving to another folder or computer:** exit the program from the tray, move the exe together with the `data` folder, and start it again.

**Uninstalling:** turn off **Start with Windows**, exit from the tray, and delete the folder. The program writes nothing to the registry. The only thing it can create outside its folder is the startup shortcut.

## Building

The program is written in C# for the .NET Framework that ships with Windows, with no third-party libraries.

**On Windows**, with the [.NET SDK](https://dotnet.microsoft.com/download) installed:

```
dotnet build src -c Release
```

The result is `src\bin\Release\net472\TallyPane.exe`.

**On Linux**, `src/build.sh` builds `TallyPane.exe` in the repository root. The packages it needs are listed at the top of the script.

| File | Contents |
| --- | --- |
| `Core.cs` | Timers, days, the data file |
| `Widget.cs` | The window on the desktop |
| `CalendarWindow.cs`, `Dialog.cs` | The calendar and the small dialogs |
| `Excel.cs` | The workbook writer |
| `Program.cs`, `Settings.cs` | Startup, tray, saving, settings |
| `Native.cs`, `Theme.cs` | Windows calls, colors and fonts |
| `Lang.cs` | Translations |

To add a language, add its code, name and dictionary in `Lang.cs`.

## How it was made

This program was written entirely by Claude Opus 5.6, an AI model by Anthropic, from the author's ideas and decisions.

## License

[MIT](LICENSE)
