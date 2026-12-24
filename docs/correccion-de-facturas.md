# Corrección y confirmación de facturas (SCRUM-78 · HU-07)

En `/Facturas/Documento/{id}` el Capturador (o el Administrador) corrige los renglones que leyó el sistema y confirma la
factura. El Glosador la ve sin poder editarla.

## Corregir un renglón

**Editar** abre el formulario debajo del renglón, con la factura original a la vista.

| Campo | Obligatorio | Acepta |
|---|---|---|
| Cantidad | Sí | Mayor a 0, hasta 3 decimales |
| Unidad de medida | Sí | Clave vigente del Apéndice 7 |
| Precio unitario | Sí | 0 o más, hasta 5 decimales |
| Descripción | No | Hasta 300 caracteres |
| País de origen | No | Clave vigente del Apéndice 4 |
| Peso (kg) | No | Mayor a 0, hasta 3 decimales. El lector no lo manda |

Al guardar, en una sola transacción:

- **Importe** = cantidad × precio unitario, a 2 decimales. Solo se recalcula si cambió la cantidad o el precio, si no había
  importe o si se leyó con baja seguridad: corregir la descripción no mueve un importe bien leído.
- La **suma de los renglones** y la **diferencia** se recalculan, y el aviso «Los renglones suman…» se actualiza o se quita.
- El **total de la factura** no cambia: es el impreso en el documento y sirve para detectar errores de lectura.
- Cada dato que cambió queda en `ope_cambio_factura` (ver `registro-de-cambios-factura.md`) y deja de verse en amarillo.

## Confirmar la factura

- Requiere al menos un renglón, y cantidad, unidad y precio unitario en todos. Si falta algo, la pantalla dice cuál y en
  qué renglón, con una liga para completarlo.
- Una factura confirmada ya no se puede corregir.
- Los datos generales vacíos **no** bloquean, porque todavía no se pueden corregir en pantalla. Un CFDI en pesos queda sin
  moneda (`MXN` contra `MXP`) y no tendría salida.

## Estatus de la referencia

| Cambio | Cuándo |
|---|---|
| Expediente completo → Factura leída | Todas sus facturas están leídas. Lo revisa `InvoiceReadingWorker` cada 10 s |
| Factura leída → Factura confirmada | Todas sus facturas están confirmadas |

- Las facturas marcadas con error o como faltantes no cuentan.
- Se puede confirmar antes de que el expediente esté completo; al completarse, la referencia pasa por los dos estatus.
- El cambio automático queda en la bitácora a nombre del Capturador de la referencia.

## Pendientes

- Corregir datos generales y proveedor, agregar o borrar renglones, y reabrir una factura confirmada.
- Mostrar el historial de cambios en pantalla.
- Una factura que el lector no sabe leer (hoy, PDF) deja su referencia en Expediente completo.
- Si dos Capturadores editan el mismo renglón a la vez, gana el último; los dos cambios quedan en el registro.
