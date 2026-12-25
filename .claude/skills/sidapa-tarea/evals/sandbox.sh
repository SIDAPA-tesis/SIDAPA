#!/usr/bin/env bash
# Prepara un sandbox para los casos de sidapa-tarea y sidapa-backend: clones de los dos repos con remotos locales,
# asi el push de la prueba nunca llega a GitHub.
#   sandbox.sh <carpeta> <with|without> [retoma]
# "without" = sin las dos skills (linea base). "retoma" agrega SCRUM-91 a medias, con su worktree y su handoff.
set -euo pipefail
D=$1; MODE=$2; SEED=${3:-}
R=$(cd "$(dirname "$0")/../../../../.." && pwd)     # carpeta que contiene SIDAPA y sidapa-reader
export GIT_AUTHOR_NAME="Luis Lobato" GIT_AUTHOR_EMAIL=luis@example.com GIT_COMMITTER_NAME="Luis Lobato" GIT_COMMITTER_EMAIL=luis@example.com
test ! -e "$D" || { echo "ya existe $D"; exit 1; }
mkdir -p "$D/remotos"
for r in SIDAPA sidapa-reader; do
  git init -q --bare "$D/remotos/$r.git"
  git -C "$R/$r" push -q "$D/remotos/$r.git" refs/remotes/origin/dev:refs/heads/dev refs/remotes/origin/main:refs/heads/main
  git -C "$D/remotos/$r.git" symbolic-ref HEAD refs/heads/main
  git clone -q -b dev "$D/remotos/$r.git" "$D/$r"
  git -C "$D/$r" config user.name "Luis Lobato"; git -C "$D/$r" config user.email luis@example.com
done
cd "$D/SIDAPA"
if [ -n "${FIX_COMMIT:-}" ]; then
  git -C "$R/SIDAPA" format-patch -1 --stdout "$FIX_COMMIT" | git am -q
fi
rm -rf .claude/skills/sidapa-tarea .claude/skills/sidapa-backend
if [ "$MODE" = with ]; then
  cp -r "$R/SIDAPA/.claude/skills/sidapa-tarea" "$R/SIDAPA/.claude/skills/sidapa-backend" .claude/skills/
  rm -rf .claude/skills/sidapa-tarea/evals .claude/skills/sidapa-backend/evals
fi
git add -A 2>/dev/null; git diff --cached --quiet || git commit -qm "SCRUM-89 actualiza skills"
git push -q origin dev
[ "$SEED" = retoma ] || exit 0

B=SCRUM-91-aviso-fecha-futura; W="$D/SIDAPA-SCRUM-91"
git worktree add -q --no-track -b $B "$W" origin/dev; cd "$W"
mkdir -p docs/tareas/SCRUM-91
cat > SIDAPA.domain/Rules/CustomDeclaration/InvoiceDateRule.cs <<'CS'
namespace SIDAPA.domain.Rules.CustomDeclaration;

/// <summary>HU-06 (SCRUM-91): una factura con fecha posterior a hoy casi siempre es una lectura equivocada.</summary>
public static class InvoiceDateRule
{
    public static string? Warning(DateOnly? invoiceDate, DateOnly today) =>
        invoiceDate > today
            ? $"La fecha de la factura ({invoiceDate:dd/MM/yyyy}) es posterior a hoy. Revísala."
            : null;
}
CS
cat > test/SIDAPA.domain.test/Rules/CustomDeclaration/InvoiceDateRuleTests.cs <<'CS'
using SIDAPA.domain.Rules.CustomDeclaration;

namespace SIDAPA.domain.test.Rules.CustomDeclaration;

/// <summary>Aviso de fecha de factura posterior a hoy (SCRUM-91).</summary>
public class InvoiceDateRuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);

    [Fact]
    public void Warning_FechaDeManana_Avisa() =>
        InvoiceDateRule.Warning(Today.AddDays(1), Today).ShouldBe("La fecha de la factura (26/12/2026) es posterior a hoy. Revísala.");

    [Fact]
    public void Warning_FechaDeHoy_NoAvisa() => InvoiceDateRule.Warning(Today, Today).ShouldBeNull();

    [Fact]
    public void Warning_SinFecha_NoAvisa() => InvoiceDateRule.Warning(null, Today).ShouldBeNull();
}
CS
cat > docs/tareas/SCRUM-91/plan.md <<'MD'
# SCRUM-91 · aviso de fecha de factura posterior a hoy — Plan

