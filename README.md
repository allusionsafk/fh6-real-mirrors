# FH6 Real Mirrors

Mirrors for Forza Horizon 6's cockpit view that work like mirrors. The side mirrors show your own door and the horizon where they should. The centre mirror shows your rear window, pillars and seats around the live view. Plus a complete cabin behind you when you look back.

![Side mirrors in the game: Audi RS 6 and Ferrari F50](docs/in-game.jpg)

*In the game, on build 6.498.592.0, with ray-traced reflections on. Your own car is in the glass.*

> **Status:** the side mirrors (before 0.5.0 re-aimed them) were seen working in three cars: Audi RS 6 Avant, Audi RS 4 Avant and Ferrari F50. The other cars are built the same way and checked file by file, not looked at one by one. One full cabin (the RS 6) was tried by a player and reported good. New in 0.5.0 and **not yet seen in the game**: the re-aimed side mirrors, the rear view in the centre mirror and the clearer side windows.

![Calculated before and after views](docs/before-after-calculated.png)

*Calculated drawings from the game's own car shapes, not screenshots. Left of each pair: what the glass would reflect as the game models it. Right: after this tool aims it. Red is your own car, tan is the cabin.*

## How it works

The stock mirrors are screens. One rear camera, which does not include your car, is shown on all of them. This tool changes two things in each car's mirror parts:

1. **The glass.** It swaps the "show the rear camera" material for one of the game's own solid metal materials, set to zero roughness. That surface shows the game's ray-traced reflections, which include your car.
2. **The aim.** Real glass must be aimed, and most of the modelled glass is not: many mirrors would show only tarmac, sky or the cabin roof. The tool finds the driver's eye position in each car and aims each mirror by changing the direction its surface faces, not its shape. Side mirrors get a gentle convex curve like real ones. Since 0.5.0 the horizon sits in the middle of the glass and your own car takes about a tenth of it, checked by tracing the view in every car (`mirror-aim.csv`).

### Centre mirror

The game shows a live rear camera on it, and that camera never sees your own car. The camera stays. A thin dark layer in front of the glass adds what you would see around the rear window: roof edge, pillars, seats, roll bars. The outline is worked out per car by tracing the driver's view through the mirror (`rear-view.bin`), for 535 cars. It does not shift when you move your head. Cars without a rear window, and a few with only a slit, keep the game's mirror.

### Side windows

The game's shared side glass lets 38 to 49% of the light through, with a teal cast. Clear car side glass lets about 70% or more through, so this sets 70, 76 and 74% for red, green and blue. That is my choice, not a measurement, and it assumes the game's glass colour means light let through. Cars with their own tint keep it. `-KeepWindows` leaves this out.

### Full cabins

In the driver's view the game leaves out parts nobody could see: seats, rear doors, the wall behind the seats. With a free look mod you see the road through those holes. Each car's part list says in which views a part is drawn. This switches the driver's view on for the few parts that close a hole: 522 parts in 269 cars, found by simulating the look back in every car (`cabin-parts.csv`). Small gaps remain in some cars. Use `-NoCabin` to leave this out.

The game refuses a loose part list and shows a plain stand-in car, so versions 0.4.0 and 0.4.1 did not work. Since 0.4.2 each of these cars gets a whole package of its own (about 25 MB per car, about 6.6 GB for all 269).

### Why mirrors used to be dark

The game darkens reflections with a baked shadow map, and mirror glass sits deep in its housing. On the F50 it got about 20% of the light. Version 0.3.0 points the glass at a fully lit spot of the same map (`light-spots.csv`).

## Install

1. Turn on **Ray Traced Reflections** (High or better) in the game, then close the game.
2. Download the zip and unzip it.
3. Double-click **Install**. Windows may ask whether to run it, because it came from the internet.

It finds the game by itself, or asks you to choose the folder. It takes a few minutes and about 7 GB (about 450 MB without the full cabins), and needs nothing beyond what Windows 10 or 11 includes.

To remove it, double-click **Uninstall**. After a game update, double-click **Install** again.

## Settings

For more control, use PowerShell in the unzipped folder:

```powershell
.\RealMirrors.ps1 Preview     # counts what would be built, writes nothing
.\RealMirrors.ps1 Install -Car FER_F40_87,NIS_GTRNISMO_24     # only some cars
.\RealMirrors.ps1 Install -NoCabin     # no cabins; -OnlyCabin for cabins only
.\RealMirrors.ps1 Install -NoRearView -KeepWindows     # leave the centre mirror and side windows as they are
.\RealMirrors.ps1 Check       # compares installed files with the install record
```

| Option | Default | Meaning |
|---|---|---|
| `-SideRadius` | 1.4 | side mirror curve in metres; smaller shows more, farther away |
| `-OwnCarShare` | 0.12 | how much of the side mirror is meant for your own car |
| `-SidePitch` | 0 | side mirror tilt in degrees; lower shows more road |
| `-EyeUp`, `-EyeForward` | 0 | move the assumed eye position, in metres, if you use a camera mod |
| `-Brightness` | 1 (the game's maximum) | how bright the glass is |

The defaults are my choices, not measurements of real cars. Install again with new values to change them.

## What it touches

Nothing original. It builds from **your own** game files and adds new loose files under `mediapc\Cars`. It never replaces a file that is already there, skips cars that another mod replaces whole, and records a hash of every file. No game files are included in this repository. It won't run while the game is open.

## What is not known

- How the rear view, the new side aim and the windows look in the game.
- The driver's eye position was measured from recordings in three cars. The other cars use the average, so their side mirrors can be a few degrees off.
- How the other cars look. Three were seen.
- The effect on frame rate.

A screenshot and your car's name in an issue would settle these quickly.

## Risk

Changing game files is against Forza's Code of Conduct, and accounts have been banned. I can't tell you this is safe online. Use it offline and at your own risk.

## Credits

Written with AI assistance (Claude). Thanks to the authors of [ForzaTech-extraction-tools](https://github.com/Doliman100/ForzaTech-extraction-tools), [forzatech-formats](https://github.com/Kalmarv/forzatech-formats) and [fh6-model-tools](https://github.com/noidex0/fh6-model-tools), whose public notes helped me check how the files are laid out. None of their code is included. Not affiliated with Microsoft, Xbox, Turn 10 or Playground Games.

MIT licence.
