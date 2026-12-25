# Claude Meter

A small gothic bar for Windows 10 and 11 that shows how much of your Claude plan is left.

![The bar, with sample numbers](picture.png)

![Shrunk to the taskbar, with sample numbers](tray.png)

## Install

1. Download **ClaudeMeterSetup.exe** from the [latest release](https://github.com/naruio67-creator/claude-meter/releases/latest) and open it.
2. Windows may warn that it doesn't know the app, because it is not signed. Choose **More info**, then **Run anyway**.
3. Click the bar and follow the two setup steps: install Claude Code, then sign in to Claude in your browser.

Don't want to install it? **ClaudeMeter.exe** on the same page runs on its own from any folder.

You need a paid Claude plan.

## Use

- Drag the bar to move it. Click it to switch between full and small.
- Click the purity seal, or right-click, for settings: themes, alerts, percent used or left, start with Windows, updates.
- The ×, or **Shrink to tray** in the right-click menu, turns the bar into a small plate on your taskbar with your session and weekly numbers. Point at it for the reset times, drag it sideways to move it, click it to open the full bar.
- It refreshes by itself every 2 minutes. Choose 1, 2, 5 or 15 under **Refresh by itself**.

## Themes

Right-click and choose **Themes...** Each one has its own dial, emblem, plate pattern and colours, and the change shows at once.

![All eight themes, with sample numbers](themes.png)

| Theme | Look |
| --- | --- |
| Imperium | Black iron, brass and bone |
| Ultramarines | Cobalt, gold and laurels |
| Blood Angels | Crimson, gold and spilled blood |
| Dark Angels | Forest green, bone and secrets |
| Space Wolves | Fenrisian ice, steel and fangs |
| Adeptus Mechanicus | Martian rust, copper and code |
| Adepta Sororitas | Black lacquer, ivory and roses |
| Astra Militarum | Olive drab, steel and lasguns |

All the artwork is original and drawn in code (`Themes.cs`).

## Alerts

Choose **Alerts...** to set two warning points each for the 5-hour session limit and the weekly limit. Claude has no daily limit to warn about.

## Where the numbers come from

Every 2 minutes, unless you choose otherwise, the app asks [Claude Code](https://code.claude.com/docs) for its `/usage` report, which uses no tokens. Claude Code holds the sign-in. This app never sees your password or token, and it sends your usage nowhere. Anthropic marks the report's format as experimental, so a Claude Code update could break the bar until this app is updated.

The app also asks GitHub whether a newer version exists. You can turn that off.

## Publish a new version

On the [new release page](https://github.com/naruio67-creator/claude-meter/releases/new), type a new tag such as `v0.0.2` and publish. GitHub then builds the app on Windows, checks it and adds the downloads. Installed copies then offer the update.

## Credits

Fonts: Cinzel and Share Tech Mono, both under the SIL Open Font License (see `fonts`). An unofficial fan project, not affiliated with Anthropic or Games Workshop. Warhammer 40,000 and its faction names belong to Games Workshop.