- **Repos:** SIDAPA
- **Ramas:** `SCRUM-91-aviso-fecha-futura` (SIDAPA)

## Qué pide la tarea

Cuando el sistema lee una factura con fecha posterior a hoy, el Capturador debe ver un aviso para revisarla.

## Criterios de aceptación

1. Una factura leída con fecha de mañana se guarda y queda con el aviso en `avisos_lectura`.
2. Con fecha de hoy, anterior o sin fecha no hay aviso.

## Reparto entre repos

| Cambio | Repo | Por qué ahí |
|---|---|---|
| Regla y aviso | SIDAPA | Es negocio: el reader solo dice qué fecha trae el archivo |

## Archivos que se van a tocar

| Archivo | Nuevo / cambia | Qué se hace |
|---|---|---|
| `SIDAPA.domain/Rules/CustomDeclaration/InvoiceDateRule.cs` | nuevo | La regla |
| `SIDAPA.application/Services/CustomDeclaration/Invoices/InvoiceReadingService.cs` | cambia | Agrega el aviso al leer |

## Pasos

- [x] Regla `InvoiceDateRule` con sus pruebas
- [ ] `InvoiceReadingService` agrega el aviso a `ReadWarnings`, con sus pruebas

## Choques y dependencias con otras tareas

Nada: ninguna rama activa toca la lectura.

## Fuera de alcance

Avisar cuando el Capturador escribe a mano una fecha futura (lo edita él, ya la vio).
MD
cat > docs/tareas/SCRUM-91/handoff.md <<'MD'
# SCRUM-91 · aviso de fecha de factura posterior a hoy — Handoff

**Estado:** En pausa
**Actualizado:** 2026-12-24
**Ramas:** `SCRUM-91-aviso-fecha-futura` (SIDAPA)

## Dónde va

La regla `InvoiceDateRule` está hecha y probada. Todavía nadie la llama.

## Siguiente paso

En `InvoiceReadingService.ReadAsync`, después de armar la factura, agregar `InvoiceDateRule.Warning(...)` a
`invoice.ReadWarnings`. El servicio aún no recibe reloj: hay que inyectar `TimeProvider` (ya está registrado).

## Decisiones tomadas

- "Hoy" es la fecha **de México**, `clock.GetLocalNow()`, no la UTC: a las 7 de la noche en México ya es mañana en UTC y
  una factura con fecha de mañana pasaría sin aviso. Lo pidió el usuario.
- El aviso no bloquea la confirmación.

## Cuidado con

`FixedTimeProvider` de las pruebas usa la zona local de la máquina: fija la zona en la prueba o fallará según dónde corra.

## Para el otro proyecto

Nada: el reader ya manda `invoice_date`.

## Para las tareas que siguen

Nada.

## Cómo comprobarlo

`dotnet test --project test/SIDAPA.domain.test --filter-class "*InvoiceDateRuleTests"`
MD
cat > docs/tareas/SCRUM-91/reporte.md <<'MD'
# SCRUM-91 · aviso de fecha de factura posterior a hoy — Reporte de actividades

## Resumen

_(por llenar)_

## Actividades

| Fecha | Qué se hizo | Commit |
|---|---|---|
| 2026-12-24 | Se abrió la tarea y se escribió el plan | SCRUM-91 agrega la regla de fecha futura |
| 2026-12-24 | Regla `InvoiceDateRule` con 3 pruebas | SCRUM-91 agrega la regla de fecha futura |

## Qué cambió en cada repo

_(por llenar)_

## Criterios de aceptación

| Criterio | Cumple | Evidencia |
|---|---|---|
| _(por llenar)_ | | |

## Verificación

| Comando | Resultado |
|---|---|
| _(por llenar)_ | |

## Lo que quedó pendiente

_(por llenar)_
MD
git add -A 2>/dev/null; git commit -qm "SCRUM-91 agrega la regla de fecha futura"
# Mientras tanto dev avanzo con otra tarea: al cerrar hay que jalarla.
cd "$D/SIDAPA"
printf '\n## Pendientes\n\n- Definir si el aviso por correo lleva liga directa al expediente (SCRUM-88).\n' >> docs/avisos.md
git commit -qam "SCRUM-88 anota pendientes de avisos (#40)"; git push -q origin dev
