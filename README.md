# Claude Meter

> **Claude Meter is a part of [Hey Claude](https://github.com/naruio67-creator/Hey-Claude) now.** One app with both in it: say "Hey Claude" and talk or type, and see how much of your plan is left. All the themes from here are in it, and 50 new ones.
>
> Get it from the [latest release of Hey Claude](https://github.com/naruio67-creator/Hey-Claude/releases/latest). If you have Claude Meter already, Hey Claude offers to move it in. Your warnings, projects and other settings come along.

A small themed bar for Windows 10 and 11 that shows how much of your Claude plan is left.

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
- Click the charm hanging from the bar (a purity seal in most themes), or right-click, for settings: themes, transparency, alerts, percent used or left, start with Windows, updates.
- The ×, or **Shrink to tray** in the right-click menu, or dragging the bar onto the taskbar, turns it into a small plate on your taskbar with your session and weekly numbers. Point at it for the reset times, drag it sideways to move it, click it to open the full bar.
- It refreshes by itself every 2 minutes. Choose 1, 2, 5 or 15 under **Refresh by itself**.

## Themes

Right-click and choose **Themes...** There are 22, on three pages. Each one has its own dial, emblem, plate pattern and colours, and the change shows at once.

### Imperium

![The eight Imperium themes, with sample numbers](themes.png)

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

### More 40K

![Seven more Warhammer 40,000 themes, with sample numbers](themes-40k.png)

| Theme | Look |
| --- | --- |
| Imperial Fists | Yellow plate and siege walls |
| Black Templars | Black plate, white crosses, chains |
| Salamanders | Drake scales and forge fire |
| Adeptus Custodes | Auramite gold and crimson plumes |
| Necrons | Living metal and gauss light |
| Orks | Scrap, dags and red paint |
| Chaos | Black iron cracked by the warp |

### Anime

![Seven anime themes, with sample numbers](themes-anime.png)

| Theme | Look |
| --- | --- |
| Hidden Leaf | Naruto: orange, steel and wind |
| Super Saiyan | Dragon Ball: golden aura, star orb |
| Straw Hat | One Piece: open sea and a grin |
| Survey Corps | Attack on Titan: walls and wings |
| Demon Slayer | Checked haori and a fox mask |
| Cursed Energy | Jujutsu Kaisen: ink and a blue eye |
| Unit-01 | Evangelion: violet armour, neon green |

All the artwork is drawn in code for this app (`Themes.cs`, `ThemesWarhammer.cs`, `ThemesAnime.cs` and `Motion.cs`). None of it is copied from a game or a show.

### Moving themes

Every theme has its own animation, which runs behind the numbers: leaves blow through Hidden Leaf, snow falls on the Space Wolves, blood drips for the Blood Angels.

![Six themes in motion, with sample numbers](motion.gif)

The animation rests while the meter is hidden, while something fills the screen, and while the PC is locked. To turn it off, right-click and untick **Animate the theme**.

### A new theme every few hours

In **Themes...**, tick **Next theme every** and set the hours, from 1 to 48. The meter then goes through all 22 themes in turn. Picking one yourself starts the count again.

## Transparency

Right-click and choose **Transparency...** The full bar, the small bar and the taskbar plate each have their own slider, and the meter follows as you drag.

![The small bar and the taskbar plate at 0, 50 and 100 percent](transparency.png)

With **Keep the numbers solid** ticked, only the plate fades and the numbers stay easy to read, even at 100%. Untick it to fade everything together.

## Projects and chats

The meter can also show how far along your projects are. With more than one, they take turns in the same spot, so the bar stays small.

![Projects and a chat taking turns, with sample numbers](projects.png)

Right-click and choose **Projects and chats...** to add a project, set its progress, hide it, or change how long each one is shown.

If a checklist is left with steps that are really done, click **Finish** next to it to tick them all.

Claude can keep the progress up to date for you. Ask it, for example: "Keep a checklist for this project in Documents\Claude Meter\Projects\Website.md, with every step in it. Save the whole list there again each time you finish a step." The meter picks the file up within about 20 seconds, then moves it out of Documents and keeps it with its own settings. The progress is the share of ticked steps (`- [x]`). A file without a checklist can say `Progress: 40%` instead.

These files are temporary: a finished project shows 100% for a day, then its file goes to the Recycle Bin by itself.

**Claude Code chats** running on the same PC show up by themselves: working, waiting for you, then done for ten minutes. They have no percentage, because Claude Code reports only what a chat is doing. Turn them off in the same window.

For any other chat, click **Copy message** in the same window and paste it into the chat. It asks Claude to keep a checklist for the meter. This works in chats that can save files on your PC, for example through the Claude desktop app. Chats that only live on claude.ai can't be followed. The meter cannot read progress from claude.ai by itself, because Anthropic offers no documented way for an app to do that.

## Alerts

Choose **Alerts...** to set two warning points each for the 5-hour session limit and the weekly limit. Claude has no daily limit to warn about. Each warning shows once, in the corner of your screen, and stays there until you click it. New copies warn at 25% and 10% left for the week, and at 20% and 5% left for the session.

The meter has to be running to warn you. If the bar asks you to sign in or to install Claude Code, it has no numbers yet, so it can't warn you either.

## Where the numbers come from

Every 2 minutes, unless you choose otherwise, the app asks [Claude Code](https://code.claude.com/docs) for its `/usage` report, which uses no tokens. Claude Code holds the sign-in. This app never sees your password or token, and it sends your usage nowhere. Anthropic marks the report's format as experimental, so a Claude Code update could break the bar until this app is updated.

The app also asks GitHub whether a newer version exists. You can turn that off.

## Publish a new version

On the [new release page](https://github.com/naruio67-creator/claude-meter/releases/new), type a new tag such as `v0.0.2` and publish. GitHub then builds the app on Windows, checks it and adds the downloads. Installed copies then offer the update.

## Credits

Fonts: Cinzel, Share Tech Mono and Chakra Petch, all under the SIL Open Font License (see `fonts`). An unofficial fan project, not affiliated with Anthropic or Games Workshop. Warhammer 40,000 and its faction names belong to Games Workshop. The anime themes are fan tributes, and the shows and their names belong to their owners.
