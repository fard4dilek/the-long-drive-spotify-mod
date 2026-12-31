$ErrorActionPreference = 'Stop'

function Write-Step([string]$msg) { Write-Host "[*] $msg" -ForegroundColor Cyan }
function Write-Ok([string]$msg)   { Write-Host "[OK] $msg" -ForegroundColor Green }
function Write-Warn([string]$msg) { Write-Host "[!] $msg" -ForegroundColor Yellow }
function Write-Err([string]$msg)  { Write-Host "[X] $msg" -ForegroundColor Red }

$base = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($base)) { $base = Split-Path -Parent $MyInvocation.MyCommand.Path }

Write-Host ""
Write-Host "=============================================" -ForegroundColor DarkCyan
Write-Host "  Spotify Radio Mod - One-Click Installer" -ForegroundColor White
Write-Host "  Made by fard4dilek" -ForegroundColor Green
Write-Host "  The Long Drive / MelonLoader v0.7.5" -ForegroundColor Gray
Write-Host "=============================================" -ForegroundColor DarkCyan
Write-Host ""

# --- Locate mod DLL ---
$dll = Join-Path $base 'SpotifyRadioMod.dll'
if (!(Test-Path $dll)) {
    $dll = Join-Path $base 'bin\Release\SpotifyRadioMod.dll'
}
if (!(Test-Path $dll)) {
    Write-Err "SpotifyRadioMod.dll not found. Put Install.bat next to SpotifyRadioMod.dll."
    exit 1
}
Write-Ok "Mod DLL found: $dll"

# --- Locate MelonLoader installer (bundled) ---
$mlInstaller = Join-Path $base 'installer\MelonLoader.Installer.v0.7.5.exe'
if (!(Test-Path $mlInstaller)) {
    $mlInstaller = $null
    Write-Warn "Bundled MelonLoader installer not found in installer\ folder."
} else {
    Write-Ok "MelonLoader installer found: $mlInstaller"
}

