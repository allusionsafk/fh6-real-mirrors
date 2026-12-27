<#
Real Mirrors for Forza Horizon 6. Most people only need to double-click Install.cmd or Uninstall.cmd.

Turns the side mirror glass (and with -Mirrors All the centre mirror) into real, ray-traced glass aimed at the driver's eye. Everything is built on your PC from
your own game files. It also makes the game draw the whole cabin in the driver's view, so looking back shows seats and doors instead of holes (cabin-parts.csv).
New files go in "mediapc" (loose files for mirrors, a whole package for cars with cabin parts); no original file is changed. Works in the PowerShell that Windows includes.

If Windows says that running scripts is disabled, start it like this: powershell -ExecutionPolicy Bypass -File .\RealMirrors.ps1 Install -NoCabin

  .\RealMirrors.ps1 Preview            count what would be built, write nothing
  .\RealMirrors.ps1 Install            build and install for every car (replaces an earlier install of this mod)
  .\RealMirrors.ps1 Install -Car FER_F40_87,NIS_GTRNISMO_24   only these cars (removes the mod from all others)
  .\RealMirrors.ps1 Install -NoCabin   mirrors only (-OnlyCabin: cabin only)
  .\RealMirrors.ps1 Install -NoLiveSide    side mirrors with ray-traced reflections only, as in 0.7
  .\RealMirrors.ps1 Install -LiveSideCar DOD_ViperACR_16    live picture in the side mirrors of these cars only
  .\RealMirrors.ps1 Install -NoWarningText  leave out the US warning text on the passenger mirror (mirror-marks.csv lists the cars)
  .\RealMirrors.ps1 Install -NoRearView -KeepWindows   leave the centre mirror and the side window glass as they are
  .\RealMirrors.ps1 Install -CabinCar FER_F50_95   full cabin in these cars only
  .\RealMirrors.ps1 Install -TrueCentreCar AUD_RS3Sedan_20   trial: real reflecting glass in the centre mirror of these cars
  .\RealMirrors.ps1 Check              compare every installed file with the record made at install
  .\RealMirrors.ps1 Undo               remove exactly the files this tool installed

More options for Install:
  -Game "D:\Games\Forza Horizon 6"   the game's folder, if it is not found by itself
  -CentreBrightness 0.6    how bright the centre mirror's picture is (the game uses 0.156; 0 = leave it alone)
  -Brightness 1            how bright the side glass is (1 = the most the game allows)
  -SideRadius 1.4          curve of the side mirrors in metres; smaller shows more, farther away
  -OwnCarShare 0.12        how much of the side mirror is meant for your own car
  -SidePitch 0             side mirror tilt in degrees; lower shows more road
  -EyeUp 0 -EyeForward 0   move the assumed eye position, in metres
  -Seat auto               which side the driver sits on: auto, LF (left) or RF (right)
  -Mirrors Side            Side, Centre or All: which mirrors get real glass
  -KeepFreeGB 5            stop if less than this would stay free on the drive
#>
param([ValidateSet('Preview', 'Install', 'Check', 'Undo')][string]$Action = 'Preview', [string]$Game, [string[]]$Car, [ValidateSet('All', 'Side', 'Centre')][string]$Mirrors = 'Side',
    [ValidateSet('auto', 'LF', 'RF')][string]$Seat = 'auto', [double]$SideRadius = 1.4, [double]$OwnCarShare = 0.12, [double]$SidePitch = 0, [double]$EyeUp = 0, [double]$EyeForward = 0, [float]$Brightness = 1, [float]$CentreBrightness = 0.6, [int]$KeepFreeGB = 5, [switch]$NoCabin, [string[]]$CabinCar, [switch]$OnlyCabin, [switch]$NoRearView, [switch]$NoLiveSide, [string[]]$LiveSideCar, [float]$LiveBrightness = 0.6, [switch]$KeepWindows, [string[]]$TrueCentreCar, [string[]]$DigitalCar = @('CHE_Corvette_20', 'CHE_CorvetteERay_23', 'CHE_CorvetteZ06_23', 'GMC_HummerEV_22', 'AST_Valhalla_21', 'AST_Valkyrie_23', 'MCL_W1_25', 'MCL_Speedtail_19', 'LOT_Evija_20', 'LOT_EvijaFE_20', 'HON_e_22'), [switch]$NoWarningText,
    [switch]$Friendly) # Friendly = started by double-click: short messages, and a folder window if the game is not found
