# SCRUM-85 · Plantilla vacía del layout de facturas para el cliente — Handoff

**Estado:** Terminada
**Actualizado:** 2026-12-25
**Ramas:** `SCRUM-85-plantilla-layout-facturas` (SIDAPA)

## Dónde va

Terminado y probado. El Cliente baja la plantilla desde su nuevo aviso de arribo y el Capturador desde la pantalla de carga.
La rama trae también, en su propio commit, las skills `sidapa-tarea` y `sidapa-backend`, a pedido del usuario.

## Siguiente paso

Abrir el PR contra `dev`. Para cargar un layout de verdad hay que mergear antes en `sidapa-reader` la rama
`SCRUM-82-lector-layout-excel`; la descarga de la plantilla no depende de eso.

## Decisiones tomadas

- **Archivo estático, no generado.** Generarlo pediría un NuGet que escriba Excel, y su contenido no depende de datos. No pide
  sesión, como el resto de `wwwroot`: no trae datos de nadie.
- **Sin filas de ejemplo en las hojas de datos.** El layout de la agencia las trae en Permisos y Series, y al cargarlo salen como
  filas no cargadas. Los ejemplos están en la hoja Descripcion.
- **La hoja Descripcion dice lo que SIDAPA hace hoy**, no lo que dice la del layout original (Catálogo de Partes, número de
  proveedor).

## Cuidado con

- Los encabezados son los de `COLUMNS_BY_SHEET` del lector, y `PlantillaLayoutTests` tiene una copia. Si cambian allá, se cambian
  la plantilla y la prueba.
- El layout de los anexos trae datos de un cliente: no va al repo. La plantilla se hizo desde cero.

## Para el otro proyecto

Nada que programar: el lector lee la plantilla sin cambios. Solo falta mergear `SCRUM-82-lector-layout-excel` a `dev`.

## Para las tareas que siguen

- El Excel que el Cliente adjunta como factura no se carga solo: el Capturador lo descarga y lo sube en la pantalla de carga.
- `Solicitudes/Subir` no ofrece la plantilla cuando lo que se le pide al Cliente es la factura.

## Cómo comprobarlo

```bash
dotnet test --project test/SIDAPA.presentation.test --filter-class "*PlantillaLayoutTests"
```

A mano: entrar como Cliente a `/Avisos/Nuevo` y descargar la plantilla.
