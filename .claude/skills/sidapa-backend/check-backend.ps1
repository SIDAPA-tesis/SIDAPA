<#
  Checker de las reglas de back-end de SIDAPA que se pueden medir.
  ASCII a proposito: Windows PowerShell 5.1 lee un .ps1 sin BOM como ANSI.

  check-backend.ps1 -Cambios                         solo lo que cambio esta rama respecto a origin/dev
  check-backend.ps1 -Include 'SIDAPA.domain/*'       por patron (ruta relativa a la raiz)
  check-backend.ps1 [-NoWarnings | -Strict]          todo el proyecto
#>
param([switch]$Cambios, [string[]]$Include, [switch]$NoWarnings, [switch]$Strict, [string]$Root)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false
if (-not $Root) { $Root = Join-Path $PSScriptRoot '..\..\..' }
$rootPath = (Resolve-Path -LiteralPath $Root).Path.TrimEnd('\', '/')
$findings = New-Object System.Collections.ArrayList

function Add-Finding([string]$Level, [string]$Rule, [string]$File, [int]$Line, [string]$Msg) {
    [void]$findings.Add([pscustomobject]@{ Level = $Level; Rule = $Rule; File = $File; Line = $Line; Msg = $Msg })
}
function Get-LineAt([string]$Text, [int]$Index) { return ($Text.Substring(0, $Index) -split "`n").Count }
function Find-All([string]$Text, [string]$Pattern) { return [regex]::Matches($Text, $Pattern) }

function Invoke-Git([string[]]$GitArgs) {
    $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try { & git -C $rootPath -c core.quotepath=off @GitArgs 2>$null } finally { $ErrorActionPreference = $old }
}

$changed = $null
$added = @()
if ($Cambios) {
    $base = Invoke-Git @('merge-base', 'HEAD', 'origin/dev')
    if (-not $base) { Write-Output 'ERROR   No encuentro origin/dev: corre git fetch origin.'; exit 1 }
    $untracked = @(Invoke-Git @('ls-files', '--others', '--exclude-standard'))
    $changed = @(Invoke-Git @('diff', '--name-only', '--diff-filter=d', $base)) + $untracked
    # -M: un archivo movido con git mv no cuenta como nuevo, pero si se revisa su ubicacion.
    $added = @(Invoke-Git @('diff', '--name-only', '-M', '--diff-filter=AR', $base)) + $untracked
}

$modules = 'Core|CaseFile|CustomDeclaration'
# Tipo de artefacto -> si lleva submodulo despues del modulo (docs/refactor-arquitectura-modular.md, D4).
$placement = @(
    @{ Path = '^SIDAPA\.domain/(Enums|Rules|Exceptions)/'; Shape = "($modules)/[^/]+\.cs$"; Say = '<Tipo>/<Module>/Archivo.cs' }
    @{ Path = '^SIDAPA\.domain/Entities/'; Shape = "($modules)/(Catalogs|Operative)/[^/]+\.cs$"; Say = 'Entities/<Module>/{Catalogs|Operative}/Archivo.cs' }
    @{ Path = '^SIDAPA\.application/(DTOs|Interface|Services)/'; Shape = "(($modules)/[^/]+/[^/]+\.cs|(TaxScan|External/[^/]+)/[^/]+\.cs)$"; Say = '<Tipo>/<Module>/<Submodule>/Archivo.cs' }
    @{ Path = '^SIDAPA\.infraestructure/Persistence/Configurations/'; Shape = "($modules)/(Catalogs|Operative)/[^/]+\.cs$"; Say = 'Configurations/<Module>/{Catalogs|Operative}/Archivo.cs' }
    @{ Path = '^SIDAPA\.infraestructure/Repositories/'; Shape = "($modules)/[^/]+/[^/]+\.cs$"; Say = 'Repositories/<Module>/<Submodule>/Archivo.cs' }
    @{ Path = '^SIDAPA\.presentation/Controllers/(Web|Api)/'; Shape = "($modules)/[^/]+/[^/]+\.cs$"; Say = 'Controllers/{Web|Api}/<Module>/<Submodule>/Archivo.cs' }
)

$layerBans = @{
    'SIDAPA.domain'          = @('SIDAPA\.(application|infraestructure|presentation)', 'Microsoft\.', 'Npgsql', 'System\.ComponentModel\.DataAnnotations')
    'SIDAPA.application'     = @('SIDAPA\.(infraestructure|presentation)', 'Microsoft\.EntityFrameworkCore', 'Microsoft\.AspNetCore', 'Npgsql', 'Google\.')
    'SIDAPA.infraestructure' = @('SIDAPA\.presentation')
    'SIDAPA.presentation'    = @('SIDAPA\.infraestructure', 'Microsoft\.EntityFrameworkCore', 'Npgsql')
}
$compositionRoot = @('SIDAPA.presentation/Program.cs', 'SIDAPA.presentation/SidapaDbContextFactory.cs')

$files = foreach ($project in $layerBans.Keys) {
    $dir = Join-Path $rootPath $project
    if (Test-Path -LiteralPath $dir) {
        Get-ChildItem -LiteralPath $dir -Recurse -File -Filter '*.cs' |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj|Migrations)[\\/]' }
    }
}

