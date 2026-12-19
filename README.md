<div align="center">

<img src="icon.png" width="112" alt="RadialBar icon">

# RadialBar

**A liquid-glass radial launcher for Windows, by Real Apps.**<br>
Hold a mouse button, move toward what you want, let go.

[![Release](https://img.shields.io/github/v/release/Joshua-Wiscombe/RadialBar?color=8a8f98&label=release)](https://github.com/Joshua-Wiscombe/RadialBar/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Joshua-Wiscombe/RadialBar/total?color=8a8f98)](https://github.com/Joshua-Wiscombe/RadialBar/releases)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-8a8f98)](LICENSE)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-8a8f98)

[**Download**](https://github.com/Joshua-Wiscombe/RadialBar/releases/latest) · [Features](#features) · [Install](#install) · [Make it yours](#make-it-yours) · [Build](#build-it-yourself)

<br>

<img src="docs/menu-color.png" width="560" alt="The RadialBar menu drawn as glass over a colourful backdrop. Browser is selected and two more options fan out beyond it.">

</div>

## How it works

1. **Hold** the middle mouse button (or a side button you choose). The menu opens around the pointer, wherever it is.
2. **Move** toward an item. Keep going outward in the same direction and more options for that item fan out as a second ring.
3. **Let go** to run it. Let go in the middle, or right-click, to cancel.

A quick click of the button still works as an ordinary click.

## Features

<table>
<tr>
<td width="50%" valign="top">

### Open anything
Apps, folders, files and web pages. Press key combinations, type text, or chain several steps into a macro.

### Sound without the tray
See which sound output is in use and pick another, slide along the volume slider to set the volume, and mute or unmute.

</td>
<td width="50%"><img src="docs/menu-volume.png" alt="The menu over a dark editor with Sound selected: a volume slider at 45 percent and a Mute option."></td>
</tr>
<tr>
<td width="50%"><img src="docs/menu-screenshot.png" alt="The menu with Screenshot selected and three more options: Circle, Area and Draw."></td>
<td width="50%" valign="top">

### Its own screenshot tool
Full screen, an area, a circle or a freehand shape. Copied to the clipboard and saved to `Pictures\Screenshots`.

### What is playing
Play and pause from the ring, with next and previous beyond it. The item shows the current state, so you know what a press will do.

</td>
</tr>
</table>

- **Liquid glass.** The menu is drawn as glass over whatever is on screen: blurred, bent at the edges, and the selected piece gives a little under the pointer.
- **Find apps.** Press Scan and RadialBar lists your Start menu, your Store apps and any drives you tick. Tick the ones you want and they go on the ring, under an item, or into a new folder of apps.
- **Stays out of the way.** List the apps where it should stay off, such as games or 3D software, and turn it on or off anywhere with a double or triple click.
- **Small and private.** One program file under 300 KB. It hands its memory back to Windows while idle, makes no network connections and collects nothing.

## Install

1. Download `RadialBar.exe` and `install.cmd` from the [latest release](https://github.com/Joshua-Wiscombe/RadialBar/releases/latest) into the same folder.
2. Run `install.cmd`. It copies RadialBar to `%LOCALAPPDATA%\Programs\RadialBar`, adds it to the Start menu, sets it to start with Windows, and starts it.
3. Hold the middle mouse button anywhere.

An icon appears in the notification area near the clock. RadialBar also runs from any folder without installing: just run `RadialBar.exe`.

> [!NOTE]
> The program is not code-signed, so Windows SmartScreen may warn the first time you run it. Choose **More info**, then **Run anyway**, or build it yourself from the source.

Requires Windows 10 or 11. RadialBar uses the .NET Framework that Windows already includes, so there is nothing else to install.

## Using it

| To | Do this |
|---|---|
| Open the menu | Hold the middle mouse button (or the button you chose in Settings) |
| Pick an item | Move toward it and let go |
| See more options | Keep moving outward in the same direction |
| Cancel | Let go in the middle, or right-click |
| Turn RadialBar off or on | Triple-click the button |
| Change the volume | Move along the volume slider; it follows as you move |

## Make it yours

Right-click the RadialBar icon near the clock and choose **Settings**. Every change takes effect at once, and the preview on the right can be tried with the pointer.

<div align="center">
<img src="docs/settings-look.png" width="760" alt="The RadialBar settings window on the Look page, with sliders on the left and a live preview of the menu on the right.">
</div>

| Page | What it sets |
|---|---|
| Look | Size, blur, tint, edge bend, light, opacity |
| Feel | How much the glass reacts, animation speed, the hold before opening, sounds |
| Buttons | Which mouse button opens the menu, and which one turns RadialBar on and off |
| Menu | What is on the ring: add, rename, reorder and remove items, say what each one does, and set the size of each option further out |
| Apps | Apps where RadialBar stays off, start with Windows, **Find apps** |

### Edit the menu

<img src="docs/settings-menu.png" width="760" alt="The Menu page of the settings window: the lists on the left, and a preview where the selected pill has two dots to drag and a plus to add another.">

You can edit the menu on the preview itself:

- **Click** an item on the ring, or one of its pills further out, to pick it. Double-click to rename it.
- **Drag the two dots** on a pill to make it wider or narrower. The group re-forms around the circle as you drag.
- **Drag a pill** to turn its whole group round the ring, up to a quarter turn each way, when it sits too close to its neighbour.
- **Press +** at the end of a group to add a pill.
- **Drag an item on the ring** to move it to another place.
- **Icon** lets you pick a built-in symbol, a picture file or a program's icon, or leave it automatic.

The **Menu** page lists what is on the ring on the left and, for the item you pick, its options further out on the right. Add an item or an option, give it a name, and choose what it does: open a program, file, folder or web address, press a shortcut, type some text, or act as a folder that only holds options. **Up** and **Down** change the order, and **Remove** asks once before it removes.

Each option further out has a **Size**. Make one smaller and the fan around it narrows, which helps when a wide fan reaches into the item next to it. Changes are saved as you make them and show in the preview straight away. The menu as it was when you opened Settings is kept as `menu.backup.json`.

### Find apps

On the **Apps** page, press **Find apps**. Tick where to look (the Start menu and Store apps, and any drives), press **Scan**, tick the apps you want, and choose where they go: on the ring, under an existing item, or in a new folder of apps. Nothing is looked at until you press Scan. The scan reads program names and icons only, and nothing leaves your PC. The menu file as it was is kept as `menu.backup.json`.

A drive scan lists every program with a window of its own, so it finds portable apps and games that are not in the Start menu, along with some you will not want. Use the search box to narrow it down.

### The menu file

<details>
<summary>Everything on the ring is kept in <code>menu.json</code>, which you can also edit by hand.</summary>

<br>

Choose **Edit menu items** from the icon's menu; RadialBar picks up the change when you save. The first item sits at the top and the rest follow clockwise. [`menu.example.json`](menu.example.json) shows each kind of item.

```json
{
  "items": [
    { "label": "Notes", "open": "notepad.exe" },
    {
      "label": "Browser",
      "open": "https://example.com",
      "outer": [
        { "label": "Mail", "open": "https://mail.example.com" },
        { "label": "Reopen tab", "keys": "ctrl+shift+t" }
      ]
    }
  ]
}
```

An item needs a `label` and one thing to do:

| Name | What it does |
|---|---|
| `open` | Opens a program, folder, file or web address. `args` adds arguments. A program that is already running is switched to; add `"new": true` to start another copy. |
| `keys` | Presses a combination such as `ctrl+shift+t`, `win+d`, `play_pause`, `next_track`, `prev_track`, `mute`, `volume_up`, `volume_down`. |
| `text` | Types the text. |
| `wait` | Waits that many milliseconds (useful inside `steps`). |
| `audio` | Switches sound output. Give part of the output's name as Windows shows it. A list of names switches to the next one each time, and `"next"` goes through every output that is connected. |
| `screenshot` | Takes a picture of the screen the pointer is on: `"full"`, or `"area"`, `"circle"` or `"draw"` to pick a part. |
| `steps` | A list of the above, done in order: a macro. |

Extras for any item:

| Name | What it does |
|---|---|
| `outer` | A list of further options that open beyond the item. |
| `icon` | A `.exe`, `.ico` or `.png` whose picture to use. Without it, RadialBar uses the icon of whatever `open` points at. |
| `glyph` | A symbol instead of a picture: `plus globe folder download video camera keyboard window search play pause next prev mute volume headphones speaker monitor circle pen crop message copy paste settings desktop mail page taskview cut lock star link delete refresh library terminal code photo home send close`. |
| `"volume": true` | On an outer option: a volume slider. |
| `"outputs": true` | On an outer option: becomes one option for each connected sound output, with the one in use marked. |
| `"nowPlaying": true` | Shows what is playing. On a main item it shows Play or Pause. |
| `"download": true` | Opens the video downloader window. |
| `"size": 2` | Makes an outer option twice as wide as its neighbours. |
| `"shift": 20` | On a ring item: turns its outer options that many degrees round the ring (from -90 to 90). |

An item that switches sound output shows the name of the output in use. An item labelled `Mute` that presses `mute` reads **Unmute** while the sound is muted. The file may contain `//` comments, though **Find apps** rewrites the file without them. Settings are kept separately in `settings.json`; a value there wins over the same name in `menu.json`.

</details>

### Extras

<img src="docs/download.png" width="500" alt="The download window: a link box, a choice of Best, 1080p, 720p or Sound only, and a progress bar with the size, speed and time left.">

**Download a video.** Add an item with `"download": true`, copy a video's link, and pick the item. A small glass window opens, takes the link from the clipboard and starts straight away, showing the title, how far along it is and how long is left. Choose **Best**, **1080p**, **720p** or **Sound only**; 1080p and 720p are saved as H.264 MP4, which video editors open without trouble. Videos go to `Videos\RadialBar`.

It uses [yt-dlp](https://github.com/yt-dlp/yt-dlp) out of sight, so it handles YouTube, Instagram, Facebook, TikTok, X, Reddit and many more. If yt-dlp is not on the PC the window offers to install it with winget, and if a site stops working it can update it. [ffmpeg](https://ffmpeg.org) is needed for the best quality and for MP3 sound (`winget install Gyan.FFmpeg`).

```json
{ "label": "Video link", "download": true, "glyph": "video" }
```

Only download what you have the right to.

## Build it yourself

Run `build.cmd`, then `install.cmd` to put the new build in place. `build.cmd` uses the C# compiler that ships with Windows, so no SDK or Visual Studio is needed.

| File | What is in it |
|---|---|
| `RadialBar.cs` | The app: the mouse hook, the glass drawing, the actions |
| `Settings.cs` | The settings window |
| `Finder.cs` | The Find apps window and the app scan |
| `Editor.cs` | The Menu page of the settings window |
| `Downloader.cs` | The video downloader window |

## Good to know

- RadialBar watches the mouse with a low-level mouse hook, which is how it sees the button before other apps do. Some games with anti-cheat dislike programs that do this; add those games under **Apps** in Settings, or exit RadialBar while you play.
- Switching sound output uses a Windows interface that Microsoft does not document. It has worked since Windows 7, but a future Windows update could break it.
- RadialBar makes no network connections and collects nothing.

## Contributing

Bug reports and ideas are welcome in [Issues](https://github.com/Joshua-Wiscombe/RadialBar/issues). Pull requests too: the whole app is three C# files and builds with one script.

## Licence

[MIT](LICENSE)
