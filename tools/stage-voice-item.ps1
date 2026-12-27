<#
.SYNOPSIS
    Stages the Workshop item of a voice pack: the pack in voices\, next to the item's own files.
.DESCRIPTION
    Called by tools\package.ps1 of the item repos (SeaPowerRadioEnglish: the male voices, SeaPowerRadioEnglishFemale: the female
    ones). The pack's files live in this repo (mod\voices), the item repos hold only the page and the texts.
#>
param(
    [Parameter(Mandatory)][string]$Root,          # the item's repo; its folder name is the install folder
    [Parameter(Mandatory)][string]$Pack,
    [string]$Gender = '',
    [string]$VoicesDir = '',
    [string]$GameDir,
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
$name = Split-Path -Leaf $Root
$dist = Join-Path $Root "dist\$name"
$packArgs = @{ Pack = $Pack; Gender = $Gender }
if ($VoicesDir) { $packArgs.VoicesDir = $VoicesDir }
& (Join-Path $PSScriptRoot 'package.ps1') @packArgs
if (Test-Path $dist) { Remove-Item -Recurse -Force $dist }
# Moved, not copied: tens of thousands of small files. _info.ini stays at the top, Radio Net looks into voices\.
New-Item -ItemType Directory -Force $dist | Out-Null
Move-Item (Join-Path (Split-Path -Parent $PSScriptRoot) "dist\pack-$Pack") (Join-Path $dist 'voices')
Copy-Item (Join-Path $Root 'mod\_info.ini') $dist
Copy-Item (Join-Path $Root 'LICENSE-VOICES.md') (Join-Path $dist 'CREDITS.txt')
Copy-Item (Join-Path $Root 'LICENSE') (Join-Path $dist 'LICENSE.txt')
Copy-Item (Join-Path $Root 'CHANGELOG.md') $dist   # Keel's What's new shows its newest lines when there are no Workshop notes (local copies, GitHub zips)
$preview = Join-Path $Root 'workshop\preview.jpg'
if (Test-Path $preview) { Copy-Item $preview $dist }
Write-Host "Staged $name in $dist"
if ($Install) {
    Import-Module (Join-Path $Root '..\SeaPowerRigging\build\RatsPackage.psm1') -Force
    Install-RatsMod -Dist $dist -GameDir $GameDir
}
