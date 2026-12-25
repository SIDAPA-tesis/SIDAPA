<#
  Tablero de tareas de SIDAPA y sidapa-reader, calculado desde git (no hay un indice que mantener).
  Lista las ramas SCRUM-n que no estan en dev, con su worktree, su handoff y los choques entre ellas.

  estado-tareas.ps1                 tareas activas
  estado-tareas.ps1 -Tarea 84       solo una, con sus archivos
  estado-tareas.ps1 -Todas          tambien las integradas
  estado-tareas.ps1 -SinFetch       sin red
#>
param([string]$Tarea, [switch]$Todas, [switch]$SinFetch)

. (Join-Path $PSScriptRoot 'comun.ps1')
$only = if ($Tarea) { Get-TaskNumber $Tarea } else { 0 }
$repos = Get-Repos
$items = @()
$devLogs = @{}

# Los PR se mergean con squash: la rama nunca queda como ancestro de dev y "git branch --merged" no la ve.
function Get-Integration([string]$Repo, [string]$Ref, [string]$Branch, [string]$DevLog) {
    Invoke-Git $Repo @('merge-base', '--is-ancestor', $Ref, 'origin/dev') | Out-Null
    if ($LASTEXITCODE -eq 0) { return 'ancestro' }

    $devTree = Invoke-Git $Repo @('rev-parse', 'origin/dev^{tree}')
    $merged = Invoke-Git $Repo @('merge-tree', '--write-tree', 'origin/dev', $Ref)
    if ($LASTEXITCODE -eq 0 -and ($merged | Select-Object -First 1) -eq $devTree) { return 'sin diferencias' }

    $track = Invoke-Git $Repo @('for-each-ref', '--format=%(upstream:track)', "refs/heads/$Branch")
    $n = Get-BranchTask $Branch
    if ("$track" -match 'gone' -and $DevLog -match "(?im)^scrum[\s-]?$n\b") { return 'PR mergeado' }
    return $null
}

foreach ($name in $repos.Keys) {
    $repo = $repos[$name]
    if (-not $SinFetch) {
        Invoke-Git $repo @('fetch', '--prune', '--quiet', 'origin') | Out-Null
        if ($LASTEXITCODE -ne 0) { Write-Output "AVISO  $name`: fetch fallo; el tablero usa lo ultimo que se bajo." }
    }
    $devLog = (Invoke-Git $repo @('log', '--format=%s', 'origin/dev')) -join "`n"
    $devLogs[$name] = $devLog
    $worktrees = Get-Worktrees $repo
    $branches = Get-TaskBranches $repo

    foreach ($branch in $branches.Keys) {
        $n = Get-BranchTask $branch
        if ($only -and $n -ne $only) { continue }
        $ref = $branches[$branch]
        $path = $worktrees[$branch]
        $dirty = @()
        if ($path -and (Test-Path -LiteralPath $path)) {
            $dirty = @(Invoke-Git $path @('status', '--porcelain', '--untracked-files=all') | ForEach-Object { $_.Substring(3) -replace '^.* -> ', '' })
        }
        $integration = Get-Integration $repo $ref $branch $devLog
        $own = Get-Count $repo "origin/dev..$ref"
        $docs = "$DocsDir/SCRUM-$n"
        $hasLocalDocs = $path -and (Test-Path -LiteralPath (Join-Path $path "$docs/handoff.md"))
        # Una rama recien creada es ancestro de dev igual que una ya mergeada: la nueva no tiene mas movimiento
        # en su reflog que el de su creacion.
        if ($integration -eq 'ancestro' -and $path -and (Get-Count $repo @('-g', "refs/heads/$branch")) -le 1) { $integration = $null }

        $handoff = $null
        if ($hasLocalDocs) { $handoff = Get-Content -LiteralPath (Join-Path $path "$docs/handoff.md") -Encoding UTF8 }
        elseif (Test-GitPath $repo "${ref}:$docs/handoff.md") { $handoff = Invoke-Git $repo @('show', "${ref}:$docs/handoff.md") }
        $state = @($handoff | Where-Object { $_ -match '^\*\*Estado:\*\*\s*(.+)$' } | ForEach-Object { $Matches[1].Trim() })[0]

        # Un handoff que no se actualizo engana mas que uno que falta: se dice cuantos commits lleva de atraso.
        $stale = $null
        if ($handoff) {
            $empty = @($handoff | Where-Object { $_ -match [regex]::Escape($PorLlenar) }).Count
            $lastDoc = Invoke-Git $repo @('log', '-1', '--format=%H', $ref, '--', "$docs/handoff.md")
            $edited = @($dirty | Where-Object { $_ -eq "$docs/handoff.md" }).Count
            $late = if ($lastDoc -and -not $edited) { Get-Count $repo @('--no-merges', "$lastDoc..$ref") } else { 0 }
            if ($empty) { $stale = "HANDOFF SIN LLENAR ($empty secciones)" }
            elseif ($late) { $stale = "handoff $late commits atrasado" }
        }

        $files = @(Invoke-Git $repo @('diff', '--name-only', "origin/dev...$ref")) + $dirty | Where-Object { $_ } | Sort-Object -Unique
        $items += [pscustomobject]@{
            Repo = $name; RepoPath = $repo; Task = $n; Branch = $branch; Ref = $ref; Path = $path
            Ahead = $own; Behind = (Get-Count $repo "$ref..origin/dev"); Dirty = $dirty; Integration = $integration
            State = $state; Stale = $stale; Handoff = [bool]$handoff; LocalDocs = $hasLocalDocs; Docs = $docs; Files = @($files)
            Published = [bool](Invoke-Git $repo @('for-each-ref', "refs/remotes/origin/$branch"))
            Last = (Invoke-Git $repo @('log', '-1', '--format=%h %cs %s', $ref))
        }
    }
}

