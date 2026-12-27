# Shared helpers for tools/dev.ps1 command modules.
Set-StrictMode -Version Latest

function Stamp { (Get-Date).ToString('yyyyMMdd-HHmmss') }

function Initialize-Directory([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) {
        New-Item -ItemType Directory -Force -Path $Path | Out-Null
    }
}

function Write-Report([string]$Path, [string]$Content) {
    Initialize-Directory (Split-Path -Parent $Path)
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}

function Rel([string]$Path) {
    if ($Path.StartsWith($script:RepoRoot, [StringComparison]::OrdinalIgnoreCase)) {
        return $Path.Substring($script:RepoRoot.Length + 1).Replace('\', '/')
    }
    return $Path
}

function Get-RunDirectory([string]$Name) {
    $d = Join-Path $script:AnalysisRoot "$Name/$(Stamp)-$Name"
    Initialize-Directory $d
    return $d
}

function Write-Summary([string]$Verdict, [int]$ExitCode, [string]$Artifact) {
    Write-Output "VERDICT: $Verdict"
    Write-Output "EXIT: $ExitCode"
    Write-Output "ARTIFACT: $(Rel $Artifact)"
}

function Invoke-Native([string]$File, [string[]]$Arguments) {
    & $File @Arguments
    return $LASTEXITCODE
}
