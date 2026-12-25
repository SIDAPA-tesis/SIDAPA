# Funciones compartidas por estado-tareas, nueva-tarea y cerrar-tarea.
# ASCII a proposito: Windows PowerShell 5.1 lee un .ps1 sin BOM como ANSI.

[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
$OutputEncoding = New-Object System.Text.UTF8Encoding $false

$DocsDir = 'docs/tareas'
$PorLlenar = '_(por llenar)_'

function Invoke-Git([string]$Dir, [string[]]$GitArgs) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & git -C $Dir -c core.quotepath=off @GitArgs 2>$null } finally { $ErrorActionPreference = $old }
}

# Los scripts viven en SIDAPA o en uno de sus worktrees: el checkout principal es el dueno del .git comun,
# y sidapa-reader es su carpeta hermana.
function Get-Repos {
    $common = Invoke-Git $PSScriptRoot @('rev-parse', '--path-format=absolute', '--git-common-dir')
    if (-not $common) { throw "No encuentro el repo de SIDAPA a partir de $PSScriptRoot" }
    $sidapa = Split-Path ($common | Select-Object -First 1) -Parent
    $repos = [ordered]@{ SIDAPA = $sidapa }
    $reader = Join-Path (Split-Path $sidapa -Parent) 'sidapa-reader'
    if (Test-Path -LiteralPath (Join-Path $reader '.git')) { $repos['sidapa-reader'] = $reader }
    return $repos
}

function Get-TaskNumber([string]$Text) {
    if ($Text -match '^(?:SCRUM-)?(\d+)$') { return [int]$Matches[1] }
    throw "Tarea invalida: '$Text'. Usa SCRUM-84 o 84."
}

function Get-Worktrees([string]$Repo) {
    $map = @{}
    $path = $null
    foreach ($line in Invoke-Git $Repo @('worktree', 'list', '--porcelain')) {
        if ($line -match '^worktree (.+)$') { $path = $Matches[1] }
        elseif ($line -match '^branch refs/heads/(.+)$') { $map[$Matches[1]] = $path }
    }
    return $map
}

# Nombre de rama -> ref que se puede leer (la local si existe; si no, la de origin).
function Get-TaskBranches([string]$Repo) {
    $map = [ordered]@{}
    $refs = Invoke-Git $Repo @('for-each-ref', '--format=%(refname)', 'refs/heads/SCRUM-*', 'refs/remotes/origin/SCRUM-*')
    foreach ($ref in $refs) {
        $name = $ref -replace '^refs/heads/', '' -replace '^refs/remotes/origin/', ''
        if ($name -notmatch '^SCRUM-\d+(-|$)') { continue }
        if (-not $map.Contains($name)) { $map[$name] = $ref }
    }
    return $map
}

function Get-BranchTask([string]$Branch) {
    if ($Branch -match '^SCRUM-(\d+)') { return [int]$Matches[1] }
    return 0
}

function Get-Count([string]$Repo, [string[]]$Range) {
    return [int](Invoke-Git $Repo (@('rev-list', '--count') + $Range) | Select-Object -First 1)
}

function Test-GitPath([string]$Repo, [string]$Object) {
    Invoke-Git $Repo @('cat-file', '-e', $Object) | Out-Null
    return $LASTEXITCODE -eq 0
}
