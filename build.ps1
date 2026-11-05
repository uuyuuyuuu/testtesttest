# Re:Zero Authorities - one-click build + install.  Double-click build.bat instead of running this directly.
#
# What it does:
#   1. Checks the .NET SDK is installed.
#   2. Finds RimWorld (Steam registry + all Steam libraries, GOG, common folders, or asks once and remembers).
#   3. Detects 1.6 (Unity) vs 1.7 (Waylith/.NET 10) from the game's own files.
#   4. Builds the DLL against the game's own assemblies into 1.6\Assemblies or 1.7\Assemblies.
#   5. Copies the mod into <RimWorld>\Mods\ReZeroAuthorities (skipped if it already lives there).
#
# Optional switches:  build.bat -RimWorld "D:\Games\RimWorld"   -Version 1.6   -NoInstall

param(
    [string]$RimWorld = "",
    [string]$Version = "",
    [switch]$NoInstall
)

$ErrorActionPreference = 'Continue'   # native tools (dotnet, robocopy) report via exit codes, checked below
$ModDir   = $PSScriptRoot
$ModName  = 'ReZeroAuthorities'
$SavedRw  = Join-Path $ModDir 'rimworld_path.txt'
$Csproj   = Join-Path $ModDir 'Source\ReZeroAuthorities.csproj'

function Say($msg, $color = 'Gray') { Write-Host $msg -ForegroundColor $color }
function Fail($msg) { Write-Host ""; Write-Host $msg -ForegroundColor Red; exit 1 }

Say ""
Say "  Re:Zero - Authorities of the Witch  |  build" 'Yellow'
Say "  --------------------------------------------" 'DarkYellow'

# ---------- 1. .NET SDK ----------
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
$sdks = @()
if ($dotnet) { $sdks = @(& dotnet --list-sdks 2>$null) }
if (-not $dotnet -or $sdks.Count -eq 0) {
    Fail ("The .NET SDK is not installed.`n`nOpen a terminal (Win+R, type cmd, Enter), paste this, then double-click build.bat again:`n`n" +
          "    winget install Microsoft.DotNet.SDK.10`n`n(or download it from https://dotnet.microsoft.com/download/dotnet/10.0)")
}
$maxSdk = ($sdks | ForEach-Object { if ($_ -match '^(\d+)\.') { [int]$Matches[1] } } | Measure-Object -Maximum).Maximum
Say "  .NET SDK found (newest major version: $maxSdk)"

# ---------- 2. Find RimWorld ----------
function Find-Managed([string]$root) {
    if (-not $root -or -not (Test-Path -LiteralPath $root)) { return $null }
    $modsDir = Join-Path $root 'Mods'
    $hit = Get-ChildItem -LiteralPath $root -Filter 'Assembly-CSharp.dll' -Recurse -Depth 5 -ErrorAction SilentlyContinue |
           Where-Object { -not $_.FullName.StartsWith($modsDir, [StringComparison]::OrdinalIgnoreCase) } |
           Select-Object -First 1
    if ($hit) { return $hit.DirectoryName }
    return $null
}

$candidates = New-Object System.Collections.Generic.List[string]
if ($RimWorld) { $candidates.Add($RimWorld) }
if (Test-Path -LiteralPath $SavedRw) { $candidates.Add((Get-Content -LiteralPath $SavedRw -Raw).Trim()) }

# Mod already sitting in <RimWorld>\Mods ?
$parent = Split-Path $ModDir -Parent
if ((Split-Path $parent -Leaf) -eq 'Mods') { $candidates.Add((Split-Path $parent -Parent)) }

