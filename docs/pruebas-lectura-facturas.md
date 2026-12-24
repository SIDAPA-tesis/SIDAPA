# Pruebas de la lectura de facturas (SCRUM-75 · HU-06-T07)

## Resultado

Medido el 24/12/2026 con `sidapa-reader` `dev` (d03b771): **100 % (159 de 159 campos)**.

| Factura de prueba | Renglones | Suma de renglones | Total | Campos correctos | Lectura |
|---|---|---|---|---|---|
| `prueba-2602004783.xml` (Sisley) | 13 | 166,320.40 | 166,320.40 | 87 de 87 (100 %) | < 1 s |
| `prueba-2602004788.xml` | 6 | 3,184,137.51 | 3,184,147.51 | 45 de 45 (100 %) | < 1 s |
| `prueba-2602009001.xml` | 3 | 919.95 | 919.95 | 27 de 27 (100 %) | < 1 s |

La segunda guarda el aviso «Los renglones suman 3,184,137.51 y el total de la factura es 3,184,147.51: diferencia de 10.00.»

**Alcance de este número.** Son CFDI 4.0 **sintéticos**: un XML trae los datos ya separados, así que 100 % es lo
esperado. No dice nada de los PDF, de las imágenes escaneadas ni de las facturas originales 2602004783 y 2602004788;
hay que repetir la medición con ellas. SIDAPA todavía no manda PDF al lector (`InvoiceReadingRule.ReadableExtensions`).

El tiempo es solo el de lectura y guardado. En la aplicación se suma la espera del worker, de hasta 10 s. La subida
desde un aviso de arribo con el bucket real no se midió.

## Qué cuenta como campo

`InvoiceAccuracyRule` compara lo guardado contra `SIDAPA.infraestructure/TestInvoices/expected-invoices.json`:

- 5 datos generales, 4 del proveedor y 7 por renglón.
- Un campo vacío en los dos lados no cuenta (un CFDI no trae país de origen). Un valor que la factura no tiene, sí: es error.
- Renglón faltante: todos sus campos mal. Renglón de más: sus campos con valor, mal.
- El porcentaje se trunca a un decimal: con un campo mal nunca dice 100 %.

## Cómo repetirla

Automática (Docker encendido y el lector corriendo); el % de cada factura sale en la salida:

```bash
SIDAPA_READER_URL=http://localhost:8000 dotnet test --project test/SIDAPA.infraestructure.test \
  --filter-class "*InvoiceReadingAccuracyTests" --output Detailed
```

En la aplicación:

1. Como Cliente, sube los XML de `test/TestInvoices/` como factura comercial en un aviso de arribo, **sin cambiarles el
   nombre**: con él se identifica cada factura de prueba.
2. Como Capturador, abre el expediente y elige **Ver factura leída**.
3. El enlace **Ver la precisión de la lectura** (`/Facturas/Precision`) muestra el % y cada campo mal leído. Si un
   archivo se subió varias veces, cuenta la última lectura.

Para agregar una factura: su archivo en `test/TestInvoices/` y sus valores en `expected-invoices.json`, escritos
**desde la factura**. Copiar la salida del lector daría 100 % siempre. No subas al repo facturas reales de clientes.

## Pendientes que encontró la prueba

- **CFDI en pesos:** el CFDI dice `MXN` y el Apéndice 5 del Anexo 22 dice `MXP`. Hoy la moneda queda vacía con aviso.
- **Catálogos:** la migración `SeedInvoiceCatalogs` trae completos los apéndices 7 y 14, pero solo 3 monedas (USD, EUR,
  MXP) y 3 países (MEX, USA, FRA). Cualquier otra clave se descarta con aviso hasta cargar los apéndices 4 y 5.
  Fuente: compilado del SAT del Anexo 22 para 2026 (DOF 20/05/2026).
