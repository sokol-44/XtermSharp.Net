param(
    [Parameter(Position = 0)]
    [string]$Command = '',
    [Parameter(Position = 1)]
    [string]$SubTarget = '',
    [string]$Config = 'Debug',
    [string]$Severity = 'warn',
    [string]$AnalyzeMode = 'Gate',
    [string]$Path = 'src',
    [int]$CcnThreshold = 15,
    [int]$LengthThreshold = 80,
    [int]$MaxCcn = 100,
    [int]$MaxNloc = 450,
    [double]$MaxDuplicateLinePercent = 7.0,
    [switch]$List,
    [switch]$Help,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Rest = @()
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
# PSScriptAnalyzer: parameters are used by command functions.
$null = $Config, $Severity, $AnalyzeMode, $Path, $CcnThreshold, $LengthThreshold, $MaxCcn, $MaxNloc, $MaxDuplicateLinePercent, $List, $Rest

# Sorted alphabetically by command name: single catalog for help and dispatch.
$devCommands = @('analyze', 'audit', 'build', 'check', 'check-security', 'format', 'lint', 'quality-gate', 'quality-report', 'test')
$devCommandHelp = @{
    'analyze'        = @('analyze        [-AnalyzeMode Gate|Triage]')
    'audit'          = @('audit          [-List] (NuGet vulnerable + optional gitleaks/osv; skip when absent)')
    'build'          = @('build          [-Config Debug|Release]')
    'check'          = @('check          runs lint,build,format,analyze,quality-gate,quality-report,test (quality steps soft-fail when optional tools missing)')
    'check-security' = @('check-security [-List] (alias of audit; security gate)')
    'format'         = @('format         [-Severity info|warn|error]')
    'lint'           = @('lint           [-List]')
    'quality-gate'   = @('quality-gate   [-Path src] [-MaxCcn 100] [-MaxNloc 450] [-MaxDuplicateLinePercent 7.0] (SKIP when lizard/jscpd missing)')
    'quality-report' = @('quality-report [-Path src] [-CcnThreshold 15] [-LengthThreshold 80] (report-only; SKIP when lizard/jscpd missing)')
    'test'           = @('test           [-Config Debug|Release]')
}


$repoRoot = Split-Path -Parent $PSScriptRoot
$script:RepoRoot = $repoRoot
Push-Location $repoRoot
try {
    $analysisRoot = Join-Path $repoRoot 'tools/.analysis'
    $script:AnalysisRoot = $analysisRoot
    $solution = Join-Path $repoRoot 'XtermSharp.Net.slnx'
    # Standalone SharpFuzz harness: deliberately outside the solution, formatted explicitly.
    $fuzzProject = Join-Path $repoRoot 'tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj'

    . (Join-Path $PSScriptRoot 'dev-lib/common.ps1')
    . (Join-Path $PSScriptRoot 'dev-lib/quality-report.ps1')
    . (Join-Path $PSScriptRoot 'dev-lib/quality-gate.ps1')

    # Expose quality switches for dot-sourced command modules.
    $script:QualityPath = $Path
    $script:CcnThreshold = $CcnThreshold
    $script:LengthThreshold = $LengthThreshold
    $script:MaxCcn = $MaxCcn
    $script:MaxNloc = $MaxNloc
    $script:MaxDuplicateLinePercent = $MaxDuplicateLinePercent

    function Show-Help([string]$Key = 'general') {
        if ($Key -ne 'general') {
            Write-Output "dev.ps1 help: $Key"
            Write-Output 'Usage: pwsh -File tools/dev.ps1 <command> [options]'
            foreach ($line in $devCommandHelp[$Key]) { Write-Output "  $line" }
            return
        }
        Write-Output "dev.ps1 commands: $($devCommands -join ' ')"
        Write-Output 'Usage: pwsh -File tools/dev.ps1 <command> [options]'
        foreach ($name in $devCommands) {
            foreach ($line in $devCommandHelp[$name]) { Write-Output "  $line" }
        }
    }

    function Invoke-Build {
        $runDir = Get-RunDirectory 'build'
        $log = Join-Path $runDir 'build.log'
        & dotnet build $solution -c $Config 2>&1 | Tee-Object -FilePath $log
        $code = $LASTEXITCODE
        $verdict = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
        Write-Report (Join-Path $runDir 'summary.txt') "verdict=$verdict`nexit=$code`nconfig=$Config`n"
        Write-Summary $verdict $code $log
        exit $code
    }

    function Invoke-Test {
        $runDir = Get-RunDirectory 'test'
        $log = Join-Path $runDir 'test.log'
        & dotnet test $solution -c $Config --no-build 2>&1 | Tee-Object -FilePath $log
        $code = $LASTEXITCODE
        $verdict = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
        Write-Report (Join-Path $runDir 'summary.txt') "verdict=$verdict`nexit=$code`nconfig=$Config`n"
        Write-Summary $verdict $code $log
        exit $code
    }

    function Invoke-Format {
        $runDir = Get-RunDirectory 'format'
        $log = Join-Path $runDir 'format.log'
        # report json is written by dotnet format into run dir
        & dotnet format $solution --verify-no-changes --severity $Severity --report $runDir 2>&1 | Tee-Object -FilePath $log
        $code = $LASTEXITCODE
        # The standalone Fuzz harness is not in the solution; verify its whitespace explicitly.
        & dotnet format whitespace $fuzzProject --verify-no-changes 2>&1 | Tee-Object -FilePath $log -Append
        $fuzzCode = $LASTEXITCODE
        if ($fuzzCode -ne 0 -and $code -eq 0) { $code = $fuzzCode }
        $verdict = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
        $reportFile = Get-ChildItem -LiteralPath $runDir -File -Filter '*report*.json' -ErrorAction SilentlyContinue | Select-Object -First 1
        $artifact = if ($reportFile) { $reportFile.FullName } else { $log }
        Write-Report (Join-Path $runDir 'summary.txt') "verdict=$verdict`nexit=$code`nseverity=$Severity`n"
        Write-Summary $verdict $code $artifact
        exit $code
    }

    function Invoke-Analyze {
        $runDir = Get-RunDirectory 'analyze'
        $buildLog = Join-Path $runDir 'build.log'
        & dotnet build $solution -c Debug 2>&1 | Tee-Object -FilePath $buildLog
        if ($LASTEXITCODE -ne 0) {
            Write-Report (Join-Path $runDir 'summary.txt') "verdict=FAIL`nexit=$($LASTEXITCODE)`nreason=build-failed`n"
            Write-Summary 'FAIL' $LASTEXITCODE $buildLog
            exit $LASTEXITCODE
        }

        $log = Join-Path $runDir 'roslynator.log'
        $sarif = Join-Path $runDir 'roslynator.sarif.xml'
        $rosArgs = @('tool','run','roslynator','analyze',$solution,'--severity-level','warning','--output',$sarif)
        & dotnet @rosArgs 2>&1 | Tee-Object -FilePath $log
        $toolExit = $LASTEXITCODE

        $diagLines = @()
        if (Test-Path -LiteralPath $log) {
            # RS0025 duplicate-public-API noise can appear under roslynator multi-target analysis; build is the source of truth.
            $diagLines = @(Select-String -LiteralPath $log -Pattern ':\s+(warning|error)\s+[A-Z]+\d{4}:' -ErrorAction SilentlyContinue |
                Where-Object { $_.Line -notmatch 'RS0025:.*appears more than once in the public API files' })
        }
        $blockingCount = $diagLines.Count
        $verdict = 'PASS'
        $exitCode = 0
        if ($toolExit -ne 0 -and $toolExit -ne 1) { $verdict = 'FAIL'; $exitCode = $toolExit }
        elseif ($blockingCount -gt 0) { $verdict = 'FAIL'; $exitCode = 2 }
        elseif ($AnalyzeMode -eq 'Triage' -and $toolExit -ne 0) { $verdict = 'FAIL'; $exitCode = $toolExit }

        $summary = @(
            "verdict=$verdict"
            "exit=$exitCode"
            "tool_exit=$toolExit"
            "mode=$AnalyzeMode"
            "blocking_diagnostics=$blockingCount"
            "log=$(Rel $log)"
            "sarif=$(Rel $sarif)"
        ) -join "`n"
        Write-Report (Join-Path $runDir 'summary.txt') $summary
        if ($blockingCount -gt 0) {
            Write-Output "Blocking diagnostics:"
            $diagLines | Select-Object -First 40 | ForEach-Object { Write-Output $_.Line }
        }
        Write-Summary $verdict $exitCode $log
        exit $exitCode
    }

    function Invoke-Lint {
        $runDir = Get-RunDirectory 'lint'
        if ($List) {
            Write-Output 'ENUM lint scope=tools/**/*.ps1,*.psm1,*.psd1'
            Write-Output 'ENUM lint tool=PSScriptAnalyzer (if installed)'
            exit 0
        }
        $scripts = @(Get-ChildItem -LiteralPath (Join-Path $repoRoot 'tools') -Recurse -File -Include *.ps1,*.psm1,*.psd1 -ErrorAction SilentlyContinue)
        $log = Join-Path $runDir 'lint.log'
        if ($scripts.Count -eq 0) {
            $msg = 'No PowerShell scripts found under tools/. Lint skipped.'
            $msg | Tee-Object -FilePath $log
            Write-Report (Join-Path $runDir 'summary.txt') "verdict=PASS`nexit=0`nreason=no-powershell-scripts`n"
            Write-Summary 'PASS' 0 $log
            exit 0
        }
        if (-not (Get-Module -ListAvailable -Name PSScriptAnalyzer)) {
            $msg = 'PSScriptAnalyzer not found; lint skipped. Install-Module PSScriptAnalyzer -Scope CurrentUser'
            $msg | Tee-Object -FilePath $log
            Write-Report (Join-Path $runDir 'summary.txt') "verdict=FAIL`nexit=2`nreason=psscriptanalyzer-missing`n"
            Write-Summary 'SKIP' 0 $log
            exit 0
        }
        Import-Module PSScriptAnalyzer -ErrorAction Stop
        $results = @()
        foreach ($s in $scripts) {
            $results += Invoke-ScriptAnalyzer -Path $s.FullName -Severity Warning,Error
        }
        $results | ForEach-Object { "{0}:{1} {2} {3}" -f (Rel $_.ScriptPath), $_.Line, $_.RuleName, $_.Message } | Tee-Object -FilePath $log
        $count = @($results).Count
        $verdict = if ($count -eq 0) { 'PASS' } else { 'FAIL' }
        $exitCode = if ($count -eq 0) { 0 } else { 2 }
        Write-Report (Join-Path $runDir 'summary.txt') "verdict=$verdict`nexit=$exitCode`nfindings=$count`n"
        if ($count -eq 0) { 'No PSScriptAnalyzer findings.' | Tee-Object -FilePath $log -Append }
        Write-Summary $verdict $exitCode $log
        exit $exitCode
    }

    function Invoke-Audit {
        $runDir = Get-RunDirectory 'audit'
        if ($List) {
            Write-Output 'ENUM audit command=dotnet list package --vulnerable --include-transitive'
            Write-Output 'ENUM audit primary=devskim analyze -I src (bad-security-choice patterns)'
            Write-Output 'ENUM audit primary=semgrep scan --config p/csharp --metrics=off src (SAST)'
            Write-Output 'ENUM audit primary=opengrep scan --config auto --taint-intrafile src (SAST)'
            Write-Output 'ENUM audit optional=gitleaks dir --source . --no-banner'
            Write-Output 'ENUM audit optional=osv-scanner --licenses="MIT,Apache-2.0,BSD-2-Clause,BSD-3-Clause,ISC" .'
            exit 0
        }
        $log = Join-Path $runDir 'audit.log'
        $failed = $false

        # PRIMARY: DevSkim - bad security choices / insecure patterns in source.
        $devskim = Get-Command devskim -ErrorAction SilentlyContinue
        if ($devskim) {
            $devskimReport = Join-Path $runDir 'devskim.sarif'
            # DS176209/DS172412 are manual-review/noise in this codebase; keep actionable rules.
            # Fonts manifest is font metadata (not secrets) - excluded to avoid DS173237 false positives.
            & devskim analyze -I src -f sarif -O $devskimReport --ignore-rule-ids DS176209,DS172412 -g '**/bin/**,**/obj/**,**/.git/**,**/XtermSharp.Net.Fonts.Universal/font-manifest.json,**/XtermSharp.Net.Fonts.Universal/FontsInfo.cs' 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'devskim.log') | Out-Null
            "devskim_exit=$LASTEXITCODE" | Out-File -FilePath $log -Encoding utf8
            if ($LASTEXITCODE -ne 0) { $failed = $true }
        } else {
            "devskim=SKIP(not installed)" | Out-File -FilePath $log -Encoding utf8
        }

        # PRIMARY: Semgrep SAST.
        $semgrep = Get-Command semgrep -ErrorAction SilentlyContinue
        if ($semgrep) {
            $semgrepReport = Join-Path $runDir 'semgrep.json'
            $semgrepConfig = if ($env:SEMGREP_CONFIG) { $env:SEMGREP_CONFIG } else { 'p/csharp' }
            & semgrep scan --config $semgrepConfig --json --output $semgrepReport --metrics=off src 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'semgrep.log') | Out-Null
            $sgCode = $LASTEXITCODE
            if ($sgCode -ne 0 -and -not (Test-Path -LiteralPath $semgrepReport)) {
                "semgrep=WARN(exit $sgCode, no report; config/network unavailable)" | Out-File -FilePath $log -Append -Encoding utf8
            } else {
                "semgrep_exit=$sgCode" | Out-File -FilePath $log -Append -Encoding utf8
                if ($sgCode -ne 0) { $failed = $true }
            }
        } else {
            "semgrep=SKIP(not installed)" | Out-File -FilePath $log -Append -Encoding utf8
        }

        # PRIMARY: Opengrep SAST.
        $opengrep = Get-Command opengrep -ErrorAction SilentlyContinue
        if (-not $opengrep) {
            $opengrepPath = 'D:\Users\msokolowski\.opengrep\cli\latest\opengrep.exe'
            if (Test-Path -LiteralPath $opengrepPath) { $opengrep = Get-Item -LiteralPath $opengrepPath }
        }
        if ($opengrep) {
            $opengrepReport = Join-Path $runDir 'opengrep.json'
            $opengrepCmd = if ($opengrep -is [System.Management.Automation.CommandInfo]) { $opengrep.Source } else { $opengrep.FullName }
            & $opengrepCmd scan --config auto --taint-intrafile --json --output $opengrepReport src 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'opengrep.log') | Out-Null
            $ogCode = $LASTEXITCODE
            if ($ogCode -ne 0 -and -not (Test-Path -LiteralPath $opengrepReport)) {
                "opengrep=WARN(exit $ogCode, no report; config/network unavailable)" | Out-File -FilePath $log -Append -Encoding utf8
            } else {
                "opengrep_exit=$ogCode" | Out-File -FilePath $log -Append -Encoding utf8
                if ($ogCode -ne 0) { $failed = $true }
            }
        } else {
            "opengrep=SKIP(not installed)" | Out-File -FilePath $log -Append -Encoding utf8
        }

        # SECONDARY: NuGet vulnerable packages.
        & dotnet list (Join-Path $repoRoot 'src/XtermSharp.Net/XtermSharp.Net.csproj') package --vulnerable --include-transitive 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'vuln-core.log') | Out-Null
        $code1 = $LASTEXITCODE
        & dotnet list (Join-Path $repoRoot 'src/XtermSharp.Net.Avalonia/XtermSharp.Net.Avalonia.csproj') package --vulnerable --include-transitive 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'vuln-avalonia.log') | Out-Null
        $code2 = $LASTEXITCODE
        "nuget_vulnerable_core_exit=$code1" | Out-File -FilePath $log -Append -Encoding utf8
        "nuget_vulnerable_avalonia_exit=$code2" | Out-File -FilePath $log -Append -Encoding utf8
        if ($code1 -ne 0 -or $code2 -ne 0) { $failed = $true }

        $gitleaks = Get-Command gitleaks -ErrorAction SilentlyContinue
        if ($gitleaks) {
            $gitleaksArgs = @('dir','.', '--no-banner', '--redact', '--report-path', (Join-Path $runDir 'gitleaks.json'), '--report-format', 'json', '--exit-code', '1')
            $gitleaksConfig = Join-Path $repoRoot '.gitleaks.toml'
            if (Test-Path -LiteralPath $gitleaksConfig) { $gitleaksArgs += @('--config', $gitleaksConfig) }
            & gitleaks @gitleaksArgs 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'gitleaks.log') | Out-Null
            "gitleaks_exit=$LASTEXITCODE" | Out-File -FilePath $log -Append -Encoding utf8
            if ($LASTEXITCODE -ne 0) { $failed = $true }
        } else {
            "gitleaks=SKIP(not installed)" | Out-File -FilePath $log -Append -Encoding utf8
        }

        $osv = Get-Command osv-scanner -ErrorAction SilentlyContinue
        if ($osv) {
            & osv-scanner . 2>&1 | Tee-Object -FilePath (Join-Path $runDir 'osv-scanner.log') | Out-Null
            "osv_scanner_exit=$LASTEXITCODE" | Out-File -FilePath $log -Append -Encoding utf8
            if ($LASTEXITCODE -ne 0) { $failed = $true }
        } else {
            "osv_scanner=SKIP(not installed)" | Out-File -FilePath $log -Append -Encoding utf8
        }

        $verdict = if ($failed) { 'FAIL' } else { 'PASS' }
        $exitCode = if ($failed) { 2 } else { 0 }
        Write-Report (Join-Path $runDir 'summary.txt') "verdict=$verdict`nexit=$exitCode`n"
        Get-Content -LiteralPath $log | Write-Output
        Write-Summary $verdict $exitCode $log
        exit $exitCode
    }

    function Invoke-Check {
        $runDir = Get-RunDirectory 'check'
        $steps = @('lint', 'build', 'format', 'analyze', 'quality-gate', 'quality-report', 'test')
        $results = @()
        $overall = 0
        foreach ($step in $steps) {
            Write-Output "==> $step"
            $stepArgs = @('-NoProfile', '-File', $PSCommandPath, $step)
            switch ($step) {
                'build'   { $stepArgs += @('-Config', $Config) }
                'format'  { $stepArgs += @('-Severity', $Severity) }
                'analyze' { $stepArgs += @('-AnalyzeMode', 'Gate') }
                'quality-gate' {
                    $stepArgs += @('-Path', $script:QualityPath, '-MaxCcn', "$script:MaxCcn", '-MaxNloc', "$script:MaxNloc", '-MaxDuplicateLinePercent', "$script:MaxDuplicateLinePercent")
                }
                'quality-report' {
                    $stepArgs += @('-Path', $script:QualityPath, '-CcnThreshold', "$script:CcnThreshold", '-LengthThreshold', "$script:LengthThreshold")
                }
                'test' { $stepArgs += @('-Config', $Config) }
            }
            & pwsh @stepArgs
            $code = $LASTEXITCODE
            $results += "${step}=$code"
            if ($code -ne 0 -and $overall -eq 0) { $overall = $code }
        }
        $verdict = if ($overall -eq 0) { 'PASS' } else { 'FAIL' }
        $log = Join-Path $runDir 'check.log'
        ($results -join [Environment]::NewLine) | Tee-Object -FilePath $log
        $summary = @(
            "verdict=$verdict"
            "exit=$overall"
            "steps=$($results -join ', ')"
        ) -join "`n"
        Write-Report (Join-Path $runDir 'summary.txt') ($summary + "`n")
        Write-Summary $verdict $overall $log
        exit $overall
    }

    function Invoke-QualityReport {
        Invoke-DevQualityReport
    }

    function Invoke-QualityGate {
        Invoke-DevQualityGate
    }

    # Help wins over dispatch: '<cmd> help', 'help [<cmd>]', '-Help' never leak
    # the literal 'help' into a command body.
    if ($Help -or $Command -eq 'help' -or ($Command -eq '' -and $SubTarget -eq 'help')) {
        $key = if ($Command -in $devCommands) { $Command }
               elseif ($Command -eq 'help' -and $SubTarget -in $devCommands) { $SubTarget }
               else { 'general' }
        Show-Help $key
        exit 0
    }
    if ($Command -eq '') { Show-Help; exit 0 }
    if ($SubTarget -eq 'help' -and $Command -in $devCommands) { Show-Help $Command; exit 0 }
    if ($Rest.Count -gt 0) {
        $bad = @($Rest | Where-Object { $_ -like '-*' } | Select-Object -First 1)
        $detail = if ($bad.Count -gt 0) { "unknown switch '$($bad[0])'" }
                  else { "unexpected argument '$($Rest[0])'" }
        Write-Output "ERROR: $detail; run '$Command help' for valid arguments"
        exit 2
    }
    if ($SubTarget -ne '') {
        Write-Output "ERROR: unexpected argument '$SubTarget' for command '$Command'; run '$Command help' for valid arguments"
        exit 2
    }
    if ($Command -notin $devCommands) {
        Write-Output "Unknown command '$Command'. valid: $($devCommands -join ' ')"
        exit 2
    }
    switch ($Command.ToLowerInvariant()) {
        'build'          { Invoke-Build }
        'test'           { Invoke-Test }
        'format'         { Invoke-Format }
        'analyze'        { Invoke-Analyze }
        'lint'           { Invoke-Lint }
        'audit'          { Invoke-Audit }
        'check-security' { Invoke-Audit }
        'quality-report' { Invoke-QualityReport }
        'quality-gate'   { Invoke-QualityGate }
        'check'          { Invoke-Check }
        default          { Write-Output "Unknown command '$Command'. valid: $($devCommands -join ' ')"; exit 2 }
    }
}
finally {
    Pop-Location
}