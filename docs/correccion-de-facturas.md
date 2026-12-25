# Corrección y confirmación de facturas (SCRUM-78 y SCRUM-80 · HU-07)

En `/Facturas/Documento/{id}` el Capturador (o el Administrador) corrige lo que leyó el sistema y confirma la factura.
El Glosador la ve sin poder editarla.

## Corregir los datos generales

**Editar**, en Datos generales, abre el formulario con la factura original a la vista.

| Campo | Acepta |
|---|---|
| Número de factura | Hasta 40 caracteres |
| Fecha | Una fecha |
| Moneda | Clave vigente del Apéndice 5 |
| Incoterm | Clave vigente del Apéndice 14 |
| Total | 0 o más, hasta 2 decimales. Es el impreso en la factura |

- Se puede guardar con campos vacíos, para completarlos después. Los cinco se exigen al confirmar.
- Corregir el total recalcula la **diferencia** contra la suma de los renglones.
- Al completar un dato se quita su aviso de lectura («No se encontró el incoterm.»).
- Un CFDI en pesos llega sin moneda, porque dice `MXN` y el Apéndice 5 dice `MXP`: el Capturador elige `MXP`.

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

- **Importe** = cantidad × precio unitario, a 2 decimales. Solo se recalcula si cambió la cantidad o el precio, si no había
  importe o si se leyó con baja seguridad: corregir la descripción no mueve un importe bien leído.
- La **suma de los renglones** y la **diferencia** se recalculan, y el aviso «Los renglones suman…» se actualiza o se quita.
- El **total de la factura** no cambia al corregir renglones: sirve para detectar errores de lectura.

En los dos casos, la corrección y su registro se guardan en una sola transacción: cada dato que cambió queda en
`ope_cambio_factura` (ver `registro-de-cambios-factura.md`) y deja de verse en amarillo.

## Confirmar la factura

El botón **Confirmar factura** revisa los datos obligatorios (`InvoiceConfirmationRule`):

| Dónde | Obligatorios |
|---|---|
| Datos generales | Número, fecha, moneda, incoterm y total |
| Cada renglón (al menos uno) | Cantidad, unidad, precio unitario e importe |

- Si falta algo no se confirma: la pantalla dice cuáles faltan, agrupados por sección, con una liga para completarlos, y
  los marca en rojo. No se señalan antes de presionar el botón.
- Un cero no es un dato vacío: un CFDI de traslado trae total 0.
- El importe no se captura: se calcula al guardar el renglón.
- Una diferencia entre los renglones y el total avisa, pero no impide confirmar.
- Una factura confirmada ya no se puede corregir.
- El proveedor vacío **no** bloquea, porque todavía no se puede corregir en pantalla. Un CFDI siempre trae emisor; hay que
  revisarlo cuando el lector acepte PDF.

## Estatus de la referencia

| Cambio | Cuándo |
|---|---|
| Expediente completo → Factura leída | Todas sus facturas están leídas. Lo revisa `InvoiceReadingWorker` cada 10 s |
| Factura leída → Factura confirmada | Todas sus facturas están confirmadas |

- Las facturas marcadas con error o como faltantes no cuentan.
- Se puede confirmar antes de que el expediente esté completo; al completarse, la referencia pasa por los dos estatus.
- El cambio automático queda en la bitácora a nombre del Capturador de la referencia.

## Pendientes

- **Cargar completo el Apéndice 5.** `cat_moneda` solo tiene USD, EUR y MXP: una factura en otra moneda no se puede
  confirmar hasta que su clave exista.
- Corregir el proveedor, agregar o borrar renglones, y reabrir una factura confirmada.
- Quitar los avisos de lectura de un renglón al corregirlo: un aviso puede juntar varios renglones.
- Mostrar el historial de cambios en pantalla.
- Una factura que el lector no sabe leer (hoy, PDF) deja su referencia en Expediente completo.
- Si dos Capturadores editan lo mismo a la vez, gana el último; los dos cambios quedan en el registro.
