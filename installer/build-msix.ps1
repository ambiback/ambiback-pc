<#
.SYNOPSIS
    Creates the MSIX package of AmbiBack PC for the Microsoft Store.

.DESCRIPTION
    Takes the staging folder of installer\build-installer.ps1 (AmbiBack.exe, DLLs, webui\ ...) and:
      1. creates the tile and icon images in Assets\ from _gfx\AmbiBack_Logo_Icon_COLOR.png
      2. fills in installer\msix\AppxManifest.xml (identity, publisher, version x.y.z.0)
      3. creates resources.pri (makepri) and packs the .msix (makeappx)
      4. optionally signs it, for a local test install (the Store signs uploads itself)

    For the Store the identity must match Partner Center (App management > Product identity):
    -IdentityName, -Publisher and -PublisherDisplayName. Without them the package gets test values
    and can only be installed locally after signing with -TestCertificate.

.EXAMPLE
    .\installer\build-installer.ps1
    .\installer\build-msix.ps1 -IdentityName 12345AndreLorbach.AmbiBackPC -Publisher 'CN=1A2B3C4D-...' -PublisherDisplayName 'Andre Lorbach'
    Store upload: D:\.build\ambiback-pc\release\dist\AmbiBack-PC-<version>.msix

.EXAMPLE
    .\installer\build-msix.ps1 -TestCertificate
    Signs with a self-signed certificate (created once in the user's certificate store) for a test install.
#>
[CmdletBinding()]
param(
    # Build root of build-installer.ps1; the staging folder and dist are taken from there
    [string]$OutRoot = 'D:\.build\ambiback-pc\release',
    [string]$Staging,
    # Version x.y.z (default: from AssemblyInfo.cs). The package gets x.y.z.0
    [string]$Version,
    [string]$IdentityName = $env:MSIX_IDENTITY_NAME,
    [string]$Publisher = $env:MSIX_PUBLISHER,
    [string]$PublisherDisplayName = $env:MSIX_PUBLISHER_DISPLAY_NAME,
    # Sign with a self-signed test certificate (and trust it for the current user)
    [switch]$TestCertificate,
    # Sign with this PFX (password in SIGN_PFX_PASSWORD); its subject must equal -Publisher
    [string]$SignPfx,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = Split-Path -Parent $PSScriptRoot
if (-not $Staging) { $Staging = Join-Path $OutRoot 'staging' }
if (-not (Test-Path (Join-Path $Staging 'AmbiBack.exe'))) {
    throw "AmbiBack.exe not found in $Staging. Run installer\build-installer.ps1 first."
}
if (-not (Test-Path (Join-Path $Staging 'webui\index.html'))) { throw "webui\index.html missing in $Staging." }

# --- Version
if (-not $Version) {
    $info = [IO.File]::ReadAllText((Join-Path $repo 'Properties\AssemblyInfo.cs'))
    if ($info -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)') { throw 'AssemblyVersion not found in AssemblyInfo.cs.' }
    $Version = $Matches[1]
}
if ($Version -notmatch '^(\d+)\.(\d+)\.(\d+)') { throw "Version '$Version' must start with x.y.z." }
$packageVersion = '{0}.{1}.{2}.0' -f $Matches[1], $Matches[2], $Matches[3]

# --- Identity (test values unless Partner Center values are given)
$forStore = [bool]($IdentityName -and $Publisher -and $PublisherDisplayName)
if (-not $IdentityName) { $IdentityName = 'AmbiBack.PC.Test' }
if (-not $Publisher) { $Publisher = 'CN=AmbiBack Test' }
if (-not $PublisherDisplayName) { $PublisherDisplayName = 'AmbiBack (Test)' }
if (-not $forStore) { Write-Warning 'No Partner Center identity given: the package uses test values and cannot be uploaded to the Store.' }

# --- Tools from the Windows SDK
$kitsBin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
function Find-SdkTool([string]$name) {
    $tool = Get-ChildItem $kitsBin -Recurse -Filter $name -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -like '*\x64' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $tool) { throw "$name not found (Windows 10/11 SDK)." }
    return $tool.FullName
}
$makeappx = Find-SdkTool 'makeappx.exe'
$makepri = Find-SdkTool 'makepri.exe'

function Invoke-Checked([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$(Split-Path -Leaf $exe) failed with exit code $LASTEXITCODE." }
}

# --- Package folder: application files + Assets + manifest
$work = Join-Path $OutRoot 'msix'
$layout = Join-Path $work 'layout'
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
New-Item -ItemType Directory -Force $layout | Out-Null
Copy-Item (Join-Path $Staging '*') $layout -Recurse
# The package is x64 (the Store checks that every native file matches the package architecture):
# keep only the x64 WebView2 loader. On an ARM64 PC the program runs as ARM64 and the WebView2 views show their "not available" hint.
foreach ($arch in @('win-x86', 'win-arm64')) {
    $dir = Join-Path $layout "runtimes\$arch"
    if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
}

# --- Images: the logo on a transparent canvas, with padding as the Windows tile templates do
Add-Type -AssemblyName System.Drawing
$logo = [System.Drawing.Image]::FromFile((Join-Path $repo '_gfx\AmbiBack_Logo_Icon_COLOR.png'))
$assets = Join-Path $layout 'Assets'
New-Item -ItemType Directory -Force $assets | Out-Null
function New-Asset([string]$name, [int]$width, [int]$height, [double]$logoShare) {
    $bmp = New-Object System.Drawing.Bitmap $width, $height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)
        $size = [int][Math]::Round([Math]::Min($width, $height) * $logoShare)
        $g.DrawImage($logo, [int](($width - $size) / 2), [int](($height - $size) / 2), $size, $size)
    }
    finally { $g.Dispose() }
    $bmp.Save((Join-Path $assets $name), [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
}
foreach ($scale in @(100, 200, 400)) {
    $f = $scale / 100
    New-Asset "Square150x150Logo.scale-$scale.png" (150 * $f) (150 * $f) 0.66
    New-Asset "Wide310x150Logo.scale-$scale.png" (310 * $f) (150 * $f) 0.66
    New-Asset "SmallTile.scale-$scale.png" (71 * $f) (71 * $f) 0.70
    New-Asset "LargeTile.scale-$scale.png" (310 * $f) (310 * $f) 0.60
    New-Asset "Square44x44Logo.scale-$scale.png" (44 * $f) (44 * $f) 1.0
    New-Asset "StoreLogo.scale-$scale.png" (50 * $f) (50 * $f) 1.0
}
# Taskbar and Start list icons without the tile plate
foreach ($size in @(16, 24, 32, 48, 256)) {
    New-Asset "Square44x44Logo.targetsize-$size.png" $size $size 1.0
    New-Asset "Square44x44Logo.targetsize-${size}_altform-unplated.png" $size $size 1.0
    New-Asset "Square44x44Logo.targetsize-${size}_altform-lightunplated.png" $size $size 1.0
}
$logo.Dispose()

# --- Manifest
$manifest = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'msix\AppxManifest.xml'))
function Escape-Xml([string]$s) { return [Security.SecurityElement]::Escape($s) }
$manifest = $manifest.Replace('{IdentityName}', (Escape-Xml $IdentityName)).
    Replace('{Publisher}', (Escape-Xml $Publisher)).
    Replace('{PublisherDisplayName}', (Escape-Xml $PublisherDisplayName)).
    Replace('{Version}', $packageVersion)
