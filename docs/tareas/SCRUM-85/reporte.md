# SCRUM-85 · Plantilla vacía del layout de facturas para el cliente — Reporte de actividades

## Resumen

El Cliente ya puede descargar una plantilla vacía del layout de facturas, con una hoja que explica cada columna. El lector la lee
sin avisos, y la carga del archivo de los anexos sigue creando 7 facturas con 410 renglones.

## Actividades

| Fecha | Qué se hizo | Commit |
|---|---|---|
| 2026-12-25 | Se trajo a la rama el commit de las skills, a pedido del usuario | `SCRUM-85 agrega las skills sidapa-tarea y sidapa-backend` |
| 2026-12-25 | Se abrió la tarea y se escribió el plan | `SCRUM-85 agrega el plan de la tarea` |
| 2026-12-25 | Plantilla, liga de descarga en las dos pantallas, pruebas, aceptación y documentación | `SCRUM-85 agrega la plantilla vacía del layout de facturas` |

## Qué cambió en cada repo

**SIDAPA:** la plantilla en `wwwroot/plantillas/`, el partial `_PlantillaLayout.cshtml` en `Avisos/Nuevo` y `CargaFacturas/Subir`,
`PlantillaLayoutTests` y la documentación. Sin cambios de base de datos ni de servicios.

**sidapa-reader:** sin cambios.

## Criterios de aceptación

| Criterio | Cumple | Evidencia |
|---|---|---|
| 1. El archivo de los anexos crea 7 facturas con 410 renglones | Sí | `*ArchivoYLectorReales*` con el archivo real y el lector de `SCRUM-82-lector-layout-excel` |
| 2. Sin número de factura o sin LN no se carga y sale en la lista con el motivo | Sí | Plantilla llena con una fila sin factura y otra sin LN: el lector las regresa con «Falta el número de factura.» y «Falta el número de renglón (LN).». La lista en pantalla: `Resultado_RenglonesSinFacturaOSinLn_LosListaConSuFilaYSuMotivo` |
| 3. (propuesto) Las cinco hojas, sin filas, y la explicación de cada columna | Sí | `Plantilla_TraeLasCincoHojasDelLayoutConSoloSusEncabezados`, `Plantilla_LaDescripcionExplicaCadaColumnaYLosValoresPorOmisionReales` |
| 4. (propuesto) La descargan el Cliente y el Capturador | Sí | `Pantalla_OfreceLaPlantillaYLaLigaDescargaUnExcel` |
| 5. (propuesto) Llena, el lector la lee sin avisos | Sí | Comprobado a mano con los ejemplos de la hoja Descripcion: 1 factura, su renglón y sus tres datos unidos, 0 avisos |

## Verificación

| Comando | Resultado |
|---|---|
| `dotnet build SIDAPA.sln` | 0 errores, 39 warnings (los que ya traía `dev`) |
| `dotnet test --solution SIDAPA.sln` (Docker, lector y archivo reales) | 900 en total: 899 correctas, 0 con error, 1 omitida (GCS real, sin credenciales) |
| `dotnet publish -c Release` | La plantilla queda en `wwwroot/plantillas/` |
| `check-frontend.ps1 -Strict` | 0 errores, 0 warnings |
| `check-backend.ps1 -Cambios` | 0 errores, 0 warnings |
| `check-tests.ps1` | 0 errores, 6 warnings `CLOCK` que ya estaban |
| Excel de escritorio | Abre sin reparar; conserva `00123` y `05/02/2026` como texto |
| Las dos pantallas en Edge, en escritorio y a 500 px | Revisadas con el HTML de las pruebas, no con la app levantada |
| `git log HEAD..origin/dev` | Sin cambios nuevos en `dev` |

## Lo que quedó pendiente

- Mergear `SCRUM-82-lector-layout-excel` en `sidapa-reader`; sin eso ningún layout se puede cargar.
