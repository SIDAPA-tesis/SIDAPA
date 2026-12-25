<#
  Cierra una tarea: revisa sus ramas en los dos repos y, si todo pasa, hace git push origin de cada una.
  Primero revisa todo y solo despues sube: nunca queda un repo publicado y el otro no por un error que se podia ver.

  cerrar-tarea.ps1 -Tarea 84 -SoloRevisar    revisa sin subir nada
  cerrar-tarea.ps1 -Tarea 84                 revisa y sube
#>
param([Parameter(Mandatory)][string]$Tarea, [switch]$SoloRevisar)
. (Join-Path $PSScriptRoot 'comun.ps1')

$n = Get-TaskNumber $Tarea
$key = "SCRUM-$n"
$repos = Get-Repos
$script:errors = 0
function Fail([string]$Msg) { $script:errors++; Write-Output "ERROR  $Msg" }

$sensitive = '(^|/)(\.env|cookies\.txt|privatekey|publickey|secrets\.json|service-account[^/]*\.json|[^/]+\.(pem|pfx|p12|key))$'
$work = @()
foreach ($name in $repos.Keys) {
    $worktrees = Get-Worktrees $repos[$name]
    foreach ($branch in @($worktrees.Keys | Where-Object { (Get-BranchTask $_) -eq $n })) {
        $work += @{ Name = $name; Path = $worktrees[$branch]; Branch = $branch }
    }
}
if (-not $work.Count) { Write-Output "ERROR  $key no tiene worktree en ningun repo."; exit 1 }

$docsFound = $false
foreach ($w in $work) {
    $dir = $w.Path; $label = "$($w.Name) ($($w.Branch))"
    Invoke-Git $dir @('fetch', '--prune', '--quiet', 'origin') | Out-Null
    if ($LASTEXITCODE -ne 0) { Fail "${label}: no se pudo hacer fetch de origin." }

    $dirty = @(Invoke-Git $dir @('status', '--porcelain'))
    if ($dirty.Count) { Fail "${label}: $($dirty.Count) cambios sin commit: $(($dirty | Select-Object -First 5 | ForEach-Object { $_.Substring(3) }) -join ', ')" }

    $behind = Get-Count $dir 'HEAD..origin/dev'
    if ($behind) { Fail "${label}: le faltan $behind commits de dev. Haz git merge origin/dev, vuelve a compilar y a correr las pruebas." }
    if (-not (Get-Count $dir 'origin/dev..HEAD')) { Fail "${label}: no tiene commits propios. Si la tarea no necesita este repo, dilo en el reporte y borra el worktree." }

    $badMsgs = @(Invoke-Git $dir @('log', '--no-merges', '--format=%h %s', 'origin/dev..HEAD') | Where-Object { $_ -notmatch '^\w+ SCRUM-\d+ ' })
    if ($badMsgs.Count) { Fail "${label}: commits sin clave SCRUM al inicio: $($badMsgs -join ' | ')" }

    $files = @(Invoke-Git $dir @('diff', '--name-only', '--diff-filter=d', 'origin/dev...HEAD'))
    $secrets = @($files | Where-Object { $_ -match $sensitive })
    if ($secrets.Count) { Fail "${label}: archivos que no se suben: $($secrets -join ', ')" }

    $markers = @(Invoke-Git $dir @('grep', '-lE', '^(<{7} |>{7} )', 'HEAD', '--'))
    if ($markers.Count) { Fail "${label}: quedan marcas de conflicto en $($markers -join ', ')" }

    $docs = Join-Path $dir "$DocsDir/$key"
    if (Test-Path -LiteralPath $docs) {
        $docsFound = $true
        foreach ($file in 'plan.md', 'handoff.md', 'reporte.md') {
            $path = Join-Path $docs $file
            if (-not (Test-Path -LiteralPath $path)) { Fail "${label}: falta $DocsDir/$key/$file"; continue }
            $text = [IO.File]::ReadAllText($path)
            $pending = ([regex]::Matches($text, [regex]::Escape($PorLlenar))).Count
            if ($pending) { Fail "${label}: $file tiene $pending secciones por llenar" }
            if ($file -eq 'handoff.md' -and $text -notmatch '(?m)^\*\*Estado:\*\*\s*Terminada') { Fail "${label}: el handoff no dice '**Estado:** Terminada'" }
        }
    }
}
if (-not $docsFound) { Fail "$key no tiene $DocsDir/$key en ninguno de sus worktrees." }

if ($script:errors) { Write-Output ''; Write-Output "$($script:errors) pendientes. No se subio nada."; exit 1 }
if ($SoloRevisar) { Write-Output "OK     $key lista para subir: $(($work | ForEach-Object { "$($_.Name)/$($_.Branch)" }) -join ', ')"; exit 0 }

foreach ($w in $work) {
    # Sin --force: si origin tiene commits que aqui no estan, hay que traerlos, no pisarlos.
    $out = & git -C $w.Path push --porcelain -u origin $w.Branch 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) {
        Write-Output "ERROR  $($w.Name): el push de $($w.Branch) fallo:"
        $out | ForEach-Object { Write-Output "       $_" }
        exit 1
    }
    Write-Output "SUBIDA $($w.Name)  $($w.Branch)  $(Invoke-Git $w.Path @('rev-parse', '--short', 'HEAD'))"
    $url = "$(Invoke-Git $w.Path @('remote', 'get-url', 'origin'))"
    if ($url -match 'github\.com[:/](.+?)(\.git)?$') {
        Write-Output "       abrir PR a dev: https://github.com/$($Matches[1])/compare/dev...$($w.Branch)?expand=1"
    } else {
        Write-Output "       sin liga de PR: origin no es de GitHub ($url). Base dev, rama $($w.Branch)."
    }
}
if ($work.Count -gt 1) { Write-Output 'ORDEN  Son dos PR. Lo normal es mergear primero sidapa-reader; las excepciones estan en references/reparto-entre-repos.md.' }
exit 0
