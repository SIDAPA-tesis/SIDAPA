# SCRUM-85 · Plantilla vacía del layout de facturas para el cliente — Handoff

**Estado:** En curso
**Actualizado:** 2026-12-25
**Ramas:** `SCRUM-85-plantilla-layout-facturas` (SIDAPA)

## Dónde va

Hay plan; todavía no hay código. La rama ya trae el commit de las skills `sidapa-tarea` y `sidapa-backend`.

## Siguiente paso

Crear `SIDAPA.presentation/wwwroot/plantillas/plantilla-layout-facturas.xlsx` con los encabezados de `COLUMNS_BY_SHEET`
(`app/readers/layout_reader.py`, rama `SCRUM-82-lector-layout-excel` del reader), sin filas, y la hoja Descripcion.

## Decisiones tomadas

- **Archivo estático, no generado.** Generarlo pediría un NuGet que escriba Excel, y su contenido no depende de datos.

## Cuidado con

- El layout de los anexos trae datos de un cliente: no va al repo, ni como base de la plantilla.

## Para el otro proyecto

Nada que programar. Falta mergear `SCRUM-82-lector-layout-excel` a `dev`.

## Para las tareas que siguen

Nada todavía.

## Cómo comprobarlo

Todavía no hay nada que comprobar.
