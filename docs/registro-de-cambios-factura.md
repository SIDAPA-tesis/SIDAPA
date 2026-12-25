# Registro de cambios de facturas (SCRUM-79 · HU-07-T04)

Cuando el Capturador corrige un dato de una factura leída, queda registro de **quién**, **cuándo** y el valor
**antes y después**. Se guarda en `ope_cambio_factura`, una fila por dato que cambió.

```csharp
// Así lo usa InvoiceEditingService (SCRUM-78 y SCRUM-80, ver correccion-de-facturas.md). Inyectar IInvoiceChangeService e IUnitOfWork:
await using var tx = await unitOfWork.BeginTransactionAsync(ct);
var before = /* copia del renglón como estaba */;
// … aplicar los cambios al renglón y guardarlo …
await invoiceChanges.RecordLineEditAsync(before, after, userId, ct);
await tx.CommitAsync(ct);
```

| Método | Para qué |
|---|---|
| `RecordLineEditAsync` | Datos del renglón: numero_parte, descripcion, cantidad, clave_unidad, precio_unitario, importe, clave_pais_origen, peso |
| `RecordHeaderEditAsync` | Datos generales: numero_factura, fecha_factura, clave_moneda, incoterm, valor_moneda |
| `GetHistoryAsync` | Historial de la factura, el más reciente primero, con el nombre de quien hizo cada cambio |

- Solo se guarda lo que cambió; si no cambió nada, no se guarda ninguna fila (el método regresa 0).
- Los números se comparan como número: 125.50 → 125.500 no es cambio. Se guardan sin ceros de más (`125.5`).
- Las fechas se guardan como `AAAA-MM-DD`; los textos de más de 300 caracteres se recortan.
- Todos los datos de una misma corrección llevan la misma fecha (UTC), así se leen como un solo cambio.
- `campo` es el nombre de la columna en la BD, para ubicar el dato sin ambigüedad.
- Si se borra un renglón, su historial se conserva ligado solo a la factura (`id_renglon` queda vacío).
- Llámalo dentro de la misma transacción que guarda la corrección: si una de las dos falla, no se guarda ninguna.
