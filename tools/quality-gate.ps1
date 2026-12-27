param(
    [string]$Path = 'src',
    [int]$MaxCcn = 100,
    [int]$MaxNloc = 450,
    [double]$MaxDuplicateLinePercent = 7.0
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $failed = $false

    Write-Output "== quality-gate =="
    Write-Output "budget: max_ccn=$MaxCcn max_nloc=$MaxNloc max_dup_line_percent=$MaxDuplicateLinePercent"

    $lizard = Get-Command lizard -ErrorAction SilentlyContinue
    if (-not $lizard) {
        Write-Output "lizard=SKIP(not installed)"
    } else {
        $lizardOut = & lizard $Path -l csharp -C $MaxCcn -L $MaxNloc -w 2>&1
        $warningLines = @($lizardOut | Where-Object { $_ -match 'warning:' })
        if ($warningLines.Count -gt 0) {
            Write-Output "lizard=FAIL ($($warningLines.Count) functions exceed budget)"
            $warningLines | ForEach-Object { Write-Output $_ }
            $failed = $true
        } else {
            Write-Output "lizard=PASS"
        }
    }

    $jscpd = Get-Command jscpd -ErrorAction SilentlyContinue
    if (-not $jscpd) {
        Write-Output "jscpd=SKIP(not installed)"
    } else {
        $reportDir = Join-Path $repoRoot 'tools/.analysis/quality-gate'
        New-Item -ItemType Directory -Force -Path $reportDir | Out-Null
        & jscpd $Path --min-lines 10 --min-tokens 50 --format csharp --reporters json,console --output $reportDir 2>&1 | Out-Null
        $jsonPath = Join-Path $reportDir 'jscpd-report.json'
        if (-not (Test-Path -LiteralPath $jsonPath)) {
            Write-Output "jscpd=FAIL(report missing: $jsonPath)"
            $failed = $true
        } else {
            $report = Get-Content -LiteralPath $jsonPath -Raw | ConvertFrom-Json
            $total = $report.statistics.total
            $pct = [double]$total.percentage
            $clones = [int]$total.clones
            Write-Output ("jscpd=INFO clones={0} duplicated_lines={1} duplicated_line_percent={2} duplicated_token_percent={3}" -f $clones, $total.duplicatedLines, $pct, $total.percentageTokens)
            if ($pct -gt $MaxDuplicateLinePercent) {
                Write-Output "jscpd=FAIL(duplicated line percent $pct > $MaxDuplicateLinePercent)"
                $failed = $true
            } else {
                Write-Output "jscpd=PASS"
            }
        }
    }

    if ($failed) {
        Write-Output "VERDICT: FAIL"
        exit 2
    }

    Write-Output "VERDICT: PASS"
    exit 0
}
finally {
    Pop-Location
}
