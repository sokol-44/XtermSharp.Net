#!/usr/bin/env pwsh
$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '../..')
$python = if (Get-Command python -ErrorAction SilentlyContinue) { 'python' } elseif (Get-Command py -ErrorAction SilentlyContinue) { 'py -3' } else { throw 'Python not found' }
Write-Host "Using python: $python"
if ($python -eq 'python') { & python (Join-Path $PSScriptRoot 'build-font-packs.py') } else { & py -3 (Join-Path $PSScriptRoot 'build-font-packs.py') }
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& (Join-Path $PSScriptRoot 'verify-font-manifest.ps1')
exit $LASTEXITCODE
