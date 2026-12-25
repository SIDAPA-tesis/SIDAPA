# Recetas de back-end

1. [Regla y excepción](#1-regla-y-excepción)
2. [Servicio que escribe](#2-servicio-que-escribe)
3. [Concurrencia: cuál candado](#3-concurrencia-cuál-candado)
4. [Archivos y avisos](#4-archivos-y-avisos)
5. [Cambio de estatus](#5-cambio-de-estatus)
6. [Controller](#6-controller)
7. [Cliente del lector](#7-cliente-del-lector)
8. [Worker](#8-worker)
9. [Módulo o pantalla con permiso nuevo](#9-módulo-o-pantalla-con-permiso-nuevo)

Los ejemplos están recortados del repo. Abre el archivo citado antes de imitarlo: puede haber cambiado.

## 1. Regla y excepción

```csharp
// domain/Rules/CustomDeclaration/InvoiceConfirmationRule.cs
public static void EnsureCanConfirm(InvoiceEntity invoice)
{
    if (invoice.Lines.Count == 0)
        throw new InvoiceIncompleteException("la factura no tiene renglones");
}

// domain/Exceptions/CustomDeclaration/InvoiceIncompleteException.cs
public class InvoiceIncompleteException(string reason) : DomainException($"No se puede confirmar: {reason}.");
```

`EnsureX` lanza; `CanX`, `ShouldX` y `NextX` contestan sin lanzar (la pantalla las usa para mostrar u ocultar un botón).
Así pantalla y servidor comparten la misma regla. El mensaje lo lee el usuario: dice qué pasó y qué puede hacer. Los topes
(500 caracteres, 20 MB) son constantes públicas de la regla y la configuración EF las reutiliza en `HasMaxLength`.

## 2. Servicio que escribe

```csharp
public async Task<ReferenciaStatusEnum?> ConfirmAsync(InvoiceKey key, int userId, CancellationToken ct = default)
{
    await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
    var invoice = await LockForEditAsync(key, ct);          // candado antes de leer
    InvoiceConfirmationRule.EnsureCanConfirm(invoice);      // la regla decide

    invoice.IsConfirmed = true;
    await invoices.SaveChangesAsync(ct);
    var status = await invoiceStatus.AdvanceAsync(invoice.ReferenciaId, userId, ct);

    await transaction.CommitAsync(ct);                      // sin commit, el using hace rollback
    return status;
}
```

- Lo que se rechaza sin base de datos (texto vacío, cantidad negativa) va antes de abrir la transacción.
- `IUnitOfWork` solo cuando hay más de una escritura, o una lectura que debe seguir siendo cierta al guardar.
- Los repositorios comparten el `DbContext` de la petición: todos escriben dentro de la transacción abierta.
- El reloj: `private DateTime UtcNow() => DateTime.SpecifyKind(clock.GetUtcNow().UtcDateTime, DateTimeKind.Unspecified);`

## 3. Concurrencia: cuál candado

| Situación | Qué usar |
|---|---|
| Un solo UPDATE que depende del estado actual | Condición en el `Where` de `ExecuteUpdateAsync`, regresa `updated == 1` |
| Dos personas deciden viendo la misma pantalla (reasignar, aprobar) | Lo mismo, pero el valor esperado es el que **vio** el usuario: va oculto en el formulario |
| Varias lecturas y escrituras sobre la misma referencia | `referencias.LockStatusAsync` (`SELECT … FOR UPDATE`) dentro de `IUnitOfWork`, **antes** de leer |
| Un número consecutivo | Secuencia de PostgreSQL (`NextNumberAsync`), nunca `MAX + 1` |
| Que no exista dos veces | Índice único en la BD, además de la validación |

```csharp
public async Task<bool> MarkAttendedAsync(int requestId, int documentId, DateTime attendedAt, CancellationToken ct = default) =>
    await context.DocumentRequests
        .Where(x => x.Id == requestId && x.AttendedAt == null)      // de dos envíos simultáneos solo uno la cierra
        .ExecuteUpdateAsync(s => s
            .SetProperty(x => x.ResponseDocumentId, documentId)
            .SetProperty(x => x.AttendedAt, attendedAt), ct) == 1;
```

El servicio traduce `false` a la excepción que corresponda. Para comprobar la prueba de concurrencia, quita la condición del
`Where` y mira que falle.
 `ExecuteUpdateAsync` no pasa por el change tracker: una
entidad ya cargada queda desactualizada.

## 4. Archivos y avisos

```csharp
var stored = await documentService.StoreFileAsync(upload, ct);      // 1. bucket, fuera de la transacción
try
{
    await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
    // 2. filas + estatus
    await transaction.CommitAsync(ct);
}
catch
{
    await documentService.DeleteFileQuietlyAsync(stored.BucketPath); // la BD ya se deshizo; falta el archivo
    throw;
}
await notifications.NotifyUserAsync(userId, message, referenciaId, ct: CancellationToken.None);   // 3. ya guardado: no se cancela
```

`INotificationService` ya absorbe el fallo del correo: no lo envuelvas en otro try. El tipo de documento y la referencia
salen de lo guardado, no de lo que mandó el formulario.

## 5. Cambio de estatus

1. ¿La transición está en `ReferenciaStatusFlow`? Si no, es una decisión del equipo: pregunta, y actualiza también
   `docs/estatus-y-definicion-de-terminado.md` (tabla y diagrama).
2. `ReferenciaStatusFlow.EnsureCanChange(from, to)` y luego `ChangeStatusAsync(id, from, to, userId, comment, now, ct)`.
3. Si regresa `false`, alguien la movió antes: no avises ni sigas como si hubieras sido tú.
4. Para estatus de facturas usa `InvoiceStatusService.AdvanceAsync`, que ya sabe cuándo avanzar y no hace nada si no toca.

La bitácora exige un usuario: un cambio automático queda a nombre del Capturador de la referencia.

## 6. Controller

```csharp
[HttpPost]
[Authorize(Policy = Policies.Capture)]
[ValidateAntiForgeryToken]
[TypeFilter(typeof(DomainExceptionFilter))]
public async Task<IActionResult> Editar(EditarXViewModel model, CancellationToken ct)
{
    if (UserId is not { } userId)
        return Forbid();

    model.Completar(await servicio.GetOptionsAsync(ct));   // antes de lo que pueda lanzar: el filtro repinta con este modelo
    if (!ModelState.IsValid)
        return View(model);

    await servicio.UpdateAsync(model.ToDto(), userId, ct);
    return RedirectToAction(nameof(Detalle), new { id = model.Id });   // POST → redirect → GET
}
```

- El filtro busca una vista con el nombre de la acción. Si la acción repinta otra:
  `[TypeFilter(typeof(DomainExceptionFilter), Arguments = new object[] { "Detalle" })]`.
- Subidas: `[RequestSizeLimit]` + `[RequestFormLimits]` a partir de `DocumentFileRule.maxSizeInBytes`. ASP.NET cierra el stream.
- Mensaje de éxito en `TempData`, para que sobreviva al redirect.
- Una API responde 401/403 sin redirigir solo si su ruta empieza con `/api`.

## 7. Cliente del lector

- Un método nuevo va en `ITaxScanClient`, con DTOs en `DTOs/TaxScan/` y propiedades **nullable**.
- `JsonNamingPolicy.SnakeCaseLower` traduce los nombres; un campo que no coincide llega `null` **sin error**. Cada campo
  nuevo se prueba en `TaxScanClientTests` con el JSON literal del lector.
- 415 y 422 son culpa del archivo: su `detail` (español) se le muestra al usuario. Conexión, timeout y 5xx son "el lector
  no está disponible". Son excepciones distintas porque el usuario hace algo distinto.
- El timeout de `HttpClient` llega como `OperationCanceledException`: distínguelo con `!ct.IsCancellationRequested`.
- Las claves se validan con `FilterActiveCodesAsync` antes de guardar: una inactiva se guarda `null` con su aviso, o la FK truena.

El JSON se cambia en los dos repos: `sidapa-tarea`, `references/reparto-entre-repos.md`.

## 8. Worker

- Vive en presentation, pero solo abre un scope y llama a un servicio: la lógica se prueba en application.
- Un `CreateAsyncScope()` **por elemento**: un `DbContext` que falló no contamina a los demás.
- Una excepción sin atrapar en un `BackgroundService` tumba la aplicación entera. Atrapa por elemento, registra con
  `LogError(error, "…{DocumentId}…", id)` y deja pasar la cancelación (`when error is not OperationCanceledException`).
- Reintento con espera. `PeriodicTimer(intervalo, clock)` para que las pruebas controlen el tiempo.
- El trabajo debe poder repetirse sin duplicar: la consulta de pendientes excluye lo ya hecho.

## 9. Módulo o pantalla con permiso nuevo

`ModuleEnum` → roles en `PermisosService` → `ModuloCatalogo` (texto y liga) → `[Authorize(Policy = …)]` en el controller →
matriz de `docs/permisos-por-rol.md` → pruebas en `test/SIDAPA.presentation.test/Security/`. Una política nueva va en
`Policies.cs` + `AuthorizationSetup.cs`; antes de crearla, comprueba que ninguna de las cinco sirva.