foreach ($file in $files) {
    $rel = $file.FullName.Substring($rootPath.Length + 1).Replace('\', '/')
    if ($Cambios -and $changed -notcontains $rel) { continue }
    if ($Include -and -not ($Include | Where-Object { $rel -like $_ })) { continue }

    $project = $rel.Split('/')[0]
    $raw = [IO.File]::ReadAllText($file.FullName).Replace("`r", '')
    # Se quitan los comentarios conservando los saltos de linea, para que la linea reportada sea la real.
    $code = [regex]::Replace($raw, '(?s)/\*.*?\*/', { param($m) "`n" * ($m.Value.Split("`n").Count - 1) })
    $code = [regex]::Replace($code, '(?m)(?<![:"])//.*$', '')

    # --- Capas y modulos
    if ($compositionRoot -notcontains $rel) {
        foreach ($ban in $layerBans[$project]) {
            foreach ($m in Find-All $code "(?m)^\s*(global )?using (static )?($ban[\w.]*)") {
                # DependencyInjection.cs de application registra servicios: necesita IServiceCollection.
                if ($project -eq 'SIDAPA.application' -and $m.Value -match 'Microsoft\.Extensions') { continue }
                Add-Finding 'ERROR' 'LAYER' $rel (Get-LineAt $code $m.Groups[3].Index) "$project no puede usar $($m.Groups[3].Value)."
            }
        }
    }
    if ($rel -match '/Core/') {
        foreach ($m in Find-All $code '(?m)^using (static )?(SIDAPA\.\w+\.\w+(\.\w+)*\.(CaseFile|CustomDeclaration)[\w.]*|SIDAPA\.\w+\.\w+\.(CaseFile|CustomDeclaration)[\w.]*)') {
            Add-Finding 'WARNING' 'CORE-DEP' $rel (Get-LineAt $code $m.Index) "Core no depende de otros modulos: $($m.Groups[2].Value)."
        }
    }

    # --- Ubicacion (solo archivos nuevos: lo viejo se mueve en su fase del refactor) y namespace
    if ($added -contains $rel) {
        foreach ($p in $placement) {
            if ($rel -match $p.Path -and ($rel -replace $p.Path, '') -notmatch "^$($p.Shape)") {
                Add-Finding 'ERROR' 'PLACEMENT' $rel 1 "Archivo nuevo fuera de la ruta destino: $($p.Say)"
            }
        }
    }
    $folder = (Split-Path $rel -Parent).Replace('\', '.').Replace('/', '.')
    $ns = [regex]::Match($code, '(?m)^\s*namespace\s+([\w.]+)')
    if ($ns.Success -and $ns.Groups[1].Value -ne $folder) {
        $level = if ($added -contains $rel) { 'ERROR' } else { 'WARNING' }
        Add-Finding $level 'NAMESPACE' $rel (Get-LineAt $code $ns.Groups[1].Index) "namespace $($ns.Groups[1].Value); esperado $folder"
    }

    # --- Dominio
    if ($project -eq 'SIDAPA.domain') {
        foreach ($m in Find-All $code '(?m)^\s*\[(Table|Column|Key|Required|MaxLength|StringLength|ForeignKey|NotMapped)\b') {
            Add-Finding 'ERROR' 'ENTITY-ATTR' $rel (Get-LineAt $code $m.Groups[1].Index) "[$($m.Groups[1].Value)]: el mapeo va en su IEntityTypeConfiguration."
        }
        foreach ($m in Find-All $code 'class\s+(\w+Exception)\b[^{;]*?:\s*([\w.]+)') {
            if ($m.Groups[1].Value -ne 'DomainException' -and $m.Groups[2].Value -notmatch 'Exception$') { continue }
            if ($m.Groups[1].Value -ne 'DomainException' -and $m.Groups[2].Value -in @('Exception', 'ApplicationException', 'InvalidOperationException', 'ArgumentException')) {
                Add-Finding 'ERROR' 'EXCEPTION' $rel (Get-LineAt $code $m.Index) "$($m.Groups[1].Value) debe heredar de DomainException: si no, DomainExceptionFilter no la muestra."
            }
        }
    }

    # --- Presentation: el controller solo habla con servicios
    if ($rel -match '^SIDAPA\.presentation/(Controllers|ViewComponets|ViewComponents|BackgroundServices)/') {
        foreach ($m in Find-All $code '\b(I\w+Repositor(y|io)|IUnitOfWork|SidapaDbContext|ITaxScanClient|ICloudStorageService)\b') {
            Add-Finding 'ERROR' 'THIN' $rel (Get-LineAt $code $m.Index) "$($m.Groups[1].Value) no se usa en presentation: va detras de un servicio de application."
        }
        foreach ($m in Find-All $code 'catch\s*\(\s*(DomainException|\w+NotFoundException|Invalid\w+Exception)\b') {
            if ($m.Groups[1].Value -eq 'InvalidOperationException') { continue }
            Add-Finding 'ERROR' 'CATCH' $rel (Get-LineAt $code $m.Index) "No atrapes $($m.Groups[1].Value): usa [TypeFilter(typeof(DomainExceptionFilter))]."
        }
        $posts = @(Find-All $code '\[HttpPost\b')
        $tokens = @(Find-All $code '\[(Auto)?ValidateAntiForgeryToken\b|\[AutoValidateAntiforgeryToken\b')
        if ($rel -match '/Web/' -and $posts.Count -gt $tokens.Count) {
            Add-Finding 'ERROR' 'ANTIFORGERY' $rel (Get-LineAt $code $posts[0].Index) "$($posts.Count) [HttpPost] y $($tokens.Count) [ValidateAntiForgeryToken]."
        }
    }
    foreach ($m in Find-All $code 'Roles\s*=\s*"|IsInRole\(\s*"') {
        Add-Finding 'ERROR' 'ROLE-STRING' $rel (Get-LineAt $code $m.Index) 'Rol escrito a mano: usa una Policy de Policies.cs o nameof(RolesEnum.X).'
    }

    # --- Persistencia
    if ($rel -match '/Persistence/Configurations/') {
        foreach ($pair in @(@('HasForeignKey', 'HasConstraintName'), @('HasKey', 'HasName'), @('HasIndex', 'HasDatabaseName'))) {
            $have = @(Find-All $code "\.$($pair[0])\s*[(<]"); $named = @(Find-All $code "\.$($pair[1])\s*\(")
            if ($have.Count -gt $named.Count) {
                Add-Finding 'ERROR' 'DB-NAME' $rel (Get-LineAt $code $have[0].Index) "$($have.Count) $($pair[0]) y $($named.Count) $($pair[1]): toda llave e indice lleva nombre."
            }
        }
    }
    foreach ($m in Find-All $code '(FromSqlRaw|ExecuteSqlRaw(Async)?|SqlQueryRaw)\s*(<[^>]*>)?\s*\(\s*\$@?"(([^"\\]|\\.)*)"') {
        $holes = $m.Groups[4].Value.Replace('{{', '').Replace('}}', '')
        foreach ($h in Find-All $holes '\{([^}]*)\}') {
            if ($h.Groups[1].Value -notmatch '^SidapaDbContext\.') {
                Add-Finding 'ERROR' 'RAW-SQL' $rel (Get-LineAt $code $m.Index) "{$($h.Groups[1].Value)} se concatena en SQL: pasalo como parametro ({{0}}) o usa la version Interpolated."
            }
        }
    }

    # --- Async y reloj
    foreach ($m in Find-All $code '\.GetAwaiter\(\)\.GetResult\(\)|Async\([^;{]*\)\.(Result|Wait\(\))') {
        Add-Finding 'ERROR' 'BLOCKING' $rel (Get-LineAt $code $m.Index) 'Bloquea el hilo esperando una Task: usa await.'
    }
    foreach ($m in Find-All $code '\bDateTime(Offset)?\.(Now|UtcNow|Today)\b') {
        Add-Finding 'WARNING' 'CLOCK' $rel (Get-LineAt $code $m.Index) "$($m.Value): inyecta TimeProvider para poder probarlo."
    }
    if ($rel -match '^SIDAPA\.application/Interface/') {
        foreach ($m in Find-All $code '(?m)^\s*(ValueTask|Task)(<[^;]*?>)?\s+(\w+)\s*\(([^;]*)\)\s*;') {
            if ($m.Groups[4].Value -notmatch 'CancellationToken') {
                Add-Finding 'WARNING' 'NO-CT' $rel (Get-LineAt $code $m.Groups[1].Index) "$($m.Groups[3].Value) no recibe CancellationToken."
            }
        }
    }
}

# ---------------------------------------------------------------- Migraciones
$migrations = Join-Path $rootPath 'SIDAPA.infraestructure/Migrations'
if (Test-Path -LiteralPath $migrations) {
    foreach ($m in Get-ChildItem -LiteralPath $migrations -File -Filter '*.cs' | Where-Object { $_.Name -match '^\d{14}_\w+\.cs$' }) {
        if (-not (Test-Path -LiteralPath ($m.FullName -replace '\.cs$', '.Designer.cs'))) {
            Add-Finding 'ERROR' 'MIGRATION' "SIDAPA.infraestructure/Migrations/$($m.Name)" 1 'Sin su .Designer.cs: EF no la aplica. Generala con dotnet ef.'
        }
    }
}

$shown = @($findings | Where-Object { -not $NoWarnings -or $_.Level -eq 'ERROR' })
foreach ($f in $shown | Sort-Object File, Line) {
    Write-Output ("{0,-7} {1,-11} {2}:{3} {4}" -f $f.Level, $f.Rule, $f.File, $f.Line, $f.Msg)
}
$errors = @($shown | Where-Object Level -eq 'ERROR').Count
$warnings = @($shown | Where-Object Level -eq 'WARNING').Count
Write-Output ''
Write-Output "Errores: $errors  Warnings: $warnings"
if ($errors -gt 0 -or ($Strict -and $warnings -gt 0)) { exit 1 }
exit 0
