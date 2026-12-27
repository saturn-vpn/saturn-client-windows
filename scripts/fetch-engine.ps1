param(
    [string]$Version = "1.0.0",
    [string]$OutDir = "$PSScriptRoot\..\third_party\saturn",
    [switch]$Force
)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$target = Join-Path $OutDir "saturn-client.exe"

# Keep an already bundled engine unless an explicit refresh is requested.
if ((Test-Path $target) -and -not $Force) {
    Write-Host "Using existing $target (pass -Force to refresh)."
    exit 0
}

# Prefer local Release build if sibling saturn repo exists.
$localExe = Join-Path $PSScriptRoot "..\..\saturn\target\release\saturn-client.exe"
if (Test-Path $localExe) {
    Copy-Item $localExe $target -Force
    $localLicense = Join-Path $PSScriptRoot "..\..\saturn\LICENSE"
    if (Test-Path $localLicense) {
        Copy-Item $localLicense (Join-Path $OutDir "LICENSE") -Force
    }
    Write-Host "Copied local saturn-client.exe -> $OutDir"
    exit 0
}

$tag = if ($Version.StartsWith("v")) { $Version } else { "v$Version" }
$asset = "saturn-windows-x86_64-$tag.tar.gz"
$releaseBase = "https://github.com/sartun-vpn/saturn/releases/download/$tag"
$url = "$releaseBase/$asset"
$sumsUrl = "$releaseBase/SHA256SUMS.txt"
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ("saturn-fetch-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $tempRoot | Out-Null
$archive = Join-Path $tempRoot $asset
$sums = Join-Path $tempRoot "SHA256SUMS.txt"
$extract = Join-Path $tempRoot "extract"

try {
    Write-Host "Downloading $url"
    Invoke-WebRequest -Uri $url -OutFile $archive -UseBasicParsing
    Invoke-WebRequest -Uri $sumsUrl -OutFile $sums -UseBasicParsing

    $expected = $null
    foreach ($line in Get-Content -Path $sums) {
        if ($line -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') {
            $hash = $Matches[1].ToLowerInvariant()
            $name = $Matches[2].Trim()
            if ($name -eq $asset) { $expected = $hash; break }
        }
    }
    if (-not $expected) { throw "SHA256SUMS.txt has no entry for $asset" }
    $actual = (Get-FileHash -Algorithm SHA256 -Path $archive).Hash.ToLowerInvariant()
    if ($actual -ne $expected) {
        throw "SHA-256 mismatch for $asset (expected $expected, got $actual)"
    }

    New-Item -ItemType Directory -Force -Path $extract | Out-Null
    & tar.exe -xzf $archive -C $extract
    if ($LASTEXITCODE -ne 0) { throw "tar.exe failed to extract $asset" }

    $exe = Get-ChildItem -Path $extract -Recurse -Filter "saturn-client.exe" | Select-Object -First 1
    if (-not $exe) { throw "saturn-client.exe not found in $asset" }
    Copy-Item $exe.FullName $target -Force
    $license = Get-ChildItem -Path $extract -Recurse -Filter "LICENSE" | Select-Object -First 1
    if ($license) { Copy-Item $license.FullName (Join-Path $OutDir "LICENSE") -Force }
    Write-Host "Installed saturn-client.exe $tag -> $OutDir"
}
finally {
    Remove-Item $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
}
