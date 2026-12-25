# Prueba de aceptación: revisar y corregir lo leído (SCRUM-81 · HU-07-T06)

## Resultado

Ejecutada el 25/12/2026 en Chrome, contra PostgreSQL 16, como Capturador: **los tres criterios se cumplen**.

| Criterio | Resultado |
|---|---|
| Los campos con baja seguridad de lectura salen en amarillo | Cumple. 84.9 % se resalta; 85 % y 100 %, no |
| Corregir un precio lo guarda, recalcula los totales y registra quién, antes y después | Cumple |
| «Confirmar factura» con un obligatorio vacío no se permite y señala cuál falta | Cumple |

**Alcance.** La factura se cargó ya leída en la base, sin el lector ni el bucket reales. Falta ver en pantalla la factura
original junto a los datos con un archivo del bucket.

## Procedimiento

Factura de prueba: total 1,460.00, sin incoterm (fecha leída con 70 %).

| Renglón | Cantidad | Unidad | Precio unitario | Importe | Baja seguridad |
|---|---|---|---|---|---|
| 1 Crema hidratante | 10 (85 %) | 6 | 125.50 | 1,255.00 | Precio 84.9 %, descripción 60 % |
| 2 Perfume | 1 | vacía | 200.00 | 200.00 | Ninguna |

1. **Abrir la factura** desde el expediente, con **Ver factura leída**.
   - En amarillo solo la fecha, la descripción y el precio del renglón 1. Al pasar el cursor se ve el porcentaje.
   - Suma 1,455.00, total 1,460.00, diferencia 5.00.
2. **Editar** el renglón 1, poner el precio en 126 y **Guardar renglón**.
   - Importe 1,260.00, suma 1,460.00 y «La suma coincide con el total». El aviso de la diferencia desaparece.
   - El precio ya no está en amarillo; la fecha y la descripción sí.
   - En `ope_cambio_factura`, a nombre del Capturador: `precio_unitario` 125.5 → 126 e `importe` 1255 → 1260.
3. **Confirmar factura.**
   - «No se puede confirmar: faltan 2 datos obligatorios», con «Datos generales: falta incoterm» y «Renglón 2: falta unidad».
     Los dos se marcan en rojo y la factura sigue sin confirmar.
   - Con cada liga **Completar** se captura el dato. Al confirmar otra vez, la factura queda **Confirmada**, ya no se puede
     editar y la referencia pasa a Factura confirmada.

El registro de cambios todavía no se ve en pantalla; se consulta en la base:

```sql
select c.id_renglon, c.campo, c.valor_anterior, c.valor_nuevo, u.nombre
from sidapa.ope_cambio_factura c join sidapa.ope_usuario u on u.id_usuario = c.id_usuario
order by c.id_cambio;
```

## Pruebas automáticas

| Prueba | Qué recorre |
|---|---|
| `FacturasAceptacionTests` (presentation) | La pantalla con servicios y reglas reales; envía el formulario tal como lo pinta la vista |
| `InvoiceAcceptanceTests` (infraestructure) | Los mismos criterios contra PostgreSQL: lo que queda guardado. Necesita Docker |

```bash
dotnet test --project test/SIDAPA.presentation.test --filter-class "*FacturasAceptacionTests"
dotnet test --project test/SIDAPA.infraestructure.test --filter-class "*InvoiceAcceptanceTests"
```

## Defectos que encontró la prueba (corregidos)

- Una factura sin errores mostraba una alerta roja vacía.
- Si un dato en amarillo ocupaba todo el ancho de su celda, dejaba un rastro amarillo en el renglón siguiente.
