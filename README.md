# FH6 Real Mirrors

Mirrors for Forza Horizon 6's cockpit view that work like mirrors. The side mirrors show your own door and the horizon where they should. The centre mirror shows your rear window, pillars and seats around the live view. Plus a complete cabin behind you when you look back.

![The side mirror showing the car's own flank](docs/side-mirror.jpg)

*In the game with 0.6.1: the side mirror shows your own car.*

![Centre mirror before and after](docs/centre-mirror.jpg)

![Looking back before and after](docs/cabin.jpg)

*Audi RS 3 Sedan, 0.5.0 on the left and 0.6.1 on the right. The weather differs, which also changes the brightness. These pictures also use RenoDX, sharper reflection settings and a free look mod, which are not included.*

> **Status:** 0.6.1 was seen working in the game in an Audi RS 3 Sedan and an Aston Martin Valkyrie, and earlier versions in an Audi RS 6 Avant, Audi RS 4 Avant, Ferrari F50 and BAC Mono. 0.7.0 covers every car; it was seen in a BMW M4 GTS and M4 Coupe (both new to the centre mirror view), a Porsche 959 Prodrive and a Polaris RZR. The other cars are built the same way and checked by calculation, not looked at one by one.
>
> **Tested on one PC only, with game version 6.498.592.0. Not yet tested on a regular Steam or Microsoft Store install.** If you try it there, please tell me how it goes.

## How it works

The stock mirrors are screens. One rear camera, which does not include your car, is shown on all of them. This tool changes two things in each car's side mirrors (the centre mirror is described below):

1. **The glass.** It swaps the "show the rear camera" material for one of the game's own solid metal materials, set to zero roughness. That surface shows the game's ray-traced reflections, which include your car.
2. **The aim.** Real glass must be aimed, and most of the modelled glass is not: many mirrors would show only tarmac, sky or the cabin roof. The tool finds the driver's eye position in each car and aims each mirror by changing the direction its surface faces, not its shape. Side mirrors get a gentle convex curve like real ones. Since 0.5.0 the horizon sits in the middle of the glass and your own car takes about a tenth of it, checked by tracing the view in every car (`mirror-aim.csv`).

The driver's eye is not where the game marks the seat. In recordings of six cars it sat straight behind the hub of the steering wheel, about 26 cm above and 56 cm behind it, give or take about 6 cm. Since 0.6.0 every car uses its own steering wheel for this instead of an average.

### Centre mirror

The game shows a live rear camera on it, and that camera never sees your own car. The camera stays. A thin dark layer in front of the glass adds what you would see around the rear window: roof edge, pillars, seats, roll bars. The outline is worked out per car by tracing the driver's view through the mirror (`rear-view.bin`), for 552 cars. Since 0.6.0 it is lit like the glass, so headrests and pillars show their shape instead of flat black. It does not shift when you move your head.

The live picture used to be dark because the game multiplies it by 0.156, one value shared by all 566 cars that have it. In a recording of the Valkyrie the sky in the centre mirror was 3.9 times darker than on the car's own camera screen. Since 0.6.1 the value is 0.60, about what mirror glass behind a rear window lets through. That is an estimate; change it with `-CentreBrightness`, or use 0 to leave it alone.

Trial: `-TrueCentreCar AUD_RS3Sedan_20` gives the named cars a real reflecting centre mirror instead, which would shift with your head. It is not known yet whether the game's reflections include the cabin, so it may look empty or dark.

### Cars with camera screens

Some cars have cameras instead of mirrors, or no window to look back through. Their screens keep the game's live camera picture: the Valkyrie (all three), Honda e and Lotus Evija side screens, and the screens in cars such as the Speedtail, Ferrari F80 and AMG One. In all, 42 cars keep the live picture alone in the centre mirror: camera screens, cars with an engine cover or cargo in the way, and four open roadsters whose chrome mirror has no part that could carry the dark layer. Real glass goes only where the game models mirror glass on the outside of the car. The likely camera cars were compared with what is published about the real ones; not every car was looked up.

### Which cars

[`docs/cars.csv`](docs/cars.csv) lists all 705 car files in the game with what each one gets. 647 get aimed side mirrors, 5 keep camera screens, and 53 have no side mirror glass in the game's files. Among those, 28 have no mirror glass at all, mostly traffic and race cars. Since 0.7.0 this includes eight cars that keep the glass in a door, door handle or bonnet part, such as the Lincoln Continental and the Porsche 959, and extra mirrors such as the tow mirrors of the Gladiator and the fender mirrors of two Pajeros.

### Side windows

The game's shared side glass lets 38 to 49% of the light through, with a teal cast. Clear car side glass lets about 70% or more through, so this sets 70, 76 and 74% for red, green and blue. That is my choice, not a measurement, and it assumes the game's glass colour means light let through. Cars with their own tint keep it. `-KeepWindows` leaves this out.

### Full cabins

In the driver's view the game leaves out parts nobody could see: seats, rear doors, the wall behind the seats. With a free look mod you see the road through those holes. Each car's part list says in which views a part is drawn. This switches the driver's view on for the few parts that close a hole: 410 parts in 284 cars, found by simulating the look back in every car (`cabin-parts.csv`). Small gaps remain in some cars. Up to 0.6.0 the list also named 147 parts that exist only at the showroom detail level, which is never drawn on the road, so an Audi RS 3 Sedan, for example, had no rear seats. 0.6.1 fixes that. Use `-NoCabin` to leave this out.

The game refuses a loose part list and shows a plain stand-in car, so versions 0.4.0 and 0.4.1 did not work. Since 0.4.2 each of these cars gets a whole package of its own (about 25 MB per car, about 7 GB for all 284).

### Why mirrors used to be dark

The game darkens reflections with a baked shadow map, and mirror glass sits deep in its housing. On the F50 it got about 20% of the light. Version 0.3.0 points the glass at a fully lit spot of the same map (`light-spots.csv`).

## Install

1. Turn on **Ray Traced Reflections** (High or better) in the game, then close the game.
2. Download the zip and unzip it.
3. Double-click **Install**. Windows may ask whether to run it, because it came from the internet.

It finds the game by itself, or asks you to choose the folder. It takes a few minutes. It uses about 7 GB and stops if less than 5 GB would stay free, so you need about 12 GB free. Without the full cabins it uses about 0.5 GB. It needs nothing beyond what Windows 10 or 11 includes.

To remove it, double-click **Uninstall**. **When the game gets an update, uninstall first and install again afterwards**: the cabins are copies of the old version. If the game ever hangs while loading, uninstall.

## Settings

For more control, open PowerShell in the unzipped folder. If it says that running scripts is disabled, put `powershell -ExecutionPolicy Bypass -File` in front, like in the first line:

```powershell
powershell -ExecutionPolicy Bypass -File .\RealMirrors.ps1 Install -NoCabin
.\RealMirrors.ps1 Preview     # counts what would be built, writes nothing
.\RealMirrors.ps1 Install -Car FER_F40_87,NIS_GTRNISMO_24     # only these cars (removes the mod from all others)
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
| `-Game` | found by itself | the game's folder, for example `-Game "D:\Games\Forza Horizon 6"` |
| `-KeepFreeGB` | 5 | stop if less than this would stay free on the drive |
| `-Brightness` | 1 (the game's maximum) | how bright the side glass is |
| `-CentreBrightness` | 0.6 (the game uses 0.156) | how bright the centre mirror's live picture is |

The defaults are my choices, not measurements of real cars. Install again with new values to change them.

## What it touches

Nothing original. It builds from **your own** game files and adds new loose files under `mediapc\Cars`. It never replaces a file that is already there, skips cars that another mod replaces whole, adds no cabin to cars for which another mod has loose files, and records a hash of every file. No game files are included in this repository. It won't run while the game is open.

## What is not known

- Whether it works on a regular Steam or Microsoft Store install.
- How sharp the centre mirror can get. The game draws that picture itself, at a low resolution this tool does not change.
- The eye rule comes from six cars. If another car breaks it, its side mirrors can be a few degrees off.
- How most cars look. Ten were seen, some with earlier versions.
- The effect on frame rate.

A screenshot and your car's name in an issue would settle these quickly.

## Risk

Changing game files is against Forza's Code of Conduct, accounts have been banned, and the game has an [anti-cheat](https://forza.net/news/forza-horizon-6-anti-cheat-update). I can't tell you this is safe online. Use it offline and at your own risk.

## Credits

Most of the code and text was written by Claude, an AI, and tested in the game by a person. Thanks to the authors of [ForzaTech-extraction-tools](https://github.com/Doliman100/ForzaTech-extraction-tools), [forzatech-formats](https://github.com/Kalmarv/forzatech-formats) and [fh6-model-tools](https://github.com/noidex0/fh6-model-tools), whose public notes helped me check how the files are laid out. None of their code is included. 

Forza Horizon 6 © Microsoft Corporation. The pictures here were made with it. This is a fan project, not endorsed by or affiliated with Microsoft, Xbox, Turn 10 or Playground Games. See Microsoft's [Game Content Usage Rules](https://www.xbox.com/en-US/developers/rules).

MIT licence.
