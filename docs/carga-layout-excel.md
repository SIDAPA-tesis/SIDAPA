# Carga de facturas desde el layout de Excel (HU-08 · SCRUM-82, SCRUM-83)

El Capturador sube a la referencia el layout de la agencia (hojas **Facturas**, **Datos**, **Identificadores**, **Permisos** y
**Series**) y SIDAPA crea todas sus facturas con sus renglones. Lo que no se puede cargar queda en una lista con el motivo.

SCRUM-82 es la parte de backend; SCRUM-83, las pantallas para subir el archivo y ver el resultado.

## Pantallas (`CargaFacturasController`)

| Pantalla | Quién | Qué muestra |
|---|---|---|
| Expediente, botón **Cargar layout de facturas** | Capturador y Administrador | Solo mientras las facturas no estén confirmadas |
| `/CargaFacturas/Subir/{referencia}` | Capturador y Administrador | Formulario; si el archivo se rechaza, el motivo |
| `/CargaFacturas/Resultado/{documento}` | Todo el personal | Facturas creadas y filas no cargadas: hoja, fila de Excel, factura, LN y motivo |

El resultado se puede volver a abrir después, desde la factura (**Ver el resultado de la carga**).

**Corregir filas no cargadas.** A una factura ya cargada no se le agregan renglones al volver a subir el archivo. Para reemplazar
todas, se marca el documento como *Con error* en el expediente (solo mientras esté en revisión) y se sube el archivo corregido.
Lo que ya se había corregido a mano en las facturas anteriores no se copia a las nuevas.

## Cómo funciona

1. `IInvoiceLayoutService.LoadAsync` revisa que sea Excel (`.xlsx` o `.xls`) y que la referencia todavía no tenga sus facturas
   confirmadas.
2. Lo manda a `sidapa-reader` (`POST /layouts/read`). Un archivo que no se puede leer no entra al expediente.
3. Valida las claves contra los catálogos del Anexo 22, sube el archivo al bucket y guarda, en **una sola transacción**, el
   documento, las facturas, sus renglones y las filas no cargadas. Si algo falla, no queda nada guardado y se borra el archivo.
4. Las facturas quedan sin confirmar. Cada una se revisa en `/Facturas/Documento/{documento}?facturaId={factura}`; sin
   `facturaId` se abre la primera. La referencia avanza a FACTURA_CONFIRMADA cuando **todas** están confirmadas.

```csharp
Task<InvoiceLayoutLoadDto> LoadAsync(LoadInvoiceLayoutDto upload, CancellationToken ct);   // facturas + filas no cargadas
Task<InvoiceLayoutLoadDto?> GetByDocumentAsync(int documentId, CancellationToken ct);      // el mismo resultado, después
```

## Reglas

| Caso | Qué pasa |
|---|---|
| Fila sin número de factura o sin LN | No se carga; va a la lista con su motivo |
| Renglón de una factura que no está en la hoja Facturas | No se carga; va a la lista |
| Identificador, permiso o serie de un renglón que no existe | No se carga; va a la lista |
| Factura que ya estaba en la referencia | No se vuelve a cargar; va a la lista. Si son todas, se rechaza el archivo |
| Celda vacía de moneda, incoterm o país de facturación | Se toma USD, DAP o USA y se avisa |
| Celda vacía de fecha o total | Se toma la fecha de carga o la suma de los renglones y se avisa |
| Dato ilegible o clave fuera de catálogo | Se guarda vacío y se avisa; no toma el valor por omisión |
| Los renglones no suman el total | Se carga y se avisa la diferencia |

Los valores por omisión son los de la hoja *Descripcion* del propio layout.

| Error | Excepción |
|---|---|
| No es Excel | `InvoiceLayoutNotExcelException` |
| Dañado, con contraseña o sin una hoja o columna obligatoria | `InvoiceLayoutUnreadableException` (motivo del lector) |
| El lector no responde | `InvoiceReaderUnavailableException` |
| Sin facturas / todas ya cargadas | `InvoiceLayoutEmptyException` / `InvoiceLayoutAlreadyLoadedException` |
| Facturas de la referencia ya confirmadas | `ReferenciaNotOpenToInvoicesException` |

## Base de datos (migración `AddInvoiceLayout`)

- `ope_factura`: fletes, seguros, embalajes, otros incrementables, método de valoración y país de facturación.
- `ope_renglon_factura`: LN, descripción en español, fracción (8), NICO (2) y si aplica TLC.
- Nuevas: `ope_identificador_renglon`, `ope_permiso_renglon`, `ope_serie_renglon` y `ope_fila_no_cargada`.

## Pendientes conocidos

- `cat_pais` solo tiene MEX, USA y FRA. En el archivo de los anexos, 161 de los 410 renglones quedan sin país de origen, con aviso,
  hasta que se cargue el Apéndice 4 completo.
- La hoja *Descripcion* dice que los datos vacíos de un renglón se toman del Catálogo de Partes. Ese catálogo no existe todavía:
  se quedan vacíos.
- Las claves de identificador, permiso y método de valoración se guardan como vienen, sin validar contra su apéndice.

## Pruebas

La aceptación con el archivo real no corre sola, porque trae datos de un cliente y no está en el repo:

```bash
SIDAPA_READER_URL=http://localhost:8000 SIDAPA_LAYOUT_FILE="<copia del layout>" \
  dotnet test --project test/SIDAPA.infraestructure.test --filter-method "*ArchivoYLectorReales*"
```
