# Checks what can be checked without the game: the script and the builder load, and the data files are whole and agree with docs\cars.csv.
$ErrorActionPreference = 'Stop'; $root = Split-Path $PSScriptRoot; $bad = @()
function Test-That([string]$what, [bool]$ok) { "$(if ($ok) { 'ok  ' } else { 'FAIL' }) $what"; if (-not $ok) { $script:bad += $what } }
$errors = $null; [void][Management.Automation.Language.Parser]::ParseFile((Join-Path $root 'RealMirrors.ps1'), [ref]$null, [ref]$errors); Test-That 'RealMirrors.ps1 has no syntax errors' (-not $errors.Count)
$odd = @(Get-ChildItem $root -File | Where-Object { $_.Extension -in '.ps1', '.cs', '.cmd' } | Where-Object { [IO.File]::ReadAllText($_.FullName) -match '[^\x00-\x7F]' }); Test-That 'scripts hold plain ASCII only (Windows PowerShell 5.1 misreads anything else)' (-not $odd.Count)
# the same way the installer loads it
$core = Join-Path $root 'MirrorCore.cs'; if ($PSVersionTable.PSVersion.Major -ge 6) { Add-Type -Path $core } else { Add-Type -Path $core -ReferencedAssemblies System.Core, System.IO.Compression, System.IO.Compression.FileSystem }; Test-That 'MirrorCore.cs compiles' ([bool]('RealMirrors.Batch' -as [type]))
$cars = @(Import-Csv (Join-Path $root 'docs/cars.csv')); $names = @{}; foreach ($c in $cars) { $names[$c.car.ToLowerInvariant()] = 1 }
function Test-Cars([string]$what, $keys) { $u = @($keys | ForEach-Object { ($_ -split '[/,]')[0].ToLowerInvariant() } | Select-Object -Unique); $lost = @($u | Where-Object { -not $names.ContainsKey($_) }); Test-That "$what names only known cars ($($u.Count))$(if ($lost.Count) { ': ' + ($lost -join ', ') })" (-not $lost.Count) }
$o = New-Object RealMirrors.Options; $o.LoadLight((Join-Path $root 'light-spots.csv')); $o.LoadAim((Join-Path $root 'mirror-aim.csv')); $o.LoadParts((Join-Path $root 'cabin-parts.csv'), $null)
Test-Cars 'rear-view.bin' ([RealMirrors.Rear]::Load((Join-Path $root 'rear-view.bin'))).Keys
Test-Cars 'side-view.bin' ([RealMirrors.View]::LoadViews((Join-Path $root 'side-view.bin'))).Keys
if (Test-Path (Join-Path $root 'flank-view.bin')) { Test-Cars 'flank-view.bin' ([RealMirrors.Flank]::LoadFlanks((Join-Path $root 'flank-view.bin'))).Keys }
Test-Cars 'mirror-aim.csv' $o.Aim.Keys; Test-Cars 'cabin-parts.csv' $o.Parts
$full = @($o.Parts | ForEach-Object { ($_ -split ',')[0] } | Select-Object -Unique).Count; $said = @($cars | Where-Object cabin -eq 'completed').Count; Test-That "docs\cars.csv lists every completed cabin ($said of $full)" ($said -eq $full)
$readme = [IO.File]::ReadAllText((Join-Path $root 'README.md')); Test-That "README.md gives the right number of cars and cabins ($($cars.Count), $full)" ($readme.Contains("all $($cars.Count) car files") -and $readme.Contains("$($o.Parts.Count) parts in $full cars"))
if ($bad.Count) { "$($bad.Count) checks failed."; exit 1 }; 'All checks passed.'
