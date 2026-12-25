# Carga de facturas desde el layout de Excel (HU-08 · SCRUM-82 a SCRUM-85)

El Capturador sube a la referencia el layout de la agencia (hojas **Facturas**, **Datos**, **Identificadores**, **Permisos** y
**Series**) y SIDAPA crea todas sus facturas con sus renglones. Lo que no se puede cargar queda en una lista con el motivo.

SCRUM-82 es la parte de backend; SCRUM-83, las pantallas para subir el archivo y ver el resultado; SCRUM-84, la unión de
identificadores, permisos y series con su renglón; SCRUM-85, la plantilla vacía para el cliente.

## Pantallas (`CargaFacturasController`)

| Pantalla | Quién | Qué muestra |
|---|---|---|
| Expediente, botón **Cargar layout de facturas** | Capturador y Administrador | Solo mientras las facturas no estén confirmadas |
| `/CargaFacturas/Subir/{referencia}` | Capturador y Administrador | Formulario; si el archivo se rechaza, el motivo |
| `/CargaFacturas/Resultado/{documento}` | Todo el personal | Facturas creadas, cuántos identificadores, permisos y series se unieron, y filas no cargadas: hoja, fila de Excel, factura, LN y motivo |
| `/Facturas/Documento/{documento}?facturaId={factura}` | Todo el personal | Cada renglón con sus identificadores, permisos y series |

El resultado se puede volver a abrir después, desde la factura (**Ver el resultado de la carga**).

**Corregir filas no cargadas.** A una factura ya cargada no se le agregan renglones al volver a subir el archivo. Para reemplazar
todas, se marca el documento como *Con error* en el expediente (solo mientras esté en revisión) y se sube el archivo corregido.
Lo que ya se había corregido a mano en las facturas anteriores no se copia a las nuevas.

## Plantilla vacía para el cliente (SCRUM-85)

`SIDAPA.presentation/wwwroot/plantillas/plantilla-layout-facturas.xlsx`. El Cliente la descarga en **Nuevo aviso de arribo** y el
Capturador en **Cargar layout de facturas**, para mandársela. Las dos pantallas usan `Views/Shared/_PlantillaLayout.cshtml`.

- Trae las cinco hojas del layout con solo sus encabezados. Los obligatorios van en azul oscuro. No lleva filas de ejemplo: se
  cargarían como datos del cliente. Los ejemplos están en la hoja *Descripcion*, que el lector no lee.
- La hoja *Descripcion* dice qué va en cada columna y qué hace SIDAPA si queda vacía. No copia el texto del layout de la agencia,
  que promete tomar datos de un Catálogo de Partes que todavía no existe.
- Factura, fracción y fecha tienen formato de texto, para que Excel no quite ceros a la izquierda ni cambie el orden de la fecha.
- **El Excel que adjunta el Cliente no se carga solo.** Llega al expediente como un documento más; el Capturador lo descarga y lo
  sube en **Cargar layout de facturas**.

Para cambiarla se edita en Excel y se reemplaza el archivo. Los nombres de hojas y columnas son los de `COLUMNS_BY_SHEET` en
`app/readers/layout_reader.py` del lector; `PlantillaLayoutTests` falla si la plantilla deja de coincidir con esa lista, pero la
copia: si cambia en el lector, hay que cambiarla también en la prueba.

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

## Unión por factura y LN (SCRUM-84)

El LN empieza de nuevo en cada factura, así que solo no identifica a un renglón: la llave es **número de factura + LN**.

1. `sidapa-reader` busca, para cada fila de Identificadores, Permisos y Series, el renglón de la hoja Datos con la misma
   factura y el mismo LN, y la manda **dentro** de ese renglón. SIDAPA no vuelve a unir nada.
2. Se guarda en `ope_identificador_renglon`, `ope_permiso_renglon` u `ope_serie_renglon`, ligada por `id_renglon`. Un renglón
   puede tener varias de cada una.
3. El índice único `uq_ope_renglon_factura_1` (`id_factura`, `numero_renglon`) impide que una factura tenga dos renglones con
   el mismo LN. Los renglones de XML y PDF no traen LN y no chocan entre sí.

En la pantalla, el número del renglón es su posición. Si el LN es otro, porque el layout tiene huecos, se muestra debajo («LN 10»).

En el archivo de los anexos no hay nada que unir: la hoja Identificadores viene vacía, y Permisos (3 filas) y Series (2) solo
traen ejemplos de FACTURA-2022 y FACTURA-2023, que no están en la hoja Facturas. Esas 5 filas salen en la lista de no cargadas.

## Reglas

| Caso | Qué pasa |
|---|---|
| Fila sin número de factura o sin LN | No se carga; va a la lista con su motivo |
| Renglón de una factura que no está en la hoja Facturas | No se carga; va a la lista |
| Identificador, permiso o serie de un renglón que no existe | No se carga; va a la lista |
| LN repetido en la misma factura | Se carga el primero; los demás van a la lista |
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

## Base de datos (migraciones `AddInvoiceLayout` y `AddUniqueLayoutLineNumber`)

- `ope_factura`: fletes, seguros, embalajes, otros incrementables, método de valoración y país de facturación.
- `ope_renglon_factura`: LN, descripción en español, fracción (8), NICO (2) y si aplica TLC.
- Nuevas: `ope_identificador_renglon`, `ope_permiso_renglon`, `ope_serie_renglon` y `ope_fila_no_cargada`.
- Único `uq_ope_renglon_factura_1`: un LN por factura.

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
