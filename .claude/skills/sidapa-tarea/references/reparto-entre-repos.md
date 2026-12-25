# Qué va en SIDAPA y qué va en sidapa-reader

## La regla

**El reader dice qué dice el archivo. SIDAPA decide qué significa, qué se guarda y quién lo ve.**

El reader no tiene memoria: recibe un archivo y regresa JSON. Sin base de datos, bucket, usuarios ni reglas de negocio.

| Si el cambio… | Va en |
|---|---|
| Extrae un dato más, o mejor, de un XML/PDF/Excel | reader |
| Detecta el tipo de archivo o abre un formato nuevo | reader (y en SIDAPA, `InvoiceReadingRule.ReadableExtensions`) |
| Convierte un texto impreso a clave ("KGS" → `1`) | reader (`app/catalogs.py`) |
| Comprueba que la clave esté **vigente** en el Anexo 22 | SIDAPA (sus catálogos están en la base) |
| Compara datos de la factura entre sí para avisar o bloquear | SIDAPA (regla en `domain/Rules/`) |
| Avisa que un número pudo leerse mal (OCR) | reader (`warnings`, `field_confidence`) |
| Decide desde qué confianza se resalta | SIDAPA (`InvoiceReadingRule.LowConfidenceThreshold`) |
| Guarda, cambia estatus, avisa, da permisos, pinta pantallas | SIDAPA |
| Llama al reader, reintenta, maneja que esté caído | SIDAPA (`TaxScanClient`, `InvoiceReadingWorker`) |

## Preguntas para repasar el diff al cerrar

1. ¿Cambié un DTO de `application/DTOs/TaxScan/` o un modelo de `app/schemas.py` / `app/layout_schemas.py`? Entonces el
   otro lado también cambia.
2. ¿SIDAPA parsea, limpia o adivina algo que el reader debió regresar limpio?
3. ¿El reader valida negocio, conoce estatus o roles, o repite una regla de SIDAPA?
4. ¿Llamo a una ruta o espero un campo que todavía no está en `dev` del otro repo?
5. ¿Los dos `CLAUDE.md` siguen describiendo el contrato?

## El contrato, pieza por pieza

El JSON va en snake_case y la fuente de verdad es el consumidor (SIDAPA). Las rutas de C# se mueven con el refactor:
búscalas por nombre. Si un archivo del reader no aparece en su `dev`, su tarea todavía no se ha mergeado: `estado-tareas.ps1`
lo marca `CONTRATO`.

| SIDAPA | reader |
|---|---|
| `ITaxScanClient`, `TaxScanClient` | rutas de `app/main.py` |
| `InvoiceReadResultDto`, `InvoiceLineDto`, `SupplierDto` | `app/schemas.py` |
| `LayoutReadResultDto`, `LayoutInvoiceDto`, `LayoutLineDto`… | `app/layout_schemas.py` |
| `InvoiceReadField` (llaves de `field_confidence`) | `app/field_confidence.py` y el parser |
| `TaxScanClientTests` (JSON de ejemplo) | `test/test_read_invoice.py`, `test/test_read_layout.py` |

`System.Text.Json` ignora los campos que no conoce y deja en `null` los que faltan: **un nombre mal escrito no da error,
llega vacío**. Por eso cada campo nuevo lleva una prueba en `TaxScanClientTests` con el JSON tal como lo manda el reader. En el
reader, un campo nuevo también rompe las pruebas que comparan el modelo completo (`test/readers/test_invoice_parser.py`).

## Cambiar el contrato

El reader exige preguntar antes. Lleva la propuesta concreta: ruta o campo, tipo, si puede ser `null`, y un JSON de ejemplo.

| Cambio | Orden de merge |
|---|---|
| Campo nuevo en la respuesta | cualquiera, porque en C# es nullable; mejor el reader primero, para que el dato llegue desde el primer día |
| Ruta nueva | reader **primero**: SIDAPA la llama y sin ella responde 404 |
| Renombrar, quitar o cambiar el tipo | en dos tiempos: SIDAPA acepta ambos → cambia el reader → SIDAPA quita el viejo |

Los dos lados son la misma tarea, con la misma clave y el mismo número de rama en cada repo. Que uno llegue a `dev` y el
otro no deja la integración rota aunque las pruebas de ambos estén en verde: `estado-tareas.ps1` lo marca `A MEDIAS`.

## Encargo para el otro proyecto

Cuando lo que falta allá es de otra tarea, el handoff lleva un encargo que se pueda pegar en una sesión nueva:

```
### Encargo para sidapa-reader
- Qué: regresar `net_weight` (decimal o null, kilos) por renglón en POST /invoices/read.
- Por qué: SIDAPA ya lo muestra (SCRUM-84) y hoy siempre llega vacío.
- JSON esperado: {"lines": [{"part_number": "A-1", "net_weight": 12.5}]}
- Dónde: app/schemas.py (InvoiceLine), app/readers/lines_table.py; en XML, cce:Mercancia no lo trae → null.
- Listo cuando: TaxScanClientTests pasa con el JSON real y el campo está documentado en el CLAUDE.md del reader.
- Clave de Jira: por asignar.
```

## Pruebas de OCR del reader sin Tesseract instalado

En Git Bash, desde el worktree del reader. Monta el código en solo lectura y prueba sobre una copia, así no deja archivos:

```bash
MSYS_NO_PATHCONV=1 docker run --rm -v "$(pwd -W):/src:ro" python:3.12-slim sh -c "apt-get update -qq \
  && apt-get install -y -qq tesseract-ocr tesseract-ocr-spa >/dev/null && mkdir /w && cd /src \
  && tar --exclude=.venv --exclude=.git -cf - . | tar -xf - -C /w && cd /w \
  && pip install -q -r requirements-dev.txt && pytest -q -p no:cacheprovider"
```
