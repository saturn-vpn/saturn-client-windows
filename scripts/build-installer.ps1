param(
    [string]$Iscc
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

if (-not $Iscc) {
    $roots = @(${env:ProgramFiles(x86)}, $env:ProgramFiles) | Where-Object { $_ -and (Test-Path $_) }
    foreach ($rootDir in $roots) {
        foreach ($version in "6", "7") {
            $candidate = Join-Path $rootDir "Inno Setup $version\ISCC.exe"
            if (Test-Path $candidate) { $Iscc = $candidate; break }
        }
        if ($Iscc) { break }
    }
    if (-not $Iscc) {
        foreach ($rootDir in $roots) {
            $found = Get-ChildItem (Join-Path $rootDir "Inno Setup*") -Recurse -Filter "ISCC.exe" `
                -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
            if ($found) { $Iscc = $found; break }
        }
    }
}

if (-not $Iscc -or -not (Test-Path $Iscc)) {
    throw "Inno Setup 6 (ISCC.exe) is required. Install it from https://jrsoftware.org/isdl.php or pass -Iscc <path>."
}

$publish = Join-Path $root "publish\Saturn.exe"
if (-not (Test-Path $publish)) {
    throw "Publish output is missing. Run scripts\publish.ps1 first."
}

Push-Location $root
try {
    & $Iscc "installer\saturn.iss"
    if ($LASTEXITCODE -ne 0) {
        throw "Inno Setup compilation failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

$setup = Join-Path $root "artifacts\saturn-client-windows-win-x64-setup.exe"
if (-not (Test-Path $setup)) {
    throw "Installer was not produced: $setup"
}

$info = Get-Item $setup
Write-Host ("Built {0} ({1:N1} MB)" -f $info.FullName, ($info.Length / 1MB))