[IO.File]::WriteAllText((Join-Path $layout 'AppxManifest.xml'), $manifest, (New-Object Text.UTF8Encoding($false)))

# --- resources.pri (scale and target size variants of the images)
$priConfig = Join-Path $work 'priconfig.xml'
Invoke-Checked $makepri @('createconfig', '/cf', $priConfig, '/dq', 'en-US_de-DE', '/pv', '10.0.0', '/o')
# One resources.pri: split resource packs (resources.scale-200.pri ...) only work in bundles
[xml]$pri = Get-Content -Raw $priConfig
$packaging = $pri.SelectSingleNode('//packaging')
if ($packaging) { [void]$packaging.ParentNode.RemoveChild($packaging) }
$pri.Save($priConfig)
Invoke-Checked $makepri @('new', '/pr', $layout, '/cf', $priConfig, '/mn', (Join-Path $layout 'AppxManifest.xml'), '/of', (Join-Path $layout 'resources.pri'), '/o')

# --- Pack
$dist = Join-Path $OutRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$msix = Join-Path $dist "AmbiBack-PC-$Version.msix"
if (Test-Path $msix) { Remove-Item -Force $msix }
Invoke-Checked $makeappx @('pack', '/d', $layout, '/p', $msix, '/o')

# --- Optional signing (Store uploads stay unsigned: the Store signs them)
if ($TestCertificate -or $SignPfx) {
    $signtool = Find-SdkTool 'signtool.exe'
    if ($TestCertificate) {
        $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $Publisher -and $_.NotAfter -gt (Get-Date) } | Select-Object -First 1
        if (-not $cert) {
            $cert = New-SelfSignedCertificate -Type Custom -Subject $Publisher -KeyUsage DigitalSignature `
                -FriendlyName 'AmbiBack PC MSIX test' -CertStoreLocation Cert:\CurrentUser\My `
                -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
        }
        # Installing a package signed with it needs the certificate in "Trusted People" of the local machine:
        #   Import-Certificate -FilePath <cer> -CertStoreLocation Cert:\LocalMachine\TrustedPeople   (as administrator)
        $cer = Join-Path $dist 'AmbiBack-PC-test.cer'
        Export-Certificate -Cert $cert -FilePath $cer | Out-Null
        Invoke-Checked $signtool @('sign', '/fd', 'SHA256', '/sha1', $cert.Thumbprint, '/s', 'My', $msix)
        Write-Host "Signed with the test certificate $($cert.Thumbprint); certificate: $cer"
    }
    else {
        if (-not $env:SIGN_PFX_PASSWORD) { throw 'SIGN_PFX_PASSWORD is not set.' }
        Invoke-Checked $signtool @('sign', '/fd', 'SHA256', '/td', 'SHA256', '/tr', $TimestampUrl, '/f', $SignPfx, '/p', $env:SIGN_PFX_PASSWORD, $msix)
    }
}

Write-Host "MSIX package: $msix ($packageVersion$(if ($forStore) { ', Store identity' } else { ', test identity' }))"