# Steam: registry -> every library in libraryfolders.vdf
$steamRoots = New-Object System.Collections.Generic.List[string]
foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
    try {
        $p = Get-ItemProperty -Path $key -ErrorAction Stop
        if ($p.SteamPath)   { $steamRoots.Add(($p.SteamPath -replace '/', '\')) }
        if ($p.InstallPath) { $steamRoots.Add($p.InstallPath) }
    } catch {}
}
if (${env:ProgramFiles(x86)}) { $steamRoots.Add((Join-Path ${env:ProgramFiles(x86)} 'Steam')) }
if ($env:ProgramFiles)        { $steamRoots.Add((Join-Path $env:ProgramFiles 'Steam')) }
foreach ($s in ($steamRoots | Select-Object -Unique)) {
    $candidates.Add((Join-Path $s 'steamapps\common\RimWorld'))
    $vdf = Join-Path $s 'steamapps\libraryfolders.vdf'
    if (Test-Path -LiteralPath $vdf) {
        foreach ($m in (Select-String -LiteralPath $vdf -Pattern '"path"\s+"([^"]+)"')) {
            $lib = $m.Matches[0].Groups[1].Value -replace '\\\\', '\'
            $candidates.Add((Join-Path $lib 'steamapps\common\RimWorld'))
        }
    }
}

# GOG (registry + default folders) and common DRM-free spots
foreach ($key in 'HKLM:\SOFTWARE\WOW6432Node\GOG.com\Games', 'HKLM:\SOFTWARE\GOG.com\Games') {
    try {
        Get-ChildItem -Path $key -ErrorAction Stop | ForEach-Object {
            $g = Get-ItemProperty -Path $_.PSPath
            if ($g.gameName -like '*RimWorld*' -and $g.path) { $candidates.Add($g.path) }
        }
    } catch {}
}
foreach ($drive in (Get-PSDrive -PSProvider FileSystem -ErrorAction SilentlyContinue | ForEach-Object { $_.Root })) {
    foreach ($rel in 'SteamLibrary\steamapps\common\RimWorld', 'Steam\steamapps\common\RimWorld', 'GOG Games\RimWorld', 'Games\RimWorld', 'RimWorld') {
        $candidates.Add((Join-Path $drive $rel))
    }
}

$rwDir = $null; $managed = $null
foreach ($c in ($candidates | Where-Object { $_ } | Select-Object -Unique)) {
    $m = Find-Managed $c
    if ($m) { $rwDir = (Resolve-Path -LiteralPath $c).Path; $managed = $m; break }
}

while (-not $managed) {
    Say ""
    Say "  Couldn't find RimWorld automatically." 'Yellow'
    Say "  Tip: in Steam, right-click RimWorld > Manage > Browse local files, then copy the folder path from the address bar."
    $inp = (Read-Host "  Paste your RimWorld folder").Trim('"', ' ')
    if (-not $inp) { Fail "No folder given." }
    $m = Find-Managed $inp
    if ($m) { $rwDir = (Resolve-Path -LiteralPath $inp).Path; $managed = $m }
    else { Say "  No Assembly-CSharp.dll under that folder, try again." 'Red' }
}
Set-Content -LiteralPath $SavedRw -Value $rwDir -Encoding UTF8
Say "  RimWorld:  $rwDir"
Say "  Game DLLs: $managed"

# ---------- 3. Version ----------
if (-not $Version) {
    if (Test-Path -LiteralPath (Join-Path $managed 'UnityStubs.dll')) { $Version = '1.7' } else { $Version = '1.6' }
}
$verTxt = Join-Path $rwDir 'Version.txt'
$verLabel = ''
if (Test-Path -LiteralPath $verTxt) { $verLabel = " (" + (Get-Content -LiteralPath $verTxt -TotalCount 1).Trim() + ")" }
Say "  Building for RimWorld $Version$verLabel"
if ($Version -eq '1.7' -and $maxSdk -lt 10) {
    Fail ("RimWorld 1.7 runs on .NET 10, but your newest .NET SDK is $maxSdk.`n`nRun this in a terminal, then double-click build.bat again:`n`n    winget install Microsoft.DotNet.SDK.10")
}

# ---------- 4. Build ----------
Say ""
& dotnet build "$Csproj" -c Release -nologo -v:minimal "-p:RWVersion=$Version" "-p:ManagedDir=$managed"
if ($LASTEXITCODE -ne 0) {
    Fail "Build failed (see the red lines above). Copy the whole window and paste it to me."
}
$dll = Join-Path $ModDir "$Version\Assemblies\$ModName.dll"
Say ""
Say "  Built: $dll" 'Green'

# ---------- 5. Install into <RimWorld>\Mods ----------
if ($NoInstall) { Say "  -NoInstall given, not copying into the Mods folder."; exit 0 }
$target = Join-Path $rwDir "Mods\$ModName"
$here = (Resolve-Path -LiteralPath $ModDir).Path.TrimEnd('\')
if ($here -ieq $target.TrimEnd('\')) {
    Say "  Mod already lives in RimWorld\Mods - nothing to copy." 'Green'
} else {
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    & robocopy "$here" "$target" /MIR /XD obj bin .git .vs /XF rimworld_path.txt /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Fail "Copying into $target failed (robocopy code $LASTEXITCODE). Is RimWorld running?" }
    $global:LASTEXITCODE = 0
    Say "  Installed to: $target" 'Green'
}

Say ""
Say "  Done. Start RimWorld > Mods > enable 'Re:Zero - Authorities of the Witch' (after Biotech)." 'Yellow'
Say "  Test: start the 'Witch Factor Bearer' scenario, or open Dev mode > Debug actions > Re:Zero Authorities." 'Yellow'
exit 0
