$ErrorActionPreference = 'Stop'

$RepoPath = Split-Path -Parent $MyInvocation.MyCommand.Path
$LogPath = Join-Path $RepoPath '.git\auto-sync.log'
$DebounceSeconds = 30
$PollSeconds = 5

Set-Location $RepoPath

function Write-SyncLog {
    param([string]$Message)

    $line = '{0} {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $Message
    Add-Content -LiteralPath $LogPath -Value $line
    Write-Host $line
}

function Test-BlockedPath {
    param([string]$Path)

    $normalized = $Path.Replace('\', '/').ToLowerInvariant()
    $patterns = @(
        '^\.env($|\.)',
        '\.(pem|key|pfx|p12|sqlite|db|log|zip|exe|pdf|webm)$',
        '(^|/)(vendor|node_modules|storage|scratch|lumn-windows|presentacion)(/|$)',
        '(^|/)(debug_|test_output|test_result|test_results|check_|run_single_test)',
        '(^|/)composer\.phar$',
        '(^|/)cloudflared\.exe$'
    )

    foreach ($pattern in $patterns) {
        if ($normalized -match $pattern) {
            return $true
        }
    }

    return $false
}

function Sync-Project {
    $status = @(git status --porcelain)
    if ($status.Count -eq 0) {
        return
    }

    Start-Sleep -Seconds $DebounceSeconds

    $status = @(git status --porcelain)
    if ($status.Count -eq 0) {
        return
    }

    git add -A

    $stagedPaths = @(git diff --cached --name-only)
    foreach ($path in $stagedPaths) {
        if (Test-BlockedPath -Path $path) {
            git reset -- $path
            Write-SyncLog "Skipped blocked path: $path"
        }
    }

    git diff --cached --quiet
    if ($LASTEXITCODE -eq 0) {
        return
    }

    $stagedDiff = git diff --cached --no-ext-diff --unified=0
    $secretPattern = ('nv' + 'api-') + '|BEGIN ' + '(RSA|OPENSSH|PRIVATE)'
    if ($stagedDiff -match $secretPattern) {
        git reset
        throw 'Secret-like content detected in the staged changes.'
    }

    $branch = git branch --show-current
    $timestamp = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
    git commit -m "chore: auto-sync $timestamp" -m 'Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>'
    git push origin $branch
    Write-SyncLog "Pushed changes to origin/$branch"
}

Write-SyncLog 'AutoGitSync started.'

while ($true) {
    try {
        Sync-Project
    } catch {
        Write-SyncLog "ERROR: $($_.Exception.Message)"
    }

    Start-Sleep -Seconds $PollSeconds
}