# --- Find The Long Drive game folder ---
function Find-GameFolder {
    $candidates = New-Object System.Collections.Generic.List[string]

    $candidates.Add("$env:ProgramFiles(x86)\Steam\steamapps\common\The Long Drive")
    $candidates.Add("$env:ProgramFiles\Steam\steamapps\common\The Long Drive")

    # Only scan drives that actually exist on this PC.
    $existingDrives = @(Get-PSDrive -PSProvider FileSystem -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
    foreach ($drive in $existingDrives) {
        $candidates.Add("${drive}:\SteamLibrary\steamapps\common\The Long Drive")
        $candidates.Add("${drive}:\Steam\steamapps\common\The Long Drive")
        $candidates.Add("${drive}:\Games\Steam\steamapps\common\The Long Drive")
        $candidates.Add("${drive}:\Program Files (x86)\Steam\steamapps\common\The Long Drive")
    }

    # Try Steam registry path
    try {
        $steamPath = (Get-ItemProperty -Path 'HKCU:\Software\Valve\Steam' -Name 'SteamPath' -ErrorAction SilentlyContinue).SteamPath
        if ($steamPath) {
            $steamPath = $steamPath.Replace('/', '\')
            $candidates.Add((Join-Path $steamPath 'steamapps\common\The Long Drive'))

            $vdf = Join-Path $steamPath 'steamapps\libraryfolders.vdf'
            if (Test-Path $vdf) {
                $content = Get-Content $vdf -Raw -ErrorAction SilentlyContinue
                if ($content) {
                    $matches = [regex]::Matches($content, '"path"\s*"([^"]+)"')
                    foreach ($m in $matches) {
                        $libPath = $m.Groups[1].Value.Replace('\\', '\')
                        $candidates.Add((Join-Path $libPath 'steamapps\common\The Long Drive'))
                    }
                }
            }
        }
    } catch { }

    foreach ($c in $candidates) {
        if ([string]::IsNullOrWhiteSpace($c)) { continue }
        try {
            if (!(Test-Path -LiteralPath $c -PathType Container)) { continue }
            $exe = Join-Path -Path $c -ChildPath 'TheLongDrive.exe'
            if (Test-Path -LiteralPath $exe -PathType Leaf) { return (Resolve-Path -LiteralPath $c).Path }
        } catch {
            # Skip invalid/unavailable paths (missing drives, denied access, etc.).
            continue
        }
    }
    return $null
}

$gameDir = Find-GameFolder
if ($gameDir) {
    Write-Ok "Game folder found: $gameDir"
    $answer = Read-Host "Use this folder? (Y/n)"
    if ($answer -match '^(n|no)$') { $gameDir = $null }
}

while (-not $gameDir) {
    Write-Host ""
    Write-Host "Enter your The Long Drive game folder path." -ForegroundColor Yellow
    Write-Host "Example: C:\Program Files (x86)\Steam\steamapps\common\The Long Drive" -ForegroundColor Gray
    $inputPath = Read-Host "Game folder"
    if ([string]::IsNullOrWhiteSpace($inputPath)) { continue }
    $inputPath = $inputPath.Trim().Trim('"')
    try {
        if (Test-Path -LiteralPath (Join-Path -Path $inputPath -ChildPath 'TheLongDrive.exe') -PathType Leaf) {
            $gameDir = (Resolve-Path -LiteralPath $inputPath).Path
        } else {
            Write-Err "TheLongDrive.exe not found in: $inputPath"
        }
    } catch {
        Write-Err "Invalid path or unavailable drive: $inputPath"
    }
}

# --- Check / install MelonLoader ---
$melonLoaderDir = Join-Path $gameDir 'MelonLoader'
$hasMelonLoader = (Test-Path $melonLoaderDir) -or (Test-Path (Join-Path $gameDir 'version.dll'))
# MelonLoader 0.7.5 can also install as winhttp.dll (bootstrap proxy).
$winHttpProxy = Join-Path $gameDir 'winhttp.dll'
if (!$hasMelonLoader -and (Test-Path $winHttpProxy)) {
    try {
        $desc = (Get-Item -LiteralPath $winHttpProxy).VersionInfo.FileDescription
        if ($desc -like '*MelonLoader*') { $hasMelonLoader = $true }
    } catch { }
}
if ($hasMelonLoader) {
    Write-Ok "MelonLoader appears to be installed."
} else {
    Write-Warn "MelonLoader was not detected in the game folder."
    if ($mlInstaller) {
        Write-Step "Opening the bundled MelonLoader installer..."
        Write-Host "  1. In the installer, select this game folder:" -ForegroundColor White
        Write-Host "     $gameDir" -ForegroundColor Gray
        Write-Host "  2. Install MelonLoader v0.7.5 (Automated is fine)." -ForegroundColor White
        Write-Host "  3. When finished, come back here and press Enter." -ForegroundColor White
        Start-Process -FilePath $mlInstaller
        Read-Host "Press Enter after MelonLoader installation is complete"
    } else {
        Write-Warn "Download and install MelonLoader v0.7.5 manually:"
        Write-Host "  https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5" -ForegroundColor Gray
        Read-Host "Press Enter after MelonLoader installation is complete"
    }

    $hasMelonLoader = (Test-Path $melonLoaderDir) -or (Test-Path (Join-Path $gameDir 'version.dll'))
    if (-not $hasMelonLoader) {
        Write-Warn "MelonLoader folder still not detected. The mod DLL will still be copied to Mods\."
        Write-Warn "Make sure MelonLoader is installed before launching the game."
    } else {
        Write-Ok "MelonLoader detected."
    }
}

# --- Install mod ---
$modsDir = Join-Path $gameDir 'Mods'
if (!(Test-Path $modsDir)) {
    New-Item -ItemType Directory -Path $modsDir -Force | Out-Null
    Write-Ok "Created Mods folder: $modsDir"
}

$targetDll = Join-Path $modsDir 'SpotifyRadioMod.dll'
$oldNative = Join-Path $modsDir 'SpotifyLoopbackNative.dll'

$gameRunning = Get-Process -Name 'TheLongDrive' -ErrorAction SilentlyContinue
if ($gameRunning) {
    Write-Warn "The Long Drive is currently running. Close the game to update the mod DLL."
    Read-Host "Close the game, then press Enter to continue"
}

try {
    Copy-Item -Path $dll -Destination $targetDll -Force
    Write-Ok "Installed: $targetDll"
} catch {
    Write-Err "Could not copy mod DLL: $($_.Exception.Message)"
    Write-Err "Close the game and run Install.bat again."
    exit 1
}

if (Test-Path $oldNative) {
    try {
        Remove-Item $oldNative -Force
        Write-Ok "Removed old native helper (it will be extracted automatically)."
    } catch {
        Write-Warn "Could not remove old SpotifyLoopbackNative.dll (not critical)."
    }
}

# --- Final checks / instructions ---
$spotifyRunning = Get-Process -Name 'Spotify' -ErrorAction SilentlyContinue
Write-Host ""
Write-Host "=============================================" -ForegroundColor DarkCyan
Write-Host "  Installation complete!" -ForegroundColor Green
Write-Host "=============================================" -ForegroundColor DarkCyan
Write-Host ""
Write-Host "How to use:" -ForegroundColor White
Write-Host "  1. Open Spotify and play a playlist." -ForegroundColor Gray
Write-Host "  2. Launch The Long Drive." -ForegroundColor Gray
Write-Host "  3. Turn the car radio on, switch to FM, tune to 100.0 FM." -ForegroundColor Gray
Write-Host "  4. Tune away from 100.0 FM to return to normal radio." -ForegroundColor Gray
Write-Host ""
if (-not $spotifyRunning) {
    Write-Warn "Spotify is not running right now. Start Spotify before using 100.0 FM."
}
Write-Host "Notes:" -ForegroundColor White
Write-Host "  - No VB-Cable and no Windows audio output changes needed." -ForegroundColor Gray
Write-Host "  - Closing the game will NOT break Spotify." -ForegroundColor Gray
Write-Host "  - Config (optional): <Game>\UserData\MelonPreferences.cfg [SpotifyRadioMod]" -ForegroundColor Gray
Write-Host "  - Made by fard4dilek" -ForegroundColor Green
Write-Host ""
