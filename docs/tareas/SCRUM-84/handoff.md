# SCRUM-84 · Unir identificadores, permisos y series con su renglón (LN) — Handoff

**Estado:** Terminada
**Actualizado:** 2026-12-25
**Ramas:** `SCRUM-84-unir-identificadores-permisos-series` (SIDAPA)

## Dónde va

Terminado y probado. Cada identificador, permiso y serie del layout queda en el renglón de su factura y su LN, la base no
admite un LN repetido en una factura, y el Capturador los ve debajo de su renglón y contados en el resultado de la carga.

## Siguiente paso

Abrir el PR contra `dev`. Antes de probarlo con el sistema completo, mergear en `sidapa-reader` la rama
`SCRUM-82-lector-layout-excel`: sin ella `/layouts/read` responde 404 y ningún layout se puede cargar.

## Decisiones tomadas

- **La unión se queda en el lector.** Ya la hacía (`layout_reader.py`, `_linked_rows`), con el motivo de cada fila que no
  encuentra renglón. Repetirla en SIDAPA daría dos reglas que mantener iguales.
- **La base la protege con un índice único** (`uq_ope_renglon_factura_1`: factura + LN). Los renglones de XML y PDF tienen el LN
  vacío, y PostgreSQL no considera iguales dos vacíos.
- **En pantalla se muestra la posición del renglón**, como antes. El LN sale debajo solo si es distinto.
- **Van plegados** (`<details>`, sin JavaScript): una factura del archivo real llega a 149 renglones.

## Cuidado con

- La migración `AddUniqueLayoutLineNumber` falla al arrancar si una base ya tiene un LN repetido en una factura. No se espera,
  porque el lector los descarta. Para revisarlo antes:
  `select id_factura, numero_renglon from sidapa.ope_renglon_factura where numero_renglon is not null group by 1, 2 having count(*) > 1;`
- Si otra rama agrega una migración y entra primero a `dev`, hay que regenerar la de esta.
- El archivo de los anexos **no trae nada que unir**: Identificadores viene vacía, y Permisos y Series solo tienen ejemplos de
  facturas que no están en el archivo. La unión se comprobó con datos sintéticos.
- Ese archivo tiene datos de un cliente: no va al repo.

## Para el otro proyecto

Nada que programar: el contrato de `POST /layouts/read` no cambió. Solo falta mergear `SCRUM-82-lector-layout-excel` a `dev`.

## Para las tareas que siguen

- Validar las claves de identificador y permiso contra los apéndices 8 y 9 al pasarlas a la partida del pedimento.
- No se pueden agregar ni corregir a mano: si vienen mal, se corrige el Excel y se vuelve a subir.
- `cat_pais` sigue con tres países: 161 de los 410 renglones del archivo real quedan sin país, con aviso.
- NuGet avisa de vulnerabilidades (NU1902, NU1903) en `Microsoft.Bcl.Cryptography` 10.0.2 y
  `Microsoft.Extensions.Identity.Core` 10.0.12. Ya estaban en `dev`.

## Cómo comprobarlo

```bash
dotnet test --solution SIDAPA.sln      # con Docker encendido
```

Con el archivo real y el lector de `SCRUM-82-lector-layout-excel` levantado: el comando está en
`docs/carga-layout-excel.md`, sección Pruebas.

A mano: subir un layout que tenga identificadores, permisos o series de un renglón que exista, abrir el resultado de la carga y
entrar a la factura.
