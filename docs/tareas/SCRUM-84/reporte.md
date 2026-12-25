# SCRUM-84 · Unir identificadores, permisos y series con su renglón (LN) — Reporte de actividades

## Resumen

El lector ya unía las filas por factura y LN, y SIDAPA ya las guardaba. Faltaba que la base protegiera esa llave y que alguien
pudiera ver el resultado. Ahora la base rechaza un LN repetido en una factura, cada renglón muestra sus identificadores, permisos
y series, y el resultado de la carga dice cuántos se unieron.

## Actividades

| Fecha | Qué se hizo | Commit |
|---|---|---|
| 2026-12-25 | Se abrió la tarea y se escribió el plan | `650fdd8` |
| 2026-12-25 | `dev` no compilaba (SCRUM-81 y SCRUM-82 chocaban en un doble de prueba): se actualizó el doble | `4df01c8` |
| 2026-12-25 | Índice único factura + LN, con su migración | `e98cc72` |
| 2026-12-25 | El detalle de la factura y el resultado de la carga regresan lo que se unió | `db249ec` |
| 2026-12-25 | Las pantallas lo muestran; se revisaron en escritorio, en edición y en ancho de celular | `36fbb39` |
| 2026-12-25 | Aceptación con el archivo y el lector reales; documentación | este commit |

**Un cambio que el mensaje de `4df01c8` no menciona.** Ese commit también quita de `Views/Facturas/Documento.cshtml` la lista
«Facturas de este archivo», que salía dos veces desde el merge de SCRUM-83. La edición apareció en el worktree durante el trabajo,
no la hizo esta sesión, y entró sin querer en el commit. Se conservó porque es correcta; la prueba
`Documento_LayoutConVariasFacturas_LasListaYLosFormulariosApuntanALaElegida` ahora exige que la lista salga una sola vez.

## Qué cambió en cada repo

**SIDAPA**

- Base de datos: migración `AddUniqueLayoutLineNumber`.
- Application e infraestructura: `InvoiceLineIdentificadorDto`, `InvoiceLinePermitDto`, `InvoiceLineSeriesDto`; el detalle de la
  factura los trae y el resultado de la carga los cuenta.
- Pantallas: `_DatosUnidos.cshtml` bajo cada renglón y el conteo en `CargaFacturas/Resultado`.
- Documentación: `docs/carga-layout-excel.md`.

**sidapa-reader:** sin cambios.

## Criterios de aceptación

| Criterio | Cumple | Evidencia |
|---|---|---|
| 1. El archivo de los anexos crea 7 facturas con 410 renglones | Sí | `*ArchivoYLectorReales*` con el archivo y el lector reales |
| 2. Sin número de factura o sin LN no se carga y sale en la lista con el motivo | Sí | Pruebas del lector y de `InvoiceLayoutRepositoryTests`; pantalla de resultado. En el archivo real salen 5 filas |
| 3. (propuesto) Cada dato queda en el renglón de su factura y su LN | Sí, con datos sintéticos | `LoadAsync_IdentificadoresPermisosYSeries_QuedanEnElRenglonDeSuFacturaYSuLn` |
| 4. (propuesto) La base rechaza un LN repetido en la misma factura | Sí | Prueba contra PostgreSQL; fallaba antes del índice |
| 5. (propuesto) El Capturador los ve en su renglón y contados en el resultado | Sí | `DatosUnidosViewModelTests`, `FacturasControllerTests`, `CargaFacturasControllerTests` |

## Verificación

| Comando | Resultado |
|---|---|
| `dotnet build SIDAPA.sln` | 0 errores |
| `dotnet test --solution SIDAPA.sln` (Docker, lector y archivo reales) | 895 en total: 894 correctas, 0 con error, 1 omitida (GCS real, sin credenciales) |
| `dotnet ef migrations has-pending-model-changes` | No changes |
| `check-tests.ps1` | 0 errores, 6 warnings `CLOCK` que ya estaban |
| `check-frontend.ps1 -Strict` | 0 errores, 0 warnings |
| `check-backend.ps1 -Cambios` | 0 errores, 0 warnings |
| `git log HEAD..origin/dev` | Sin cambios nuevos en `dev` |

## Lo que quedó pendiente

- Mergear `SCRUM-82-lector-layout-excel` en `sidapa-reader`; sin eso la carga responde error.
- Probar la unión con un layout real que sí traiga identificadores, permisos o series: el de los anexos no trae ninguno que
  corresponda a sus facturas.
