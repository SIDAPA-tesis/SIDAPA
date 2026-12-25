---
name: sidapa-backend
description: Políticas y recetas de back-end de SIDAPA (.NET 10, Clean Architecture por módulos, EF Core + PostgreSQL). Úsala siempre que se cree o cambie C# en SIDAPA.domain, SIDAPA.application, SIDAPA.infraestructure o los controllers, workers, filtros y seguridad de SIDAPA.presentation; al agregar un caso de uso, servicio, repositorio, regla, excepción, entidad, tabla, columna, migración, catálogo del Anexo 22, permiso, estatus o cliente HTTP (incluido el del lector sidapa-reader); al arreglar un bug del servidor o un problema de concurrencia o transacción; y para revisar el back-end con el checker, aunque el usuario solo diga "agrega un campo", "guarda esto" o "que el Capturador pueda…".
---

# SIDAPA · back-end

Complementa `CLAUDE.md` (capas, nombres, errores, persistencia), que manda. Aquí está **cómo se arma** un cambio, qué
código imitar y dónde se tropieza. Pruebas: `sidapa-testing`. Vistas: `sidapa-frontend`. Flujo de la tarea: `sidapa-tarea`.
Las rutas son relativas a la raíz del repo o del worktree.

## Checker

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/sidapa-backend/check-backend.ps1 -Cambios   # lo que cambió esta rama respecto a origin/dev
powershell -NoProfile -ExecutionPolicy Bypass -File .claude/skills/sidapa-backend/check-backend.ps1            # todo; -Include '<patrón>', -NoWarnings, -Strict
```

Cada hallazgo: `NIVEL REGLA ruta:línea mensaje`. Exit 1 si hay errores.

| Regla | Nivel | Qué revisa |
|---|---|---|
| `LAYER` | error | Un `using` que cruza capas (EF en application, infraestructura en presentation fuera de `Program.cs`) |
| `PLACEMENT` | error | Archivo **nuevo** fuera de `<Tipo>/<Module>/<Submodule>/` (solo con `-Cambios`) |
| `NAMESPACE` | error si es nuevo | namespace = carpeta |
| `CORE-DEP` | warning | Core usando CaseFile o CustomDeclaration |
| `THIN` | error | Controller, ViewComponent o worker con repositorio, `IUnitOfWork`, DbContext, bucket o lector |
| `CATCH` / `EXCEPTION` | error | Controller que atrapa `DomainException` · excepción de dominio que no hereda de ella |
| `ANTIFORGERY` / `ROLE-STRING` | error | `[HttpPost]` sin `[ValidateAntiForgeryToken]` · rol escrito como texto |
| `ENTITY-ATTR` / `DB-NAME` | error | Atributos de mapeo en entidades · llave o índice sin nombre explícito |
| `RAW-SQL` / `BLOCKING` | error | Valor concatenado en SQL · `.Result`, `.Wait()` |
| `MIGRATION` | error | Migración sin su `.Designer.cs` |
| `CLOCK` / `NO-CT` | warning | Reloj del sistema en vez de `TimeProvider` · método async de una interfaz sin `CancellationToken` |

No mide si una regla de negocio está en la capa correcta, si falta un candado o si una consulta filtra por cliente: eso
se revisa a mano con las secciones de abajo.

## Dónde va cada cosa

| Lo que escribes | Va en | Imita |
|---|---|---|
| Una decisión de negocio ("no se confirma si falta…") | `domain/Rules/<Module>/XRule.cs`, estática y pura | `InvoiceConfirmationRule` |
| El error que ve el usuario | `domain/Exceptions/<Module>/`, una clase por error, mensaje en español | `InvoiceIncompleteException` |
| El orden de los pasos: leer, validar, guardar, avisar | `application/Services/<Module>/<Submodule>/` | `InvoiceEditingService`, `DocumentRequestService` |
| Una consulta o un UPDATE | `infraestructure/Repositories/<Module>/<Submodule>/` | `DocumentRequestRepository` |
| Tabla y columnas | `Persistence/Configurations/<Module>/{Catalogs,Operative}/` | `InvoiceChangeConfiguration` |
| Llamar a otro sistema | interfaz en application, cliente en infraestructura | `TaxScanClient` |
| Quién entra y a dónde regresa | `presentation/Controllers/Web/<Module>/<Submodule>/` | `SolicitudesController` |
| Algo periódico | `presentation/BackgroundServices/…`, llama a un servicio | `InvoiceReadingWorker` |

Módulos: **Core** (no depende de nadie), **CaseFile** (referencia, expediente, documentos), **CustomDeclaration**
(catálogos, facturas, pedimento). Los submódulos vigentes están en `docs/refactor-arquitectura-modular.md`; si nada
encaja, pregunta. Los archivos viejos siguen en rutas planas (`Services/Core/ArrivalNoticeService.cs`): no los muevas en
una tarea de negocio, solo pon los nuevos en su destino.

Antes de crear un servicio o repositorio busca si el submódulo ya tiene uno que hable de lo mismo. Agregar un método a
`IInvoiceRepository` es mejor que un segundo repositorio de facturas. Una tabla nueva con vida propia sí lleva el suyo
(`InvoiceChangeRepository`).

Una entidad de CaseFile o CustomDeclaration apunta a `ReferenciaEntity`, pero no le agregues la colección de regreso:
`ReferenciaEntity` está en Core y pasaría a depender de tu módulo.

## Receta: un caso de uso, de adentro hacia afuera

1. **Regla y excepción** en domain. Si se puede escribir sin base de datos ni reloj, es una regla y no va en el servicio.
2. **DTO** (`record`) e **interfaz** en application, con `CancellationToken ct = default` al final.
3. **Servicio**: constructor primario. Primero lo que no toca la BD, luego lo demás dentro de la transacción.
4. **Repositorio** y, si cambia el esquema, configuración + migración (**`references/ef-core.md`**).
5. **Registro**: servicios en `AddApplication()`, repositorios y clientes en `AddInfraestructure()`, con el comentario de
   la clave como sus vecinos (sin clave, uno que diga para qué es). Olvidarlo compila, y mientras no haya controller ninguna
   prueba lo nota: truena al abrir la pantalla.
6. **Controller**: política, antiforgery, `DomainExceptionFilter`, llamar al servicio, redirigir.
7. **Pruebas** en la capa de cada pieza, y el doc de `docs/` si cambia algo que el equipo consulta (permisos, estatus). Los
   archivos nuevos se anotan en una línea de la Bitácora de `docs/refactor-arquitectura-modular.md`.

Si pidieron solo el back y la vista va a necesitar un dato que hoy no recibe, agrégalo al DTO y dilo; no toques la vista.

El detalle con código de los pasos 1, 3 y 6 y los casos especiales (candados, archivos, avisos, estatus, lector, worker):
**`references/recetas.md`**. Léelo cuando el cambio escriba en la base, mueva un estatus o llame a otro sistema.

## Lo que más se rompe

- **De quién es el dato.** El cliente y el usuario salen de los claims (`client_id`, `sub`), nunca del formulario ni de la
  URL. Toda consulta del portal del Cliente filtra por `ClientId` **en el mismo `Where`**, y lo ajeno responde igual que
  lo inexistente.
- **Dos usuarios a la vez.** Leer y luego guardar pierde cambios. El estado esperado va en el `Where` del
  `ExecuteUpdateAsync` y se regresa `bool`, o se toma `LockStatusAsync` dentro de `IUnitOfWork` antes de leer. Si lo que se pisa
  es una decisión tomada viendo la pantalla, el valor esperado **viaja en el formulario**: leído de la base en el POST, el
  segundo pisa al primero en cuanto este confirma.
- **Efectos fuera de la base.** El correo y el aviso salen **después** del commit, con `CancellationToken.None`: si el usuario
  cierra la página justo entonces, el cambio ya quedó y alguien se quedaría sin enterarse. El archivo del bucket se sube antes y se
  borra si la transacción falla.
- **Fechas.** Las columnas son `timestamp without time zone`: se guarda UTC con `DateTimeKind.Unspecified`, tomado de
  `TimeProvider`. Npgsql rechaza un `DateTime` con `Kind = Utc` en esas columnas.
- **Estatus.** Todo cambio pasa por `ReferenciaStatusFlow.EnsureCanChange` + `ChangeStatusAsync`, que escribe la bitácora.
  Asignar `StatusId` a mano deja la referencia sin historia.
- **Claves del Anexo 22.** Se guardan tal cual, como texto, y se validan contra el catálogo **vigente**. Un dato que el
  lector no encontró es `null` más un aviso; nunca un valor supuesto.
- **Permisos.** El menú solo esconde. Una pantalla nueva necesita `[Authorize(Policy = Policies.X)]`; sin atributo entra
  cualquiera con sesión, incluido el Cliente. Agrégala a `docs/permisos-por-rol.md` y a las pruebas de rutas. Si algo **nunca**
  debe llegarle a un rol, o todavía no hay controller, compruébalo también en el servicio: lee el rol del usuario en la base y
  deja que una regla de dominio lance.
- **`DomainExceptionFilter` repinta la vista con el modelo que recibió la acción.** Las listas que no viajan en el POST
  (opciones de un select) hay que llenarlas antes de llamar al servicio, o la vista de error sale sin ellas.
- **Secretos y datos.** Nada de datos reales de clientes en pruebas, seeds o docs; ni contraseñas o tokens en logs.

## Comentarios

Solo lo que el código no dice: la fuente de una regla, un invariante, por qué hay un candado. El repo comenta en español
y en una o dos líneas. No agregues `<summary>` que repita la firma.

## Antes de terminar

```bash
dotnet build SIDAPA.sln                      # sin warnings nuevos: dev trae 39 (xUnit1051, NU1902, NU1903)
dotnet test --solution SIDAPA.sln            # Docker encendido; si no, los de repositorio se omiten y hay que decirlo
```

Más `check-backend.ps1 -Cambios` en exit 0 y, si tocaste persistencia, `has-pending-model-changes` en "No changes".

## Deuda conocida (2026-12-25)

El checker completo da **0 errores y 22 warnings**, todos anteriores: `CORE-DEP` (12) y `NAMESPACE` (2) se resuelven en las
fases 1–2 del refactor; `CLOCK` (7) y `NO-CT` (1) cuando se toque esa clase. `DeleteFileQuietlyAsync` no recibe token a
propósito: es la compensación y debe correr aunque se cancele la petición. Con `-Cambios` aparecen si editas uno de esos
archivos: no te obligan a arreglarlos, pero no agregues más.
