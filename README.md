# FH6 Real Mirrors

Mirrors for Forza Horizon 6's cockpit view that work like mirrors. The side mirrors show your own door and the horizon where they should. The centre mirror shows your rear window, pillars and seats around the live view. Plus a complete cabin behind you when you look back.

![Left and right side mirror of a BAC Mono](docs/side-mirror.jpg)

*In the game with 0.8.0, BAC Mono, enlarged: the live rear picture, and your own car at the edge of the right mirror. Since 0.9.2 your own car is drawn in its paint instead of reflected. The coarse trees are a real limit, see below.*

![Centre mirror before and after](docs/centre-mirror.jpg)

![Looking back before and after](docs/cabin.jpg)

*Audi RS 3 Sedan, 0.5.0 on the left and 0.6.1 on the right. The weather differs, which also changes the brightness. These pictures also use RenoDX, sharper reflection settings and a free look mod, which are not included.*

> **Status:** seen in the game in 16 cars, 10 of them only with earlier versions. 0.9.0 was seen in an Aston Martin Vulcan, Valkyrie and DB7 GT and an Audi R8 V10 GT, 0.9.1 in an Audi RS 7 and a Jaguar C-X75. **0.9.2 has not been seen in the game yet.** The other cars are built the same way and checked by calculation, not looked at one by one. The warning text on the passenger mirror (0.9.0) has not been seen in the game yet.
>
> **Tested on one PC only, with game version 6.498.592.0.** If you try it, please tell me how it goes on yours.

## How it works

The stock mirrors are screens. One rear camera, which does not include your car, is shown on all of them. This tool changes two things in each car's side mirrors (the centre mirror is described below):

1. **The glass.** It swaps the "show the rear camera" material for one of the game's own solid metal materials, set to zero roughness. That surface shows the game's ray-traced reflections, which include your car.
2. **The aim.** Real glass must be aimed, and most of the modelled glass is not: many mirrors would show only tarmac, sky or the cabin roof. The tool finds the driver's eye position in each car and aims each mirror by changing the direction its surface faces, not its shape. Side mirrors get a gentle convex curve like real ones. Since 0.5.0 the horizon sits in the middle of the glass and your own car takes about a tenth of it, checked by tracing the view in every car (`mirror-aim.csv`).

The driver's eye is not where the game marks the seat. In recordings of six cars it sat straight behind the hub of the steering wheel, about 26 cm above and 56 cm behind it, give or take about 6 cm. Since 0.6.0 every car uses its own steering wheel for this instead of an average.

### Side mirrors: live picture plus your own car

Up to 0.7.1 the side mirrors showed ray-traced reflections only. In a recording, the same scene was sharp in the centre mirror and blurry in the side mirrors, without the trees and the fence. The game's own settings say why: rays from mirrors stop after 100 m (`MirrorMaxTrackRayDistance`), and a rough sky picture fills the rest.

So since 0.8.0 a thin layer, half a millimetre in front of the glass, shows the part of the game's live rear picture that this mirror would see. `side-view.bin` holds the shape and the viewing direction for 1,277 mirrors in 645 cars, worked out by tracing. The live camera sits at the back of the car, so near things are not exactly where a real mirror would show them. Tall truck mirrors show a wider view, because the camera picture is not tall enough. The two Subaru Vivios keep the reflection only. `-NoLiveSide` goes back to reflections only.

That live picture never contains your own car. Up to 0.9.1 the layer had a hole there, and the glass reflected your door. But the game drops parts of your car from reflections while you look ahead, so the hole often showed blurred road: a small mirror inside the mirror. Since 0.9.2 the live picture fills the glass, and your car's side is a second thin layer in your car's own paint. Its outline and shading directions were traced for 1,235 mirrors (`flank-view.bin`), and the installer copies the paint from your own game files. It is a still shape: it takes light and paint colour, but it shows no liveries, door gaps or handles, and it does not shift when you move your head.

### Centre mirror

The game shows a live rear camera on it, and that camera never sees your own car. The camera stays. A thin dark layer in front of the glass adds what you would see around the rear window: roof edge, pillars, seats, roll bars. The outline is worked out per car by tracing the driver's view through the mirror (`rear-view.bin`), for 547 cars. Since 0.6.0 it is lit like the glass, so headrests and pillars show their shape instead of flat black. It does not shift when you move your head. Since 0.8.0 thin shapes inside the window, such as wavy bars and louvre lines, are left out.

The live picture used to be dark because the game multiplies it by 0.156, one value shared by all 566 cars that have it. In a recording of the Valkyrie the sky in the centre mirror was 3.9 times darker than on the car's own camera screen. Since 0.6.1 the value is 0.60, about what mirror glass behind a rear window lets through. That is an estimate; change it with `-CentreBrightness`, or use 0 to leave it alone.

Trial: `-TrueCentreCar AUD_RS3Sedan_20` gives the named cars a real reflecting centre mirror instead, which would shift with your head. It is not known yet whether the game's reflections include the cabin, so it may look empty or dark.

### Cars with camera screens

Some cars have cameras instead of mirrors. Since 0.9.0 the screens in 11 car files look like screens: Corvette C8, E-Ray and Z06 (2LT and 3LT trims have it as standard), Hummer EV, Aston Martin Valhalla and Valkyrie, McLaren W1 and Speedtail, both Lotus Evijas, and Honda e. They show the camera picture brighter and slightly cooler than glass, without pillars or seats, and the wide centre displays have a black rim. The exact brightness, tint and rim width (5 mm) are my choice, not measurements. The Ferrari F80 and AMG One have a camera mirror in reality, but the game has no centre screen in those cars. Other cars whose centre mirror has no usable view keep the plain live picture.

