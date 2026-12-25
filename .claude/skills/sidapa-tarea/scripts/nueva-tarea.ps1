<#
  Abre (o retoma) una tarea: rama desde origin/dev, worktree hermano y documentos en docs/tareas/SCRUM-n/.

  nueva-tarea.ps1 -Tarea 84 -Nombre "reporte de facturas" -Repo SIDAPA
  nueva-tarea.ps1 -Tarea 84 -Nombre "..." -Repo ambos
  nueva-tarea.ps1 -Tarea 84 -Nombre "..." -Desde SCRUM-83-revision    rama apilada sobre otra sin mergear
  nueva-tarea.ps1 -Tarea 84 -Repo SIDAPA -Continuar                   retoma la rama que ya existe
#>
param(
    [Parameter(Mandatory)][string]$Tarea,
    [string]$Nombre,
    [ValidateSet('SIDAPA', 'reader', 'ambos')][string]$Repo = 'SIDAPA',
    [string]$Desde,
    [switch]$Continuar
)
. (Join-Path $PSScriptRoot 'comun.ps1')

$n = Get-TaskNumber $Tarea
$key = "SCRUM-$n"
$repos = Get-Repos
$targets = switch ($Repo) { 'SIDAPA' { @('SIDAPA') } 'reader' { @('sidapa-reader') } 'ambos' { @('SIDAPA', 'sidapa-reader') } }
foreach ($t in $targets) {
    if (-not $repos.Contains($t)) { Write-Output "ERROR  No encuentro el repo $t junto a $($repos['SIDAPA'])."; exit 1 }
}

function Get-Slug([string]$Text) {
    $plain = -join ($Text.Normalize([Text.NormalizationForm]::FormD).ToCharArray() |
        Where-Object { [Globalization.CharUnicodeInfo]::GetUnicodeCategory($_) -ne 'NonSpacingMark' })
    $slug = ($plain.ToLowerInvariant() -replace '[^a-z0-9]+', '-').Trim('-')
    if ($slug.Length -gt 40) { $slug = $slug.Substring(0, 40) -replace '-[^-]*$', '' }
    return $slug
}

# La tarea puede haber empezado en el otro repo: se reusa su nombre de rama y su carpeta de documentos.
$siblings = @(foreach ($t in $repos.Keys) {
    $wt = Get-Worktrees $repos[$t]
    $wt.Keys | Where-Object { (Get-BranchTask $_) -eq $n } | ForEach-Object { @{ Branch = $_; Path = $wt[$_] } }
})

# Todo se valida antes de crear nada, para no dejar un repo con rama y el otro sin ella.
$plans = @()
foreach ($t in $targets) {
    $dir = $repos[$t]
    Invoke-Git $dir @('fetch', '--prune', '--quiet', 'origin') | Out-Null
    if ($LASTEXITCODE -ne 0) { Write-Output "ERROR  $t`: no se pudo hacer fetch de origin."; exit 1 }

    $existing = @((Get-TaskBranches $dir).Keys | Where-Object { (Get-BranchTask $_) -eq $n })
    $worktrees = Get-Worktrees $dir
    $path = Join-Path (Split-Path $dir -Parent) "$(Split-Path $dir -Leaf)-$key"

    if ($existing.Count -and -not $Continuar) {
        Write-Output "ERROR  $key ya existe en $t`: $($existing -join ', ')."
        $existing | Where-Object { $worktrees[$_] } | ForEach-Object { Write-Output "       worktree: $($worktrees[$_])" }
        Write-Output '       Lee su handoff y retomala con -Continuar, o confirma el numero de la tarea.'
        exit 1
    }
    if ($Continuar -and $existing.Count -gt 1) {
        Write-Output "ERROR  $key tiene varias ramas en $t`: $($existing -join ', '). Abre a mano la que toca."; exit 1
    }
    if (-not $existing.Count -and -not $Nombre -and -not $siblings.Count) { Write-Output "ERROR  Falta -Nombre: $key no tiene rama en $t."; exit 1 }

    $branch = if ($existing.Count) { $existing[0] } elseif ($siblings.Count) { $siblings[0].Branch } else { "$key-$(Get-Slug $Nombre)" }
    $base = 'origin/dev'
    if ($Desde -and -not $existing.Count) {
        $base = @("refs/heads/$Desde", "refs/remotes/origin/$Desde") | Where-Object { Invoke-Git $dir @('rev-parse', '--verify', '--quiet', $_) } | Select-Object -First 1
        if (-not $base) {
            if ($targets.Count -eq 1) { Write-Output "ERROR  La rama base $Desde no existe en $t."; exit 1 }
            $base = 'origin/dev'
        }
    }
    if (-not $worktrees[$branch] -and (Test-Path -LiteralPath $path)) { Write-Output "ERROR  Ya existe la carpeta $path."; exit 1 }
    $plans += @{ Name = $t; Dir = $dir; Branch = $branch; Base = $base; Exists = [bool]$existing.Count; Current = $worktrees[$branch]; Path = $path }
}