# En una tarea de dos repos los documentos viven en uno solo: la rama del otro no esta "sin handoff".
foreach ($t in $items | Where-Object { -not $_.Handoff }) {
    $home2 = $items | Where-Object { $_.Task -eq $t.Task -and $_.Repo -ne $t.Repo -and $_.Handoff } | Select-Object -First 1
    if ($home2) { $t.State = "$($home2.State) (documentos en $($home2.Repo))" }
}

$active = @($items | Where-Object { -not $_.Integration })
$done = @($items | Where-Object { $_.Integration })

Write-Output "TAREAS ACTIVAS ($($active.Count))"
foreach ($t in $active | Sort-Object Task, Repo) {
    $state = if ($t.State) { $t.State } elseif ($t.Handoff) { 'handoff sin estado' } else { 'sin handoff' }
    Write-Output ''
    Write-Output "SCRUM-$($t.Task)  [$($t.Repo)]  $state$(if ($t.Stale) { "  -  $($t.Stale)" })"
    Write-Output "  rama      $($t.Branch)  (+$($t.Ahead) / -$($t.Behind) respecto a dev)$(if (-not $t.Published) { '  SIN PUBLICAR' })"
    Write-Output "  ultimo    $($t.Last)"
    Write-Output "  worktree  $(if ($t.Path) { "$($t.Path)$(if ($t.Dirty.Count) { "  ($($t.Dirty.Count) archivos sin commit)" })" } else { 'ninguno (solo en origin o rama local)' })"
    if ($t.LocalDocs) { Write-Output "  handoff   $($t.Path)/$($t.Docs)/handoff.md" }
    elseif ($t.Handoff) { Write-Output "  handoff   git -C `"$($t.RepoPath)`" show `"$($t.Ref):$($t.Docs)/handoff.md`"" }
    if ($only) { $t.Files | ForEach-Object { Write-Output "    $_" } }
}

$alerts = @()
for ($i = 0; $i -lt $active.Count; $i++) {
    for ($j = $i + 1; $j -lt $active.Count; $j++) {
        $a = $active[$i]; $b = $active[$j]
        if ($a.Repo -ne $b.Repo) { continue }
        # Rama apilada: comparte los archivos de su base, no es un choque.
        Invoke-Git $a.RepoPath @('merge-base', '--is-ancestor', $a.Ref, $b.Ref) | Out-Null
        if ($LASTEXITCODE -eq 0 -and $a.Ahead -gt 0) { $alerts += "APILADA   $($b.Branch) contiene a $($a.Branch) [$($a.Repo)]: mergea primero la segunda."; continue }
        Invoke-Git $a.RepoPath @('merge-base', '--is-ancestor', $b.Ref, $a.Ref) | Out-Null
        if ($LASTEXITCODE -eq 0 -and $b.Ahead -gt 0) { $alerts += "APILADA   $($a.Branch) contiene a $($b.Branch) [$($a.Repo)]: mergea primero la segunda."; continue }

        $shared = @($a.Files | Where-Object { $b.Files -contains $_ })
        $label = "SCRUM-$($a.Task) y SCRUM-$($b.Task) [$($a.Repo)]"
        if ($shared.Count) {
            $list = ($shared | Select-Object -First 5) -join ', '
            $alerts += "CHOQUE    $label tocan $($shared.Count) archivos en comun: $list$(if ($shared.Count -gt 5) { '...' })"
        }
        if (($a.Files -match '/Migrations/').Count -and ($b.Files -match '/Migrations/').Count) {
            $alerts += "MIGRACION $label agregan migraciones: la segunda en mergear la regenera (sidapa-backend, references/ef-core.md)."
        }
    }
}
foreach ($t in $active) {
    # Se busca en el historial de dev y no en las ramas: al mergear, la rama se borra.
    foreach ($other in $repos.Keys | Where-Object { $_ -ne $t.Repo }) {
        $stillActive = @($active | Where-Object { $_.Task -eq $t.Task -and $_.Repo -eq $other }).Count
        if (-not $stillActive -and $devLogs[$other] -match "(?im)^scrum[\s-]?$($t.Task)\b") {
            $alerts += "A MEDIAS  SCRUM-$($t.Task) ya esta en dev de $other, pero no en dev de $($t.Repo) (rama $($t.Branch))."
        }
    }
}

# Los avisos de arriba solo ven tareas activas. Si las dos ramas ya se cerraron y el reader se quedo atras, solo se nota
# comparando los dos dev: un campo que falta no da error en SIDAPA, llega null.
if ($repos.Contains('sidapa-reader')) {
    $sidapa = $repos['SIDAPA']; $reader = $repos['sidapa-reader']
    $client = (Invoke-Git $sidapa @('grep', '-h', '-E', '(Post|Get)Async\(', 'origin/dev', '--', '*TaxScanClient.cs')) -join "`n"
    $main = (Invoke-Git $reader @('grep', '-h', '-E', '@\w+\.(post|get)\(', 'origin/dev', '--', 'app')) -join "`n"
    $routes = @([regex]::Matches($client, 'Async\(\s*"/?([\w/-]+)"') | ForEach-Object { $_.Groups[1].Value } | Where-Object { -not $main.Contains("/$_`"") })
    if ($routes.Count) { $alerts += "CONTRATO  dev de SIDAPA llama rutas que dev de sidapa-reader no tiene: $($routes -join ', ')" }

    $dtos = (Invoke-Git $sidapa @('grep', '-h', '-e', '.', 'origin/dev', '--', '*DTOs/TaxScan/*Dto.cs') | ForEach-Object { $_ -replace '//.*$', '' }) -join "`n"
    $names = @([regex]::Matches($dtos, '[\w>?\]]\s+([A-Z]\w*)\s*(?:=\s*\w+\s*)?[,)]') |
        ForEach-Object { ($_.Groups[1].Value -creplace '(?<=[a-z0-9])([A-Z])', '_$1').ToLowerInvariant() } | Sort-Object -Unique)
    if ($names.Count) {
        $known = @(Invoke-Git $reader @('grep', '-hwoE', ($names -join '|'), 'origin/dev', '--', 'app') | Sort-Object -Unique)
        $fields = @($names | Where-Object { $known -notcontains $_ })
        if ($fields.Count) { $alerts += "CONTRATO  dev de SIDAPA espera campos que dev de sidapa-reader no manda (llegan null): $(($fields | Select-Object -First 8) -join ', ')$(if ($fields.Count -gt 8) { " y $($fields.Count - 8) mas" })" }
    }
}
if ($alerts.Count) {
    Write-Output ''
    Write-Output 'AVISOS'
    $alerts | Select-Object -Unique | ForEach-Object { Write-Output "  $_" }
}

if ($Todas -or $only) {
    Write-Output ''
    Write-Output "INTEGRADAS EN DEV ($($done.Count))"
    foreach ($t in $done | Sort-Object Task, Repo) { Write-Output "  SCRUM-$($t.Task)  [$($t.Repo)]  $($t.Branch)  ($($t.Integration))$(if ($t.Path) { "  worktree: $($t.Path)" })" }
} elseif ($done.Count) {
    $old = @($done | Where-Object { $_.Path }).Count
    Write-Output ''
    Write-Output "$($done.Count) ramas ya integradas en dev, $old con worktree (detalle con -Todas)."
}
exit 0
