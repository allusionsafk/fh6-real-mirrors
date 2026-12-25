# FH6 Real Mirrors

Cockpit mirrors for Forza Horizon 6 that are meant to work like mirrors: your own car's flank in the side mirrors, your own rear window in the centre one.

> **Status: experimental, not yet confirmed in the game.** The files build and check out on game build 6.498.592.0, but nobody has reported seeing them in a running game yet. See [What is not known](#what-is-not-known).

![Calculated before and after views](docs/before-after-calculated.png)

*Calculated drawings from the game's own car shapes, not screenshots. Left of each pair: what the glass would reflect as the game models it. Right: after this tool aims it. Red is your own car, tan is the cabin.*

## How it works

The stock mirrors are screens. One rear camera, which does not include your car, is shown on all of them. This tool changes two things in each car's mirror parts:

1. **The glass.** It swaps the "show the rear camera" material for one of the game's own solid metal materials, set to zero roughness. That surface should show the game's ray-traced reflections, which include your car.
2. **The aim.** Real glass must be aimed, and most of the modelled glass is not: many mirrors would show only tarmac, sky or the cabin roof. The tool finds the driver's eye position in each car and aims each mirror by changing the direction its surface faces, not its shape. Side mirrors get a gentle convex curve like real ones.

The centre mirror is made slightly panoramic so the rear window fits. Real ones are flat, so that is a compromise.

### Why mirrors used to be dark

The game darkens reflections with a baked shadow map, and mirror glass sits deep in its housing. On the F50 it got about 20% of the light. Version 0.3.0 points the glass at a fully lit spot of the same map (`light-spots.csv`). Checked in the files of all 639 cars, not yet seen in the game.

Only side mirrors are changed by default. The centre mirror is experimental: `-Mirrors All`.

## Install

1. Turn on **Ray Traced Reflections** (High or better) in the game, then close the game.
2. Download the zip and unzip it.
3. Double-click **Install**. Windows may ask whether to run it, because it came from the internet.

It finds the game by itself, or asks you to choose the folder. It takes about a minute and 215 MB, and needs nothing beyond what Windows 10 or 11 includes.

To remove it, double-click **Uninstall**. After a game update, double-click **Install** again.

## Settings

For more control, use PowerShell in the unzipped folder:

```powershell
.\RealMirrors.ps1 Preview     # counts what would be built, writes nothing
.\RealMirrors.ps1 Install -Car FER_F40_87,NIS_GTRNISMO_24     # only some cars
.\RealMirrors.ps1 Install -Mirrors Side     # or Centre
.\RealMirrors.ps1 Check       # compares installed files with the install record
```

| Option | Default | Meaning |
|---|---|---|
| `-SideRadius` | 1.4 | side mirror curve in metres; smaller shows more, farther away |
| `-OwnCarShare` | 0.15 | how much of the side mirror is meant for your own car |
| `-SidePitch` | -1.5 | side mirror tilt in degrees; lower shows more road |
| `-EyeUp`, `-EyeForward` | 0 | move the assumed eye position, in metres, if you use a camera mod |
| `-Brightness` | 1 (the game's maximum) | how bright the glass is |

The defaults are my choices, not measurements of real cars. Install again with new values to change them.

## What it touches

Nothing original. It builds from **your own** game files and adds new loose files under `mediapc\Cars`. It never replaces a file that is already there, skips cars that another mod replaces whole, and records a hash of every file. No game files are included in this repository. It won't run while the game is open.

## What is not known

- Whether the game reads loose files for single cars. If it doesn't, nothing changes.
- Whether the game ray-traces your own car in cockpit view. If it doesn't, the glass will show a rougher or lower-rate reflection.
- Whether rear windows are see-through inside reflections. If they aren't, the centre mirror may show dark glass.
- The effect on frame rate.

A screenshot and your car's name in an issue would settle these quickly.

## Risk

Changing game files is against Forza's Code of Conduct, and accounts have been banned. I can't tell you this is safe online. Use it offline and at your own risk.

## Credits

Written with AI assistance (Claude). Thanks to the authors of [ForzaTech-extraction-tools](https://github.com/Doliman100/ForzaTech-extraction-tools), [forzatech-formats](https://github.com/Kalmarv/forzatech-formats) and [fh6-model-tools](https://github.com/noidex0/fh6-model-tools), whose public notes helped me check how the files are laid out. None of their code is included. Not affiliated with Microsoft, Xbox, Turn 10 or Playground Games.

MIT licence.