foreach ($p in $plans) {
    if ($p.Current) {
        $p.Path = $p.Current
        Write-Output "OK     $($p.Name): el worktree ya estaba en $($p.Path) ($($p.Branch))"
        continue
    }
    if ($p.Exists) { Invoke-Git $p.Dir @('worktree', 'add', '--quiet', $p.Path, $p.Branch) | Out-Null }
    else { Invoke-Git $p.Dir @('worktree', 'add', '--quiet', '--no-track', '-b', $p.Branch, $p.Path, $p.Base) | Out-Null }
    if ($LASTEXITCODE -ne 0) { Write-Output "ERROR  $($p.Name): git worktree add fallo para $($p.Branch) en $($p.Path)."; exit 1 }

    # .env esta en .gitignore: sin copiarlo, docker compose no arranca en el worktree.
    $envFile = Join-Path $p.Dir '.env'
    if (Test-Path -LiteralPath $envFile) { Copy-Item -LiteralPath $envFile -Destination $p.Path }
    Write-Output "OK     $($p.Name): $($p.Path)  rama $($p.Branch) $(if ($p.Exists) { '(ya existia)' } else { "desde $($p.Base -replace '^refs/(heads|remotes)/', '')" })"
}

# Una tarea = una carpeta de documentos. Si toca los dos repos, vive en SIDAPA.
$owner = $plans[0]
$shared = $siblings | Where-Object { Test-Path -LiteralPath (Join-Path $_.Path "$DocsDir/$key/plan.md") } | Select-Object -First 1
if ($shared) { Write-Output "OK     documentos de la tarea: $($shared.Path)/$DocsDir/$key"; exit 0 }
$docs = Join-Path $owner.Path "$DocsDir/$key"
New-Item -ItemType Directory -Force -Path $docs | Out-Null
$title = if ($Nombre) { $Nombre } else { $owner.Branch -replace '^SCRUM-\d+-?', '' -replace '-', ' ' }
$values = @{
    TAREA = $key; NOMBRE = $title; FECHA = (Get-Date -Format 'yyyy-MM-dd')
    REPOS = ($plans | ForEach-Object { $_.Name }) -join ' + '
    RAMAS = ($plans | ForEach-Object { "``$($_.Branch)`` ($($_.Name))" }) -join ' / '
    BASE = ($plans | ForEach-Object { "$($_.Base -replace '^refs/(heads|remotes)/', '') @ $(Invoke-Git $_.Path @('merge-base', 'HEAD', $_.Base) | ForEach-Object { $_.Substring(0, 7) })" }) -join ' / '
}
foreach ($file in 'plan.md', 'handoff.md', 'reporte.md') {
    $target = Join-Path $docs $file
    if (Test-Path -LiteralPath $target) { Write-Output "OK     $target ya existia: no se toco"; continue }
    $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot "../assets/$file"))
    foreach ($k in $values.Keys) { $text = $text.Replace("{{$k}}", $values[$k]) }
    [IO.File]::WriteAllText($target, $text, (New-Object Text.UTF8Encoding $false))
    Write-Output "NUEVO  $target"
}
exit 0
