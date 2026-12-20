#!/usr/bin/env pwsh
# Verifies shipped font assets against src/XtermSharp.Net.Fonts.Universal/font-manifest.json.
# Repro/provenance helper (0.2.10). Does not download or modify fonts.
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '../..')
$manifestPath = Join-Path $repo 'src/XtermSharp.Net.Fonts.Universal/font-manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$fail = $false
foreach ($pack in $manifest.packs) {
    foreach ($font in $pack.fonts) {
        $path = Join-Path $repo ('src/XtermSharp.Net.Fonts.Universal/' + $font.file)
        if (!(Test-Path -LiteralPath $path)) {
            Write-Error "MISSING: $($font.file)"
            $fail = $true
            continue
        }
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLower()
        if ($hash -ne $font.sha256.ToLower()) {
            Write-Error "HASH MISMATCH: $($font.file) expected=$($font.sha256) actual=$hash"
            $fail = $true
        } else {
            Write-Host "OK: $($font.file) $hash"
        }
    }
}
if ($fail) { exit 1 }
Write-Host 'font manifest verification: OK'
