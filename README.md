<img src="icon.png" width="96" alt="RadialBar icon">

# RadialBar

A quick launcher for Windows that opens around your pointer. Hold the middle mouse button, move toward what you want, and let go.

- **Two rings.** The inner ring holds your main items. Keep moving in the same direction and more options for that item open further out.
- **Liquid glass.** The menu is drawn as glass over whatever is on screen: blurred, bent at the edges, and it gives a little under the pointer.
- **Does more than launch.** Open apps, folders, files and web pages, press key combinations, type text, switch sound output, change the volume, take screenshots, or chain several of these as a macro.
- **Stays out of the way.** A quick click of the button is still an ordinary click. You can list apps where RadialBar switches itself off, and turn it on or off anywhere with a double or triple click.
- **Small.** One program file under 200 KB with no installer. While it waits it hands its memory back to Windows.

## Requirements

Windows 10 or 11. RadialBar uses the .NET Framework that Windows already includes, so there is nothing else to install.

## Install

1. Download `RadialBar.exe` and `install.cmd` from the Releases page into the same folder.
2. Run `install.cmd`. It copies RadialBar to `%LOCALAPPDATA%\Programs\RadialBar`, adds it to the Start menu, sets it to start with Windows, and starts it.
3. Hold the middle mouse button anywhere to open the menu.

An icon appears in the notification area near the clock. On first run RadialBar writes a small starter `menu.json` next to the program. To stop it starting when you sign in, turn off **Start with Windows** in Settings.

RadialBar also runs from any folder without installing: just run `RadialBar.exe`.

## Using it

| To | Do this |
|---|---|
| Open the menu | Hold the middle mouse button (or the button you chose in Settings) |
| Pick an item | Move toward it and let go |
| See more options | Keep moving outward in the same direction |
| Cancel | Let go in the middle, or right-click |
| Turn RadialBar off or on | Triple-click the button |
| Change the volume | Move along the volume slider; it follows as you move |

## Settings

Right-click the RadialBar icon near the clock and choose **Settings**. Every change takes effect at once, and the preview on the right can be tried with the pointer.

| Page | What it sets |
|---|---|
| Look | Size, blur, tint, edge bend, light, opacity |
| Feel | How much the glass reacts, animation speed, the hold before opening, sounds |
| Buttons | Which mouse button opens the menu, and which one turns RadialBar on and off |
| Apps | Apps where RadialBar stays off, and whether it starts with Windows |

Settings are kept in `settings.json` next to the program. A value there wins over the same name in `menu.json`.

## The menu file

The items on the ring are kept in `menu.json`. Choose **Edit menu items** from the icon's menu; RadialBar picks up the change when you save. The first item sits at the top and the rest follow clockwise. `menu.example.json` shows each kind of item.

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
| `audio` | Switches sound output. Give part of the output's name as Windows shows it. A list of names switches to the next one each time. |
| `screenshot` | Takes a picture of the screen the pointer is on: `"full"`, or `"area"`, `"circle"` or `"draw"` to pick a part. It is copied and saved in `Pictures\Screenshots`. |
| `steps` | A list of the above, done in order: a macro. |

Extras for any item:

| Name | What it does |
|---|---|
| `outer` | A list of further options that open beyond the item. |
| `icon` | A `.exe`, `.ico` or `.png` whose picture to use. Without it, RadialBar uses the icon of whatever `open` points at. |
| `glyph` | A symbol instead of a picture: `plus globe folder download video camera keyboard window search play pause next prev mute volume headphones speaker monitor circle pen crop message copy paste settings desktop mail page taskview cut lock star link delete refresh library terminal code photo home send close`. |
| `"volume": true` | On an outer option: a volume slider. |
| `"nowPlaying": true` | Shows what is playing. On a main item it shows Play or Pause. |
| `"size": 2` | Makes an outer option twice as wide as its neighbours. |

An item labelled `Mute` that presses `mute` reads **Unmute** while the sound is muted.

The file may contain `//` comments.

## Build it yourself

Run `build.cmd`, then `install.cmd` to put the new build in place. `build.cmd` uses the C# compiler that ships with Windows, so no SDK or Visual Studio is needed. The source is two files: `RadialBar.cs` (the app) and `Settings.cs` (the settings window). If a `RadialBar.ico` is present it becomes the program's icon.

## Good to know

- RadialBar watches the mouse with a low-level mouse hook, which is how it sees the button before other apps do. Some games with anti-cheat dislike programs that do this; add those games under **Apps** in Settings, or exit RadialBar while you play.
- Switching sound output uses a Windows interface that Microsoft does not document. It has worked since Windows 7, but a future Windows update could break it.
- RadialBar makes no network connections and collects nothing.
- The program is not code-signed, so Windows SmartScreen may warn the first time you run it. Choose **More info**, then **Run anyway**, or build it yourself from the source.

## Licence

MIT. See `LICENSE`.
