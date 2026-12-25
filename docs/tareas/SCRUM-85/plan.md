# SCRUM-85 · Plantilla vacía del layout de facturas para el cliente — Plan

- **Repos:** SIDAPA
- **Ramas:** `SCRUM-85-plantilla-layout-facturas` (SIDAPA)
- **Base:** origin/dev @ 9d08680
- **Creado:** 2026-12-25

## Qué pide la tarea

HU-08, después de la T4 (Sprint 2, paso UPS 4.8, tipo Frontend, responsable Armando Cadena): una plantilla vacía del layout de
facturas que se pueda descargar, para que el cliente entregue sus facturas en el formato que SIDAPA sabe cargar.

La carga del layout ya está en `dev` (SCRUM-82, 83 y 84). Falta el archivo vacío y desde dónde bajarlo.

## Criterios de aceptación

Del usuario:

1. Al subir `layout_factura_multiple_identidicadores_permisos` (carpeta de anexos) se crean las 7 facturas con sus 410 renglones.
2. Un renglón sin número de factura o sin LN no se carga y aparece en una lista con el motivo.

Propuestos (la tarea no detalla la plantilla):

3. La plantilla trae las hojas Facturas, Datos, Identificadores, Permisos y Series con los encabezados del layout y **ninguna
   fila**, ni de ejemplo, más la hoja Descripcion que explica cada columna.
4. El Cliente la descarga desde su nuevo aviso de arribo, y el Capturador desde la pantalla de carga, para mandársela.
5. Llena, el lector la lee sin avisos de hojas o columnas faltantes.

## Reparto entre repos

| Cambio | Repo | Por qué ahí |
|---|---|---|
| El archivo y las ligas | SIDAPA | Es una pantalla; el lector solo lee |
| Encabezados que se aceptan | reader, **sin cambios** | Ya los define `COLUMNS_BY_SHEET` en `layout_reader.py`; la plantilla los copia |

## Archivos que se van a tocar

| Archivo | Nuevo / cambia | Qué se hace |
|---|---|---|
| `SIDAPA.presentation/wwwroot/plantillas/plantilla-layout-facturas.xlsx` | nuevo | La plantilla |
| `SIDAPA.presentation/Views/Shared/_PlantillaLayout.cshtml` | nuevo | La liga de descarga, compartida por las dos pantallas |
| `SIDAPA.presentation/Views/CargaFacturas/Subir.cshtml` | cambia | Ofrece la plantilla al Capturador |
| `SIDAPA.presentation/Views/Avisos/Nuevo.cshtml` | cambia | Ofrece la plantilla al Cliente |
| `test/SIDAPA.presentation.test/Views/PlantillaLayoutTests.cs` | nuevo | Quién la ve, que se descarga y qué trae |
| `docs/carga-layout-excel.md`, `docs/permisos-por-rol.md` | cambia | De dónde se baja y cómo se cambia |
| `.claude/skills/sidapa-{tarea,backend}/` | nuevo | Pedido aparte del usuario: entran con esta rama, en su propio commit |

## Pasos

Cada paso es un commit que compila.

- [x] Traer a la rama el commit de las skills `sidapa-tarea` y `sidapa-backend`
- [ ] La plantilla y su descarga en las dos pantallas, con pruebas
- [ ] Aceptación con el archivo y el lector reales, y documentación

## Choques y dependencias con otras tareas

- Ninguna rama activa de SIDAPA (tablero del 2026-12-25).
- `SCRUM-82-lector-layout-excel` del reader **sigue sin mergear a su `dev`**: sin ella `/layouts/read` responde 404 y ningún
  layout se carga, tampoco uno hecho con la plantilla. La descarga sí funciona.

## Fuera de alcance

- Que el Excel que adjunta el Cliente se cargue solo: hoy lo sube el Capturador desde el expediente.
