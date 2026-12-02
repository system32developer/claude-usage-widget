# Claude Usage Widget

A Windows 11 taskbar widget that shows your Claude Code usage: the current session (5-hour window) and the weekly limit, each with its percentage and the time left until it resets. A small 3D mascot reacts to how much you have used.

![Widget on the taskbar](docs/img/widget.png)

## Install

1. Download `ClaudeUsageWidget-Setup.exe` from the [latest release](../../releases/latest).
2. Run it and pick your language (English is the default). No admin rights needed.
3. The installer looks for your Claude Code folder. If it finds it, it saves the path; if not, it asks you to select it. You can skip that step and set it later in Settings.

The widget starts with Windows and sits at the bottom left of the taskbar. The installer is not code-signed, so Windows SmartScreen may show a warning the first time.

**Requirements:** Windows 11, and Claude Code signed in on this PC (the widget reads its `.credentials.json`).

## Use

- **Right-click the widget** or the tray icon for Settings and Exit. Double-click the tray icon to open Settings.
- **Hover the widget** for the reset times of each limit.
- The tray icon may be inside the hidden icons flyout.

![Settings, Home](docs/img/settings-home.png)

Settings has three pages:

| Page | Options |
| --- | --- |
| Home | Live session and weekly usage with reset times, version, check for updates |
| Widget | Show or hide the mascot, flip it, show reset time next to the percentage, show both bars or only session or only weekly |
| System | Start with Windows, language, open the language folder, Claude folder (automatic or chosen by hand) |

| Widget | System |
| --- | --- |
| ![Widget page](docs/img/settings-widget.png) | ![System page](docs/img/settings-system.png) |

## Mascot

The expression follows your usage. Each one has six different animations, picked at random.

| Expression | When |
| --- | --- |
| Happy | session under 20% |
| Neutral | session 20 to 50% |
| Sweating | session 50 to 80% |
| Scared | session 80 to 99% |
| Asleep | session at 100% |
| Dead | weekly at 100% (overrides the others) |

![Mascot expressions](docs/img/expressions.png)

## How it works

- It reads the OAuth token from Claude Code's configuration folder (`CLAUDE_CONFIG_DIR`, then `~/.claude`, then a WSL distro, or the folder you choose) and asks Anthropic's usage endpoint for the real percentages.
- It refreshes when Claude Code writes to its logs (at most every 20 seconds) and every 60 seconds otherwise. If the server answers "too many requests" it waits longer and keeps showing the last reading.
- The last good reading is saved in `%AppData%\ClaudeUsageWidget\last-usage.json`, so numbers show right away on startup. They are dimmed when they are over 5 minutes old.
- If Claude Code's access token has expired and Claude Code is not running to renew it, the widget renews it the same way Claude Code does and writes the new token back to the same file (only when it has really expired, never while Claude Code is changing the file). You can turn this off in Settings, System, "Renew Claude sign-in automatically".
- The token is never logged and only sent to Anthropic.
- The text color follows the real color of the taskbar, read from a few pixels next to the widget every few seconds, so it also works with tools that make the taskbar transparent or colored, such as Windhawk.

The usage endpoint is not an official, documented API. It can change or stop working without notice.

## Languages

English, Spanish, Simplified Chinese, Hindi, Arabic, Portuguese, French, Russian, German and Japanese are built in.

To add another one, open Settings, System, **Open language folder**. Copy `_template.json` to a new file such as `it.json`, set `_name` and translate the values. Missing keys fall back to English. Set `"_rtl": "true"` for right-to-left languages. The new language shows up in the language list.

## Updates

The app checks the latest GitHub release every 6 hours and from Settings, Home. If there is a newer version it downloads the installer from this repository, verifies its hash and installs it silently. Your settings in `%AppData%\ClaudeUsageWidget` are kept.

## Build

The project builds and tests on every push with GitHub Actions. Pushing a tag like `v1.0.1` also builds the installer and publishes a release with it.

You need the .NET 8 SDK.

```powershell
dotnet build
dotnet test
```

To build the installer, install [Inno Setup 6](https://jrsoftware.org/isdl.php) and run:

```powershell
build\pack.ps1 -Version 1.0.0
```

The installer is written to `dist\ClaudeUsageWidget-Setup.exe`. The wizard is available in all 10 languages. The Simplified Chinese and Hindi wizard translations come from the Inno Setup project and live in `build/languages/` (the Hindi one is an unofficial translation by Him Prasad Gautam).

The mascot sprites are rendered with three.js: `node tools/render-mascot/render.mjs` (needs Chrome).

## License

[PolyForm Noncommercial 1.0.0](LICENSE). You can use, modify and share this project for any noncommercial purpose, as long as the license notice stays with it. You cannot sell it or use it, or parts of its code, in a commercial product or service. This is not an open source license in the OSI sense.

## Credits

The taskbar widget approach follows [FluentFlyout](https://github.com/unchihugo/FluentFlyout). UI built with [WPF-UI](https://github.com/lepoco/wpfui).
