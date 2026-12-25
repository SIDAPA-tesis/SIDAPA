# EF Core y migraciones

1. [La herramienta](#la-herramienta)
2. [Cambiar el esquema](#cambiar-el-esquema)
3. [Configuración](#configuración)
4. [Consultas](#consultas)
5. [Migraciones en ramas paralelas](#migraciones-en-ramas-paralelas)
6. [Probar a mano sin tocar la base compartida](#probar-a-mano-sin-tocar-la-base-compartida)

## La herramienta

`dotnet-ef` no viene instalado en la máquina de desarrollo. Se instala en una carpeta temporal, sin tocar el equipo ni el repo:

```bash
EF="$TEMP/sidapa-tools"; [ -x "$EF/dotnet-ef.exe" ] || dotnet tool install dotnet-ef --version 10.0.12 --tool-path "$EF"
P="--project SIDAPA.infraestructure --startup-project SIDAPA.presentation"
"$EF/dotnet-ef" migrations add AddInvoiceLineWeight $P
"$EF/dotnet-ef" migrations has-pending-model-changes $P
```

La versión es la de EF Core del repo. `SidapaDbContextFactory` lee la cadena de conexión de user-secrets; si falta, dale
una cualquiera con `ConnectionStrings__DefaultConnection`: `migrations add` no se conecta a la base.

## Cambiar el esquema

1. Entidad (propiedad en inglés, sin atributos) y configuración (columna en español, snake_case). Una entidad nueva lleva
   también su `DbSet` en `SidapaDbContext`.
2. `migrations add <VerboYQué>` en inglés: `AddInvoiceLayout`, `SeedInvoiceCatalogs`.
3. **Lee `Up()` completo.** Debe traer solo lo tuyo. Señales de problema:
   - Operaciones de otra tabla: el snapshot venía desfasado. Averigua por qué antes de seguir.
   - `DropColumn` + `AddColumn` donde renombraste: borra los datos. Cámbialo por `RenameColumn`.
   - Columna obligatoria nueva sobre filas existentes: necesita un valor por defecto que tenga sentido, o nace nullable.
   - `UpdateData` masivo en un catálogo: cambió algo del `HasData` que no querías.
4. `has-pending-model-changes` dice "No changes". Si no, la app no arranca (`PendingModelChangesWarning`).
5. Una prueba de repositorio que guarde y relea el dato: `PostgresFixture` aplica las migraciones reales.

Una migración que ya está en `dev` no se edita ni se borra: se corrige con otra. Nunca escribas una a mano.

## Configuración

- Una por entidad, en `Configurations/<Module>/{Catalogs|Operative}/`. `ApplyConfigurationsFromAssembly` la encuentra sola.
- Todo lleva nombre: `HasName("pk_…")`, `HasConstraintName("fk_<tabla>_<columna>")`, `HasDatabaseName("ix_<tabla>_n")`, únicos `uq_<tabla>_n`.
- Llave de `ope_`: `UseIdentityAlwaysColumn()`. Llave `smallint` de catálogo: `ValueGeneratedNever()`.
- Fechas: `HasColumnType("timestamp without time zone")`. Dinero y cantidades: `HasPrecision`, nunca `double`.
- `HasMaxLength` reutiliza la constante de la regla de dominio, para que ambos topes no se separen.
- `OnDelete` siempre explícito: `Restrict` hacia catálogos y usuarios; `Cascade` solo de un padre a lo que no existe sin él.
  Hacia `ope_referencia`, piensa en `ArrivalNoticeService`: si el envío falla borra la referencia recién creada, y un `Restrict`
  sobre algo que ya se escribió ahí impide deshacerla.
- El índice que EF crea solo para una FK (`IX_<tabla>_<columna>`) se deja así; se nombran los que declaras tú.
- `HasData` con valores fijos. `DateTime.UtcNow` o `Guid.NewGuid()` ahí generan una migración nueva cada vez.

## Consultas

- Solo lectura: `AsNoTracking()` y `Select` al DTO dentro de la consulta; no cargues la entidad para luego mapear.
- Los filtros de permiso (`ClientId`) van en el `Where`, no en un `if` posterior.
- Listas con orden total (`OrderBy(fecha).ThenBy(Id)`); sin él, PostgreSQL puede cambiar el orden entre llamadas.
- Un `foreach` con una consulta adentro es N+1: trae los ids en una sola con `Contains`.
- `DbContext` no admite operaciones en paralelo: nada de `Task.WhenAll` sobre repositorios.
- SQL a mano solo para lo que LINQ no puede (`FOR UPDATE`, `nextval`), con parámetros `{0}`.

## Migraciones en ramas paralelas

`SidapaDbContextModelSnapshot.cs` es un solo archivo para todo el modelo. Si `dev` recibió otra migración mientras tenías
la tuya, no basta con que git no marque conflicto: tu `.Designer.cs` describe un modelo sin los cambios de la otra. La
segunda rama en llegar regenera la suya:

```bash
git merge origin/dev                                              # puede haber conflicto en el snapshot
git checkout origin/dev -- SIDAPA.infraestructure/Migrations      # snapshot y migraciones de dev, tal cual
git rm -f SIDAPA.infraestructure/Migrations/<fecha>_<TuMigracion>.cs SIDAPA.infraestructure/Migrations/<fecha>_<TuMigracion>.Designer.cs
# resuelve el resto de los conflictos (SidapaDbContext.cs: van los DbSet de las dos ramas) y compila
"$EF/dotnet-ef" migrations add <TuMigracion> $P                   # nueva fecha, posterior a la de dev
"$EF/dotnet-ef" migrations has-pending-model-changes $P
```

Si tu migración tenía código agregado a mano (un `Sql(...)`), cópialo antes de borrarla. `Up()` debe quedar igual que
antes; si trae algo de la otra rama, el merge del modelo quedó mal.

## Probar a mano sin tocar la base compartida

Todos los worktrees usan los mismos user-secrets, así que `database update` desde una rama deja la base local con
migraciones que las otras ramas no conocen. Primero intenta comprobarlo con una prueba (Testcontainers levanta su propia
base). Si de verdad hay que abrir la pantalla, usa una base temporal de la tarea:

```bash
docker run -d --rm --name sidapa-scrum84-db -e POSTGRES_USER=t -e POSTGRES_PASSWORD=t -e POSTGRES_DB=sidapa -p 127.0.0.1:15484:5432 postgres:16-alpine
export ConnectionStrings__DefaultConnection="Host=127.0.0.1;Port=15484;Database=sidapa;Username=t;Password=t" Database__MigrateOnStartup=true
export ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:5184
dotnet run --project SIDAPA.presentation --no-launch-profile
docker rm -f sidapa-scrum84-db      # al terminar, junto con el proceso de la app
```

Detén solo lo que tú iniciaste: puede haber contenedores y procesos de otras sesiones.