if ($ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { throw 'Windows only lets scripts run in a restricted mode on this PC (Smart App Control, or a work or school policy). Real Mirrors cannot work that way. Nothing was changed.' }
$ErrorActionPreference = 'Stop'; $version = '0.9.0'; $testedBuild = '6.498.592.0'; $exe = 'forzahorizon6.exe'; $remember = Join-Path $PSScriptRoot 'game-folder.txt'
function Test-Game([string]$p) { $p -and (Test-Path -LiteralPath (Join-Path $p $exe)) -and (Test-Path -LiteralPath (Join-Path $p 'media\Cars')) }
function Find-Game {
    if (Test-Path -LiteralPath $remember) { $p = (Get-Content -LiteralPath $remember -TotalCount 1 -Encoding UTF8); if (Test-Game $p) { return $p } }
    $look = New-Object Collections.Generic.List[string]
    # Steam: every library folder Steam knows about
    foreach ($k in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam') {
        $v = Get-ItemProperty -Path $k -ErrorAction SilentlyContinue; $s = if ($v.SteamPath) { $v.SteamPath } else { $v.InstallPath }; if (-not $s) { continue }
        $libs = @($s); $vdf = Join-Path $s 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) { $libs += @([regex]::Matches([IO.File]::ReadAllText($vdf), '"path"\s+"([^"]+)"') | ForEach-Object { $_.Groups[1].Value.Replace('\\', '\') }) }
        foreach ($l in $libs) { $c = "$l\steamapps\common"; if (Test-Path -LiteralPath $c) { Get-ChildItem -LiteralPath $c -Directory -Filter '*Forza*' -ErrorAction SilentlyContinue | ForEach-Object { $look.Add($_.FullName) } } }
    }
    # Xbox app and common hand-picked places, on every fixed drive
    foreach ($d in [IO.DriveInfo]::GetDrives() | Where-Object { $_.DriveType -eq 'Fixed' -and $_.IsReady }) {
        foreach ($f in 'XboxGames', 'Games', 'SteamLibrary\steamapps\common') { $c = Join-Path $d.Name $f; if (Test-Path -LiteralPath $c) { Get-ChildItem -LiteralPath $c -Directory -Filter '*Forza*' -ErrorAction SilentlyContinue | ForEach-Object { $look.Add($_.FullName); $look.Add("$($_.FullName)\Content") } } }
    }
    $look | Where-Object { Test-Game $_ } | Select-Object -First 1
}
if (-not $Game) { $Game = Find-Game }
if (-not (Test-Game $Game) -and $Friendly) {
    'I could not find Forza Horizon 6. Choose its folder in the window that just opened (the folder with forzahorizon6.exe in it).'
    Add-Type -AssemblyName System.Windows.Forms; $w = New-Object Windows.Forms.FolderBrowserDialog; $w.Description = 'Choose the Forza Horizon 6 folder (the one with forzahorizon6.exe in it)'; $w.ShowNewFolderButton = $false
    $top = New-Object Windows.Forms.Form; $top.TopMost = $true; if ($w.ShowDialog($top) -eq 'OK') { $Game = $w.SelectedPath; if (-not (Test-Game $Game) -and (Test-Game "$Game\Content")) { $Game = "$Game\Content" } }; $top.Dispose()
}
if (-not (Test-Game $Game)) { throw 'Forza Horizon 6 was not found. Add its folder, for example: -Game "D:\Games\Forza Horizon 6". Nothing was changed.' }
$Game = (Resolve-Path -LiteralPath $Game).ProviderPath.TrimEnd('\'); if ($Friendly) { try { [IO.File]::WriteAllText($remember, $Game) } catch { } }
$root = Join-Path $Game 'mediapc\Cars'; $manifest = Join-Path $Game 'mediapc\RealMirrors.manifest.json'
"Game: $Game"
function Assert-Closed { foreach ($p in Get-Process forzahorizon6 -ErrorAction SilentlyContinue) { $at = try { $p.Path } catch { $null }; if (-not $at -or (Split-Path $at) -eq $Game) { throw 'Forza Horizon 6 is running. Close it, then try again. Nothing was changed.' } } }
function Get-Sha([string]$p) { $s = [Security.Cryptography.SHA256]::Create(); $f = [IO.File]::OpenRead($p); try { [BitConverter]::ToString($s.ComputeHash($f)).Replace('-', '') } finally { $f.Dispose(); $s.Dispose() } }
function Get-Build { (Get-Item -LiteralPath (Join-Path $Game $exe)).VersionInfo.FileVersion }
function Get-Record {
    if (-not (Test-Path -LiteralPath $manifest)) { return }
    $m = try { [IO.File]::ReadAllText($manifest) | ConvertFrom-Json } catch { $null }
    if (-not $m.files) { throw "The install record is damaged: $manifest. Without it I cannot tell which files are mine, so nothing was changed." }; $m
}
function Save-Record($m) { # written under another name first, so a crash never leaves half a record
    $t = "$manifest.new"
    try { [IO.File]::WriteAllText($t, ($m | ConvertTo-Json -Depth 5)); if ([IO.File]::Exists($manifest)) { [IO.File]::Replace($t, $manifest, [NullString]::Value) } else { [IO.File]::Move($t, $manifest) } }
    catch [UnauthorizedAccessException] { throw "Windows does not let me write in $(Split-Path $manifest). Check that your account may change files there, then try again." }
}
function Get-Inside([string]$rel) { $p = [IO.Path]::GetFullPath((Join-Path $root $rel)); if (-not $p.StartsWith($root + '\', 'OrdinalIgnoreCase')) { throw "Unsafe path in the record: $rel" }; $p }
function Get-Wrong($files) { foreach ($f in $files) { $p = Get-Inside $f.path; if (-not [IO.File]::Exists($p)) { "missing: $($f.path)" } elseif ((Get-Sha $p) -ne $f.sha256) { "changed: $($f.path)" } } }
function Remove-Install($m) {
    # Deletes only files that still match the record. Files edited since are kept and stay in the record.
    $kept = @(); $dirs = @{}
    foreach ($f in $m.files) { $p = Get-Inside $f.path; $part = $p + '.realmirrors-part'; if ([IO.File]::Exists($part)) { [IO.File]::Delete($part) }
        if ([IO.File]::Exists($p)) { if ((Get-Sha $p) -ne $f.sha256) { $kept += $f; continue }; [IO.File]::Delete($p) }
        $d = [IO.Path]::GetDirectoryName($p); while ($d.Length -gt $root.Length) { $dirs[$d] = 1; $d = [IO.Path]::GetDirectoryName($d) } }
    foreach ($d in @($dirs.Keys) | Sort-Object Length -Descending) { if ([IO.Directory]::Exists($d) -and -not @([IO.Directory]::GetFileSystemEntries($d)).Count) { [IO.Directory]::Delete($d) } }
    if ($kept.Count) { $m.files = $kept; Save-Record $m } else { [IO.File]::Delete($manifest) }
    , $kept
}
if ($Action -eq 'Check') {
    $m = Get-Record; if (-not $m) { 'Real Mirrors is not installed.'; return }
    $bad = @(Get-Wrong $m.files); $b = Get-Build; if ($b -ne $m.gameBuild) { "The game was updated ($($m.gameBuild) -> $b). Install again to rebuild the mirrors." }
    "$(@($m.files).Count) files recorded, $($bad.Count) missing or changed."; $bad | Select-Object -First 20; return
}
if ($Action -eq 'Undo') {
    $m = Get-Record; if (-not $m) { 'Real Mirrors is not installed, so there is nothing to remove.'; return }
    Assert-Closed; $n = @($m.files).Count; 'Removing...'; $kept = Remove-Install $m
    if ($kept.Count) { "Removed, except files that were changed after install:"; $kept | ForEach-Object { $_.path } } else { "Done. Removed all $n files. The game's own mirrors and cabins are back." }
    return
}
$write = $Action -eq 'Install'
# The builder is only needed from here on; Check and Uninstall work without it.
if (-not ('RealMirrors.Batch' -as [type])) { if ($PSVersionTable.PSVersion.Major -ge 6) { Add-Type -Path "$PSScriptRoot\MirrorCore.cs" } else { Add-Type -Path "$PSScriptRoot\MirrorCore.cs" -ReferencedAssemblies System.Core, System.IO.Compression, System.IO.Compression.FileSystem } }
if (-not $write -and (Get-Record)) { 'Real Mirrors is installed, so this only counts parts it does not already have. Use Check to look at the install.' }
$o = New-Object RealMirrors.Options; $o.OuterRadius = $SideRadius; $o.OuterCarShare = $OwnCarShare; $o.OuterPitch = $SidePitch; $o.Seat = $Seat; $o.EyeUp = $EyeUp; $o.EyeForward = $EyeForward; $o.Tint = $Brightness; $o.LoadLight("$PSScriptRoot\light-spots.csv"); if (Test-Path -LiteralPath "$PSScriptRoot\mirror-aim.csv") { $o.LoadAim("$PSScriptRoot\mirror-aim.csv") }; $o.LoadParts("$PSScriptRoot\cabin-parts.csv", [string[]]@($CabinCar | ForEach-Object { $_ -split ',' } | Where-Object { $_ })); $o.Cabin = -not $NoCabin; $o.Glass = -not $OnlyCabin
if (-not $OnlyCabin -and -not $NoRearView -and $Mirrors -eq 'Side') { $o.Rear = [RealMirrors.Rear]::Load("$PSScriptRoot\rear-view.bin"); foreach ($c in @($TrueCentreCar | ForEach-Object { $_ -split ',' } | Where-Object { $_ })) { [void]$o.TrueCentre.Add($c) }; foreach ($c in @($DigitalCar | ForEach-Object { $_ -split ',' } | Where-Object { $_ })) { [void]$o.Digital.Add($c) } }; if (-not $OnlyCabin -and -not $NoLiveSide -and $Mirrors -ne 'Centre' -and (Test-Path -LiteralPath "$PSScriptRoot\side-view.bin")) { $v = [RealMirrors.View]::LoadViews("$PSScriptRoot\side-view.bin"); $only = @($LiveSideCar | ForEach-Object { $_ -split ',' } | Where-Object { $_ }); if ($only.Count) { foreach ($k in @($v.Keys)) { if ($k.Split('/')[0] -notin $only) { [void]$v.Remove($k) } } }; $o.Views = $v; $o.ViewBright = $LiveBrightness; if (-not $NoWarningText -and (Test-Path -LiteralPath "$PSScriptRoot\mirror-marks.csv")) { foreach ($l in [IO.File]::ReadAllLines("$PSScriptRoot\mirror-marks.csv")) { if ($l -match '^([A-Za-z]\w+),' -and $l -notlike 'car,*') { [void]$o.Etched.Add($Matches[1]) } } } }; if (-not $OnlyCabin -and -not $KeepWindows) { $o.Window = [float[]](0.70, 0.76, 0.74) }; if (-not $OnlyCabin -and -not $NoRearView -and $CentreBrightness -gt 0) { $o.Centre = [float[]]($CentreBrightness, $CentreBrightness, $CentreBrightness) }
$Car = @($Car | ForEach-Object { $_ -split ',' } | Where-Object { $_ }); $zips = @(Get-ChildItem -LiteralPath "$Game\media\Cars" -Filter *.zip | Where-Object { -not $Car.Count -or $_.BaseName -in $Car })
if (-not $zips.Count) { throw 'No matching cars. Nothing was changed.' }
if ($write) {
    Assert-Closed
    $b = Get-Build; if ($b -ne $testedBuild) { Write-Warning "This was made for game version $testedBuild and yours is $b. It may not fit. If the game does not load, run Uninstall." }
    # Checked before the earlier install is removed, counting the space that will free.
    $m = Get-Record; $mine = ($m.files | Measure-Object bytes -Sum).Sum; $free = (New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($Game))).AvailableFreeSpace + $mine
    $about = if ($NoCabin) { 0.5GB } elseif ($Car.Count) { 50MB * $zips.Count } else { 7GB }
    if ($free -lt $about + $KeepFreeGB * 1GB) { throw "Not enough free space: this needs about $([math]::Round($about / 1GB, 1)) GB and leaves at least $KeepFreeGB GB free. Without the full cabins (-NoCabin) it needs about 0.5 GB. Nothing was changed." }
    if ($m) { 'Removing the earlier install first...'; $kept = Remove-Install $m; if ($kept.Count) { throw "$($kept.Count) earlier mirror files were changed by something else, for example $($kept[0].path). Delete or move them, then try again." } }
}
# A whole-car package in mediapc would hide or fight with loose files, so those cars are left alone.
$taken = @(Get-ChildItem -LiteralPath $root -Filter *.zip -ErrorAction SilentlyContinue | ForEach-Object { $_.BaseName }); $paths = [string[]]@($zips | Where-Object { $_.BaseName -notin $taken } | ForEach-Object { $_.FullName })
function Invoke-Batch($want, $text) {
    $r = [RealMirrors.Batch]::Start("$Game\media\Cars\_library\Materials.zip", $paths, $root, $o, $Mirrors, $want)
    while (-not $r.Finished) { Write-Progress -Activity 'Real Mirrors' -Status "$text ($($r.Done) of $($r.Total) cars)" -PercentComplete (100 * $r.Done / [Math]::Max(1, $r.Total)); Start-Sleep -Milliseconds 150 }
    Write-Progress -Activity 'Real Mirrors' -Completed; $r
}
if ($write) { 'Building mirrors and cabins from your own game files. This takes one to two minutes...' }
$plan = Invoke-Batch $null 'Measuring mirrors'; $loose = @($plan.Loose | Sort-Object); $files = @($plan.Files); $notes = @($plan.Notes)
if ($write -and $files.Count) {
    $need = ($files | Measure-Object Bytes -Sum).Sum; if ((New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($Game))).AvailableFreeSpace -lt $need + $KeepFreeGB * 1GB) { throw "Not enough free space: this needs $([math]::Round($need / 1GB, 1)) GB and leaves at least $KeepFreeGB GB free. Nothing was installed$(if ($m) { ', and the earlier version is already removed' })." }
    # The record is saved before the first file, so Undo works even if this is interrupted.
    try { $null = [IO.Directory]::CreateDirectory($root) } catch [UnauthorizedAccessException] { throw "Windows does not let me write in $(Split-Path $root). Check that your account may change files there, then try again. Nothing was installed." }; $list = @($files | ForEach-Object { [pscustomobject]@{ path = $_.Path; sha256 = $_.Sha256; bytes = $_.Bytes; mirror = $_.Mirror } })
    foreach ($f in $list) { $null = Get-Inside $f.path } # a car package with odd names must not lead outside mediapc\Cars
    Save-Record ([ordered]@{ tool = 'Real Mirrors'; version = $version; installed = (Get-Date -Format o); gameBuild = Get-Build; files = $list })
    $want = @{}; foreach ($f in $files) { $want[$f.Path] = $f.Sha256 }; $made = Invoke-Batch $want 'Installing'; $bad = @(Get-Wrong $list)
    if ($bad.Count) { throw "$($bad.Count) files did not install correctly ($($bad[0])). $(@($made.Notes)[0]) Run Uninstall, then try again." }
}
$cars = @($files | Where-Object Mirror -ne 'window' | ForEach-Object { $_.Path.Split('\')[0] -replace '\.zip$' } | Select-Object -Unique).Count; $kinds = @{}; $files | Group-Object Mirror | ForEach-Object { $kinds[$_.Name] = $_.Count }; $sides = @($files | Where-Object Mirror -notin 'cabin', 'rear', 'window', 'display').Count; $mb = [math]::Round(($files | Measure-Object Bytes -Sum).Sum / 1MB)
"$(if ($write) { 'Done. Installed' } else { 'Would install' }) $sides side mirrors, $([int]$kinds['rear']) rear mirrors, $([int]$kinds['display']) camera displays, $([int]$kinds['cabin']) full cabins (with their own mirrors)$(if ($kinds['window']) { ' and brighter shared glass' }) for $cars of $($zips.Count) cars ($mb MB)."
$skipped = @($zips | Where-Object { $_.BaseName -in $taken } | ForEach-Object { $_.BaseName }); if ($skipped.Count) { "Left alone because another mod replaces the whole car: $($skipped -join ', ')" }
if ($loose.Count) { "No full cabin because another mod already has files for the car: $($loose -join ', ')" }
if ($notes.Count) { if ($Friendly) { "$($notes.Count) parts keep the game's own mirror." } else { "$($notes.Count) parts keep the game's own mirror. First few:"; $notes | Select-Object -First 8 } }
if ($write) { 'In the game, turn Ray Traced Reflections on (High or better).' }