### Warning text on the passenger mirror (0.9.0)

US law asks for "Objects in Mirror Are Closer Than They Appear" at the lower edge of a curved passenger mirror, in letters 4.8 to 6.4 mm high ([49 CFR 571.111, S5.4.2](https://www.law.cornell.edu/cfr/text/49/571.111)). 74 cars get it, in 5 mm letters, etched: it is a lighter version of the picture, not a lamp. `mirror-marks.csv` lists the cars and the source for each: 29 rest on the maker's manual plus the law, the rest on the law alone, assuming the game car is the US version. It is left out when the game car has its wheel on the right. The letter shapes and the split into two lines are mine; real cars differ. European and Japanese versions do not carry it, so cars of unknown market get nothing. Blind-spot lights are not included: for most cars I found no source for the symbol, and a file cannot make one light up when a car is there. `-NoWarningText` leaves the text out.

### Which cars

[`docs/cars.csv`](docs/cars.csv) lists all 705 car files in the game with what each one gets. 647 get aimed side mirrors, 5 keep camera screens, and 53 have no side mirror glass in the game's files. Among those, 28 have no mirror glass at all, mostly traffic and race cars. Since 0.7.0 this includes eight cars that keep the glass in a door, door handle or bonnet part, such as the Lincoln Continental and the Porsche 959, and extra mirrors such as the tow mirrors of the Gladiator and the fender mirrors of two Pajeros.

### Side windows

The game's shared side glass lets 38 to 49% of the light through, with a teal cast. Clear car side glass lets about 70% or more through, so this sets 70, 76 and 74% for red, green and blue. That is my choice, not a measurement, and it assumes the game's glass colour means light let through. Cars with their own tint keep it. `-KeepWindows` leaves this out.

### Full cabins

In the driver's view the game leaves out parts nobody could see: seats, rear doors, the wall behind the seats. With a free look mod you see the road through those holes. Each car's part list says in which views a part is drawn. This switches the driver's view on for the few parts that close a hole: 818 parts in 420 cars, found by simulating the look back in every car (`cabin-parts.csv`). Since 0.9.2 every view is judged on its own and from two eye heights, which closes narrow slots such as the one under the Jaguar C-X75's rear window. Small gaps remain in some cars. Up to 0.6.0 the list also named 147 parts that exist only at the showroom detail level, which is never drawn on the road, so an Audi RS 3 Sedan, for example, had no rear seats. 0.6.1 fixes that. Use `-NoCabin` to leave this out.

The game refuses a loose part list and shows a plain stand-in car, so versions 0.4.0 and 0.4.1 did not work. Since 0.4.2 each of these cars gets a whole package of its own (about 25 MB per car, about 10 GB for all 420).

### Why mirrors used to be dark

The game darkens reflections with a baked shadow map, and mirror glass sits deep in its housing. On the F50 it got about 20% of the light. Version 0.3.0 points the glass at a fully lit spot of the same map (`light-spots.csv`).

## Install

1. Turn on **Ray Traced Reflections** (High or better) in the game, then close the game.
2. Download the zip and unzip it.
3. Double-click **Install**. Windows may ask whether to run it, because it came from the internet.

It finds the game by itself, or asks you to choose the folder. It takes a few minutes. It uses about 10.5 GB. It checks for 12 GB plus 5 GB that stay free, so you need about 17 GB free. Without the full cabins it uses about 0.5 GB. It needs nothing beyond what Windows 10 or 11 includes. If Windows restricts scripts on your PC (Smart App Control, or a work or school policy), it stops with a message and changes nothing.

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

## Known faults

- **Things can be missing in the mirrors.** The live picture comes from the game's own rear camera, and that camera leaves scenery out. In a tunnel the walls were missing and the mirrors stayed dark. Power poles, a hill and a car were also seen missing. It happens with the game's own mirror detail values too. There is no fix yet.
- The live picture has a low, fixed resolution, so trees and thin lines look coarse.

## What is not known

- How it runs on other PCs.
- How sharp the centre mirror can get. The game draws that picture itself, at a low resolution this tool does not change.
- The eye rule comes from six cars. If another car breaks it, its side mirrors can be a few degrees off.
- How most cars look. 16 were seen, most with earlier versions.
- The effect on frame rate.
- Why the mirrors look softer or smeared in some frames. It shows in recordings made with frame generation on, which is a likely cause but not proven. There is no fix yet.
- Whether Smart App Control lets the installer start. That was only tried with the restriction switched on by hand.

A screenshot and your car's name in an issue would settle these quickly.

## Risk

Changing game files is against Forza's Code of Conduct, accounts have been banned, and the game has an [anti-cheat](https://forza.net/news/forza-horizon-6-anti-cheat-update). I can't tell you this is safe online. Use it offline and at your own risk.

## Credits

Most of the code and text was written by Claude, an AI, and tested in the game by a person. Thanks to the authors of [ForzaTech-extraction-tools](https://github.com/Doliman100/ForzaTech-extraction-tools), [forzatech-formats](https://github.com/Kalmarv/forzatech-formats) and [fh6-model-tools](https://github.com/noidex0/fh6-model-tools), whose public notes helped me check how the files are laid out. None of their code is included. 

Forza Horizon 6 © Microsoft Corporation. The pictures here were made with it. This is a fan project, not endorsed by or affiliated with Microsoft, Xbox, Turn 10 or Playground Games. See Microsoft's [Game Content Usage Rules](https://www.xbox.com/en-US/developers/rules).

MIT licence.
