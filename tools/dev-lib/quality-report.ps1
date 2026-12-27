# Dev command module 'quality-report' - report-only lizard/jscpd scan (0.2.42).
# Dot-sourced by tools/dev.ps1; do not add a param() block here.

function Invoke-DevQualityReport {
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $targetPath = if ($script:QualityPath) { $script:QualityPath } else { 'src' }
        $ccn = if ($null -ne $script:CcnThreshold) { [int]$script:CcnThreshold } else { 15 }
        $length = if ($null -ne $script:LengthThreshold) { [int]$script:LengthThreshold } else { 80 }

        Write-Output "== lizard (CCN>$ccn or NLOC>$length) =="
        $lizard = Get-Command lizard -ErrorAction SilentlyContinue
        if ($lizard) {
            & lizard $targetPath -l csharp -C $ccn -L $length -w
            Write-Output "lizard_exit=$LASTEXITCODE"
        }
        else {
            Write-Output 'lizard not found on PATH'
            Write-Output 'SKIP lizard (optional tool not installed)'
        }

        Write-Output ''
        Write-Output '== jscpd (C# duplicates) =='
        $jscpd = Get-Command jscpd -ErrorAction SilentlyContinue
        if ($jscpd) {
            & jscpd $targetPath --min-lines 10 --min-tokens 50 --format csharp --reporters console
            Write-Output "jscpd_exit=$LASTEXITCODE"
        }
        else {
            Write-Output 'jscpd not found on PATH'
            Write-Output 'SKIP jscpd (optional tool not installed)'
        }

        # Report-first by design: never fail the caller.
        exit 0
    }
    finally {
        $ErrorActionPreference = $previousErrorAction
    }
}
