#requires -Version 7.2
<#
Real Mirrors for Forza Horizon 6. Turns the cockpit mirror glass into real, ray-traced glass aimed at the driver's eye.
Everything is built on your PC from your own game files. New loose files go in "mediapc"; no original file is changed.

  .\RealMirrors.ps1 Preview            count what would be built, write nothing
  .\RealMirrors.ps1 Install            build and install for every car
  .\RealMirrors.ps1 Install -Car FER_F40_87,NIS_GTRNISMO_24
  .\RealMirrors.ps1 Check              compare every installed file with the record made at install
  .\RealMirrors.ps1 Undo               remove exactly the files this tool installed
#>
param([ValidateSet('Preview', 'Install', 'Check', 'Undo')][string]$Action = 'Preview', [string]$Game, [string[]]$Car, [ValidateSet('All', 'Side', 'Centre')][string]$Mirrors = 'All',
    [ValidateSet('auto', 'LF', 'RF')][string]$Seat = 'auto', [double]$SideRadius = 1.4, [double]$OwnCarShare = 0.15, [double]$SidePitch = -1.5, [double]$EyeUp = 0, [double]$EyeForward = 0, [float]$Brightness = 0.85, [int]$KeepFreeGB = 5)
$ErrorActionPreference = 'Stop'; $record = 'RealMirrors.manifest.json'
if (-not $Game) { $Game = @('C:\Games\Forza Horizon 6', 'C:\Program Files (x86)\Steam\steamapps\common\ForzaHorizon6', 'C:\XboxGames\Forza Horizon 6\Content') | Where-Object { Test-Path "$_\forzahorizon6.exe" } | Select-Object -First 1 }
if (-not $Game -or -not (Test-Path -LiteralPath "$Game\media\Cars")) { throw 'Game folder not found. Pass it with -Game "D:\...\Forza Horizon 6".' }
$Game = (Resolve-Path -LiteralPath $Game).Path; $root = Join-Path $Game 'mediapc\Cars'; $manifest = Join-Path $Game "mediapc\$record"
function Assert-Closed { if (Get-Process forzahorizon6 -ErrorAction SilentlyContinue) { throw 'Forza Horizon 6 is running. Close it first.' } }
function Get-Inside([string]$rel) { $p = [IO.Path]::GetFullPath((Join-Path $root $rel)); if (-not $p.StartsWith($root + '\', 'OrdinalIgnoreCase')) { throw "Unsafe path in the record: $rel" }; $p }
function Remove-Installed($files) {
    $kept = @(); $dirs = @{}
    foreach ($f in $files) { $p = Get-Inside $f.path; if (-not (Test-Path -LiteralPath $p)) { continue }; if ((Get-FileHash -LiteralPath $p).Hash -ne $f.sha256) { $kept += $f; continue }; Remove-Item -LiteralPath $p -Force; $d = Split-Path $p; while ($d.Length -gt $root.Length) { $dirs[$d] = 1; $d = Split-Path $d } }
    foreach ($d in $dirs.Keys | Sort-Object Length -Descending) { if ((Test-Path -LiteralPath $d) -and -not (Get-ChildItem -LiteralPath $d -Force | Select-Object -First 1)) { Remove-Item -LiteralPath $d -Force } }
    , $kept
}
if ($Action -in 'Check', 'Undo') {
    if (-not (Test-Path -LiteralPath $manifest)) { 'Real Mirrors is not installed.'; return }
    $m = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    if ($Action -eq 'Check') {
        $bad = @($m.files | ForEach-Object -ThrottleLimit 8 -Parallel { $p = Join-Path $using:root $_.path; if (-not (Test-Path -LiteralPath $p)) { "missing: $($_.path)" } elseif ((Get-FileHash -LiteralPath $p).Hash -ne $_.sha256) { "changed: $($_.path)" } })
        $b = (Get-Item -LiteralPath "$Game\forzahorizon6.exe").VersionInfo.FileVersion; if ($b -ne $m.gameBuild) { "The game was updated ($($m.gameBuild) -> $b). Run Undo, then Install again." }
        "$($m.files.Count) files recorded, $($bad.Count) missing or changed."; $bad | Select-Object -First 20; return
    }
    Assert-Closed; $kept = Remove-Installed $m.files
    if ($kept.Count) { $m.files = $kept; $m | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifest; "Removed, except $($kept.Count) files that were changed after install:"; $kept.path } else { Remove-Item -LiteralPath $manifest -Force; "Removed all $($m.files.Count) files. The game's own mirrors are back." }
    return
}
if (-not ('RealMirrors.Car' -as [type])) { Add-Type -Path "$PSScriptRoot\MirrorCore.cs" -ReferencedAssemblies System.IO.Compression, System.IO.Compression.ZipFile, System.Linq, System.Collections, System.Text.RegularExpressions, System.Runtime }
if ($Action -eq 'Install') { Assert-Closed; if (Test-Path -LiteralPath $manifest) { throw 'Real Mirrors is already installed. Run Undo first.' } }
$z = [IO.Compression.ZipFile]::OpenRead("$Game\media\Cars\_library\Materials.zip")
try { $s = $z.GetEntry('_fmnext/label/label_ch1.materialbin').Open(); $ms = [IO.MemoryStream]::new(); $s.CopyTo($ms); $label = $ms.ToArray() } finally { $z.Dispose() }
$o = [RealMirrors.Options]::new(); $o.OuterRadius = $SideRadius; $o.OuterCarShare = $OwnCarShare; $o.OuterPitch = $SidePitch; $o.Seat = $Seat; $o.EyeUp = $EyeUp; $o.EyeForward = $EyeForward; $o.Tint = $Brightness
$Car = @($Car | ForEach-Object { $_ -split ',' } | Where-Object { $_ }); $zips = Get-ChildItem -LiteralPath "$Game\media\Cars" -Filter *.zip | Where-Object { -not $Car -or $_.BaseName -in $Car }
if (-not $zips) { throw 'No matching cars.' }
# A whole-car package in mediapc would hide or fight with loose files, so those cars are left alone.
$taken = @(Get-ChildItem -LiteralPath $root -Filter *.zip -ErrorAction SilentlyContinue | ForEach-Object BaseName)
$write = $Action -eq 'Install'; if ($write -and (Get-PSDrive ($Game.Substring(0, 1))).Free -lt ($KeepFreeGB * 1GB + 500MB)) { throw "Less than $KeepFreeGB GB would be left free. Free some space or install fewer cars with -Car." }
$notes = [Collections.Concurrent.ConcurrentBag[object]]::new()
function Build-All($wanted) {
    # Without $wanted: list what would be made. With $wanted (path -> hash): write exactly those files, never over an existing one.
    $done = [Collections.Concurrent.ConcurrentBag[object]]::new()
    $zips | Where-Object BaseName -notin $taken | ForEach-Object -ThrottleLimit ([Math]::Min(12, [Environment]::ProcessorCount)) -Parallel {
        $d = $using:done; $n = $using:notes; $mode = $using:Mirrors; $want = $using:wanted; $base = $using:root; $name = $_.BaseName
        try {
            foreach ($r in [RealMirrors.Car]::Build($_.FullName, $using:o, $using:label)) {
                if (-not $r.Data) { if (-not $want) { $n.Add("$($r.Car): $($r.Entry | Split-Path -Leaf): $($r.Note)") }; continue }
                if (($mode -eq 'Side' -and $r.Mirror -match 'centre') -or ($mode -eq 'Centre' -and $r.Mirror -ne 'centre')) { continue }
                $rel = "$($r.Car)\$($r.Entry.Replace('/', '\'))"; $p = Join-Path $base $rel; $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($r.Data))
                if (-not $want) { if (Test-Path -LiteralPath $p) { $n.Add("${rel}: another mod already has this file, left alone"); continue } }
                elseif ($want[$rel] -ne $hash) { continue }
                else { $null = [IO.Directory]::CreateDirectory((Split-Path $p)); $f = [IO.File]::Open($p, 'CreateNew'); try { $f.Write($r.Data, 0, $r.Data.Length) } finally { $f.Dispose() } }
                $d.Add([pscustomobject]@{ path = $rel; sha256 = $hash; bytes = $r.Data.Length; mirror = $r.Mirror })
            }
        } catch { $n.Add("${name}: $($_.Exception.Message)") }
    }
    , @($done | Sort-Object path)
}
$files = Build-All $null; $cars = @($files | ForEach-Object { ($_.path -split '\\')[0] } | Select-Object -Unique)
if ($write -and $files) {
    # The record is saved before the first file, so Undo works even if this is interrupted.
    $null = [IO.Directory]::CreateDirectory($root)
    [ordered]@{ tool = 'Real Mirrors'; version = '0.1.0'; installed = (Get-Date -Format o); gameBuild = (Get-Item -LiteralPath "$Game\forzahorizon6.exe").VersionInfo.FileVersion; files = $files } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifest
    $want = @{}; $files | ForEach-Object { $want[$_.path] = $_.sha256 }; $null = Build-All $want
    $bad = @($files | ForEach-Object -ThrottleLimit 8 -Parallel { $p = Join-Path $using:root $_.path; if (-not (Test-Path -LiteralPath $p) -or (Get-FileHash -LiteralPath $p).Hash -ne $_.sha256) { $_.path } })
    if ($bad) { throw "$($bad.Count) files did not verify, for example $($bad[0]). Run Undo." }
}
"$(if ($write) { 'Installed' } else { 'Would install' }) $($files.Count) mirror files for $($cars.Count) of $(@($zips).Count) cars, $([math]::Round(($files | Measure-Object bytes -Sum).Sum / 1MB)) MB."
if ($taken) { "Left alone because another mod replaces the whole car: $(@($zips.BaseName | Where-Object { $_ -in $taken }) -join ', ')" }
if ($notes.Count) { "$($notes.Count) parts keep the game's own mirror. First few:"; $notes | Sort-Object | Select-Object -First 8 }
if ($write) { 'In the game: Settings > Graphics > Ray Traced Reflections must be on (High or better). To go back: .\RealMirrors.ps1 Undo' }
