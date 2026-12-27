# Dev command module 'quality-gate' - complexity/duplication budget gate (0.2.42).
# Dot-sourced by tools/dev.ps1; do not add a param() block here.

function Invoke-DevQualityGate {
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Stop'
    try {
        $targetPath = if ($script:QualityPath) { $script:QualityPath } else { 'src' }
        $maxCcn = if ($null -ne $script:MaxCcn) { [int]$script:MaxCcn } else { 100 }
        $maxNloc = if ($null -ne $script:MaxNloc) { [int]$script:MaxNloc } else { 450 }
        $maxDup = if ($null -ne $script:MaxDuplicateLinePercent) { [double]$script:MaxDuplicateLinePercent } else { 7.0 }

        $failed = $false

        Write-Output '== quality-gate =='
        Write-Output "budget: max_ccn=$maxCcn max_nloc=$maxNloc max_dup_line_percent=$maxDup"

        $lizard = Get-Command lizard -ErrorAction SilentlyContinue
        if (-not $lizard) {
            Write-Output 'lizard=SKIP(not installed)'
        }
        else {
            $lizardOut = & lizard $targetPath -l csharp -C $maxCcn -L $maxNloc -w 2>&1
            $lizardExit = $LASTEXITCODE
            $warningLines = @($lizardOut | Where-Object { $_ -match 'warning:' })
            if ($warningLines.Count -gt 0) {
                Write-Output "lizard=FAIL ($($warningLines.Count) functions exceed budget)"
                $warningLines | ForEach-Object { Write-Output $_ }
                $failed = $true
            }
            elseif ($lizardExit -ne 0) {
                Write-Output "lizard=FAIL(exit $lizardExit)"
                $lizardOut | ForEach-Object { Write-Output $_ }
                $failed = $true
            }
            else {
                Write-Output 'lizard=PASS'
            }
        }

        $jscpd = Get-Command jscpd -ErrorAction SilentlyContinue
        if (-not $jscpd) {
            Write-Output 'jscpd=SKIP(not installed)'
        }
        else {
            $jscpdReportDir = Join-Path $script:AnalysisRoot 'quality-gate'
            Initialize-Directory $jscpdReportDir
            $jscpdJson = Join-Path $jscpdReportDir 'jscpd-report.json'
            $jscpdOut = & jscpd $targetPath --min-lines 10 --min-tokens 50 --format csharp --reporters json,console --output $jscpdReportDir 2>&1
            $jscpdExit = $LASTEXITCODE
            $dupPercent = $null
            if (Test-Path -LiteralPath $jscpdJson) {
                try {
                    $jscpdData = Get-Content -LiteralPath $jscpdJson -Raw | ConvertFrom-Json
                    $total = $jscpdData.statistics.total
                    $pctProp = $total.PSObject.Properties['percentageLines']
                    if ($null -eq $pctProp) { $pctProp = $total.PSObject.Properties['percentage'] }
                    if ($null -ne $pctProp) { $dupPercent = [double]$pctProp.Value }
                }
                catch {
                    Write-Output "jscpd=WARN(could not parse $jscpdJson): $($_.Exception.Message)"
                }
            }
            if ($null -ne $dupPercent) {
                $dupRounded = [math]::Round($dupPercent, 2)
                if ($dupPercent -gt $maxDup) {
                    Write-Output "jscpd=FAIL ($dupRounded% > $maxDup%)"
                    $failed = $true
                }
                else {
                    Write-Output "jscpd=PASS ($dupRounded% <= $maxDup%)"
                }
            }
            elseif ($jscpdExit -ne 0) {
                Write-Output "jscpd=FAIL(exit $jscpdExit)"
                $jscpdOut | ForEach-Object { Write-Output $_ }
                $failed = $true
            }
            else {
                Write-Output 'jscpd=WARN(no percentage parsed, exit 0)'
            }
        }

        if ($failed) {
            Write-Output 'VERDICT: FAIL'
            exit 2
        }

        Write-Output 'VERDICT: PASS'
        exit 0
    }
    finally {
        $ErrorActionPreference = $previousErrorAction
    }
}
