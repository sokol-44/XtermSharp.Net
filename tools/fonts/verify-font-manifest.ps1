#!/usr/bin/env pwsh
# Verifies shipped font assets against src/XtermSharp.Net.Fonts.Universal/font-manifest.json.
# Repro/provenance helper (0.2.11). Does not download or modify fonts.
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
            Write-Output "OK: $($font.file) $hash"
        }

        if ($font.PSObject.Properties.Name -contains 'sourceFile' -and $font.PSObject.Properties.Name -contains 'sourceSha256') {
            $srcPath = Join-Path $repo $font.sourceFile
            if (Test-Path -LiteralPath $srcPath) {
                $srcHash = (Get-FileHash -LiteralPath $srcPath -Algorithm SHA256).Hash.ToLower()
                if ($srcHash -ne $font.sourceSha256.ToLower()) {
                    Write-Error "SOURCE HASH MISMATCH: $($font.sourceFile) expected=$($font.sourceSha256) actual=$srcHash"
                    $fail = $true
                } else {
                    Write-Output "OK source: $($font.sourceFile) $srcHash"
                }
            } else {
                Write-Output "SKIP source (not present): $($font.sourceFile)"
            }
        }
    }
}
if ($fail) { exit 1 }
Write-Output 'font manifest verification: OK'
