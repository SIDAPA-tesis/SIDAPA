# SCRUM-84 · Unir identificadores, permisos y series con su renglón (LN) — Plan

- **Repos:** SIDAPA
- **Ramas:** `SCRUM-84-unir-identificadores-permisos-series` (SIDAPA)
- **Base:** origin/dev @ 8203bd8
- **Creado:** 2026-12-25

## Qué pide la tarea

HU-08 T4 (Sprint 2, paso UPS 4.8, tipo Base de datos, responsable Irvin Marquez Islas): que cada fila de las hojas
Identificadores, Permisos y Series quede unida a su renglón por número de factura + LN.

Lo que ya existía en `dev` (SCRUM-82 y SCRUM-83): el lector hace la unión (`layout_reader.py`, `_linked_rows`), SIDAPA la
guarda en `ope_identificador_renglon`, `ope_permiso_renglon` y `ope_serie_renglon`, y las filas sin factura o sin LN salen
en la lista de no cargadas. Lo que falta:

1. La base no impide dos renglones con el mismo LN en una factura, y el LN es la llave de la unión.
2. Nada consulta esas tres tablas: el Capturador confirma la factura sin ver lo que se le unió.
3. El resultado de la carga no dice cuántos se unieron.

## Criterios de aceptación

Del usuario:

1. Al subir `layout_factura_multiple_identidicadores_permisos` se crean las 7 facturas con sus 410 renglones.
2. Un renglón sin número de factura o sin LN no se carga y aparece en una lista con el motivo.

Propuestos (la tarea no los detalla):

3. Cada identificador, permiso y serie queda en el renglón de su factura y su LN, aunque el LN se repita en otra factura o
   tenga huecos. Un renglón puede tener varios de cada uno.
4. La base rechaza un LN repetido en la misma factura.
5. El Capturador ve los datos unidos en su renglón y cuántos se unieron en el resultado de la carga.

## Reparto entre repos

| Cambio | Repo | Por qué ahí |
|---|---|---|
| LN único por factura, consulta y pantallas | SIDAPA | Guardar y mostrar es de SIDAPA |
| Unir las filas por factura + LN | reader, **sin cambios** | Ya lo hace la rama `SCRUM-82-lector-layout-excel`, con pruebas |

El contrato `POST /layouts/read` no cambia.

## Archivos que se van a tocar

| Archivo | Nuevo / cambia | Qué se hace |
|---|---|---|
| `SIDAPA.infraestructure/Persistence/Configurations/CustomDeclaration/Operative/InvoiceLineConfiguration.cs` | cambia | Índice único (`id_factura`, `numero_renglon`) |
| `SIDAPA.infraestructure/Migrations/*_AddUniqueLayoutLineNumber.cs` y el snapshot | nuevo / cambia | Migración del índice |
| `SIDAPA.application/DTOs/CustomDeclaration/Invoices/InvoiceLine{Identificador,Permit,Series}Dto.cs` | nuevo | Lo unido a un renglón |
| `SIDAPA.application/DTOs/CustomDeclaration/Invoices/{InvoiceDetailLineDto,LoadedInvoiceDto}.cs` | cambia | LN y datos unidos; cuántos por factura |
| `SIDAPA.application/Services/CustomDeclaration/Invoices/InvoiceQueryService.cs` | cambia | Los pasa al detalle |
| `SIDAPA.infraestructure/Repositories/CustomDeclaration/Invoices/{InvoiceRepository,InvoiceLayoutRepository}.cs` | cambia | Los consulta y los cuenta |
| `SIDAPA.presentation/Models/CustomDeclaration/Invoices/{DatosUnidosViewModel,HojaUnidaViewModel}.cs` | nuevo | Resumen y tablas por hoja |
| `SIDAPA.presentation/Models/CustomDeclaration/Invoices/{RenglonFacturaViewModel,FacturaCargadaViewModel,ResultadoLayoutViewModel}.cs` | cambia | Usan ese resumen |
| `SIDAPA.presentation/Models/PresentacionExtenciones.cs`, `…/Invoices/FaltantesSeccionViewModel.cs` | cambia | `Enumerar` («a, b y c») pasa a ser compartido |
| `SIDAPA.presentation/Views/Facturas/{_DatosUnidos,_RenglonFactura}.cshtml`, `wwwroot/css/vistas/facturas.css` | nuevo / cambia | Fila desplegable bajo el renglón |
| `SIDAPA.presentation/Views/CargaFacturas/{Resultado,_FacturaCargada,Subir}.cshtml` | cambia | Cuántos se unieron; instrucciones de subida |
| `test/**/CustomDeclaration/Invoices/*Tests.cs` | cambia / nuevo | Pruebas de las cuatro partes |
| `docs/carga-layout-excel.md` | cambia | Documenta la unión |

## Pasos

Cada paso es un commit que compila.

- [x] Compilar `dev`: el doble de `FacturasAceptacionTests` seguía con la interfaz anterior a SCRUM-82
- [x] LN único por factura en la base, con su migración y sus pruebas contra PostgreSQL
- [x] El detalle de la factura y el resultado de la carga regresan lo que se unió, con pruebas
- [x] Las pantallas lo muestran, con pruebas
- [x] Aceptación con el archivo y el lector reales; documentación

## Choques y dependencias con otras tareas

- **Ninguna rama activa de SIDAPA** toca estos archivos ni agrega migraciones (tablero del 2026-12-25).
- **Depende de `SCRUM-82-lector-layout-excel` del reader, que sigue sin mergear a `dev`.** Sin ella `/layouts/read` responde
  404 y no hay carga. Ya pasaba antes de esta tarea.

## Fuera de alcance

- Validar las claves contra los apéndices 8 y 9: se hace al pasarlas a la partida del pedimento.
- Editar o agregar identificadores, permisos y series a mano.
- La navegación repetida de `Views/Facturas/Documento.cshtml`. Al final sí entró en la rama: ver el reporte.
