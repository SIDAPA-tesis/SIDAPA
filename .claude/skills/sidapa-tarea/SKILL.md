---
name: sidapa-tarea
description: Flujo completo de una tarea de Jira (SCRUM-n) en los dos proyectos hermanos, SIDAPA (.NET) y sidapa-reader (Python). Abre el worktree, escribe el plan, deja handoff y reporte de actividades en docs/tareas/SCRUM-n/, decide qué cambio va en cada repo y al terminar hace push a origin. Úsala siempre que el usuario mencione una tarea o clave SCRUM-n para empezarla, planearla, continuarla, pausarla, pasarla a otra sesión o terminarla ("haz la SCRUM-84", "sigue con la 82", "qué sigue", "ya terminé, súbelo"); cuando pregunte qué hay en curso, qué hacen otras sesiones o si algo choca; y cuando pegue el texto de una historia (HU-xx) para implementarla, aunque no diga "worktree", "plan" ni "handoff".
---

# SIDAPA · de la tarea de Jira al push

Los dos repos son un solo producto: `SIDAPA` y, en la carpeta de al lado, `sidapa-reader`. Varias sesiones de Claude
trabajan a la vez, cada una en su tarea. Este flujo existe para que ninguna pise a otra y para que cualquiera pueda
retomar lo que otra dejó **leyendo archivos, sin haber estado en la conversación**.

El `CLAUDE.md` de cada repo manda sobre esta skill. Para el código: `sidapa-backend`, `sidapa-frontend` y
`sidapa-testing`; en el reader, su propio `CLAUDE.md`.

## Los scripts

Se corren desde cualquier carpeta; encuentran los dos repos solos. `S` = la carpeta `scripts/` de esta skill.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File $S/estado-tareas.ps1                 # qué hay en curso, choques, tareas a medias
powershell -NoProfile -ExecutionPolicy Bypass -File $S/estado-tareas.ps1 -Tarea 84       # una tarea y sus archivos
powershell -NoProfile -ExecutionPolicy Bypass -File $S/nueva-tarea.ps1 -Tarea 84 -Nombre "reporte de facturas" -Repo SIDAPA   # o reader | ambos
powershell -NoProfile -ExecutionPolicy Bypass -File $S/nueva-tarea.ps1 -Tarea 84 -Repo SIDAPA -Continuar
powershell -NoProfile -ExecutionPolicy Bypass -File $S/cerrar-tarea.ps1 -Tarea 84 -SoloRevisar
powershell -NoProfile -ExecutionPolicy Bypass -File $S/cerrar-tarea.ps1 -Tarea 84        # revisa y hace push
```

El tablero se calcula desde git cada vez. No hay un índice de tareas que editar, y no lo crees: todas las ramas lo
tocarían y chocarían en cada merge.

## 1. Entender la tarea

No hay acceso a Jira. El número, el título y los criterios de aceptación los da el usuario. Si falta el número o no
se entiende qué se pide, pregunta una sola vez, todo junto. Los criterios no se inventan: si el usuario no los dio,
redáctalos a partir de lo que pidió y márcalos en el plan como "propuestos".

Una tarea, una rama, un worktree. Si el pedido mezcla dos claves, son dos vueltas de este flujo. Si a mitad del trabajo
aparece algo que no es de la tarea, anótalo en el handoff ("Para las tareas que siguen") en vez de arreglarlo. Un hueco que
abre **tu propio cambio** sí es de la tarea (un aviso nuevo que no se quita al corregir el dato): va en su propio commit y se
le dice al usuario, por si no lo quiere.

## 2. Ver qué hacen las demás

Corre `estado-tareas.ps1` antes de crear nada y lee el handoff de las tareas activas que toquen lo mismo, y el de la
tarea anterior si esta la continúa (`docs/tareas/SCRUM-<n>/handoff.md`, ya en `dev` si se mergeó). Qué hacer con cada aviso:

| Aviso | Qué significa | Qué hacer |
|---|---|---|
| La tarea ya tiene rama | Otra sesión la empezó | Lee su handoff y retómala con `-Continuar`; no abras otra |
| `CHOQUE` | Dos tareas tocan el mismo archivo | Escríbelo en el plan. Si es el mismo método o pantalla, pregunta cuál va primero |
| `MIGRACION` | Dos ramas agregan migraciones | La segunda en mergear la regenera (`sidapa-backend`, `references/ef-core.md`) |
| `A MEDIAS` | Integrada en un repo y no en el otro | Díselo al usuario: `dev` puede estar roto entre repos |
| `CONTRATO` | El `dev` de SIDAPA usa rutas o campos que el `dev` del reader no tiene | Díselo al usuario. No lo arregles aquí si no es tu tarea, pero no des por hecho que esa parte funciona |
| Lo que necesitas sigue sin mergear | Dependes de otra rama | Pregunta si se espera o se apila (`-Desde <rama>`) |

Los worktrees ajenos son de solo lectura: puede haber una sesión escribiendo ahí en este momento.

## 3. Decidir el reparto y abrir el worktree

Decide qué va en cada repo con **`references/reparto-entre-repos.md`** (léelo si la tarea roza la lectura de archivos o
el JSON del reader). Luego corre `nueva-tarea.ps1` con `-Repo SIDAPA`, `reader` o `ambos`. Crea la rama desde
`origin/dev`, el worktree hermano (`../SIDAPA-SCRUM-84`), copia el `.env` y deja las tres plantillas.

Los documentos viven en una sola carpeta: en el repo de la tarea o, si toca los dos, en SIDAPA.

Desde aquí **todo se edita en el worktree**. Si la herramienta `EnterWorktree` está disponible y el worktree es del repo
donde arrancó la sesión, entra con `path`; si no, usa rutas absolutas. Editar el checkout principal por costumbre es el
error más fácil de cometer: ahí puede estar parado el usuario u otra sesión.

## 4. Escribir el plan

Llena `plan.md` después de leer el código que vas a tocar, no antes: la tabla de archivos es lo que otra sesión usa
para saber si choca contigo, así que lleva rutas reales. Ordena los pasos de adentro hacia afuera
(dominio → application → infraestructura → presentation; contrato antes que quien lo consume) y que cada uno sea un
commit que compila. Si cambias un constructor o una firma, busca quién la usa, también en las cuatro carpetas de `test/`. Si
cambia el JSON del reader, el plan lleva un ejemplo del JSON acordado.

**Los documentos son del tamaño de la tarea.** Cambiar una constante cabe en un paso y una línea por sección. No repitas
entre archivos: el plan dice qué, el handoff cómo quedó y qué sigue, el reporte con qué evidencia. Si algo ya está en otro,
"Ver el reporte" basta.

El plan se commitea junto con un primer handoff (`SCRUM-84 agrega el plan de la tarea`): "Dónde va" dice que hay plan y
no hay código, "Siguiente paso" apunta al paso 1 y "Decisiones" lleva las que ya tomaste. Si la sesión se corta en el paso
1, eso es lo único que tendrá la siguiente.

Luego resume el plan al usuario en pocas líneas y sigue. Detente a esperar respuesta solo si hay algo que él debe decidir:
un cambio de contrato, un NuGet o paquete nuevo, una regla de negocio ambigua o apilarse sobre otra rama.

## 5. Implementar y dejar rastro

Cada paso termina con **un solo commit** que lleva el código, sus pruebas y los tres documentos al día: la casilla de
`plan.md`, el renglón de `reporte.md` y el handoff reescrito. Van en el mismo commit porque separados se olvidan, y el
tablero marca `handoff N commits atrasado`. En la columna Commit del reporte basta el mensaje: el hash no existe todavía.

En una tarea de `ambos`, el commit del reader lleva solo código y pruebas; los documentos, que viven en SIDAPA, se ponen al día
en el commit de SIDAPA que sigue, o en uno propio si no hay otro cerca.

Si el plan cambia, corrige el plan: uno que ya no describe el trabajo engaña a quien lo lea.

| Archivo | Responde | Cómo se escribe |
|---|---|---|
| `plan.md` | qué se va a hacer | se corrige cuando cambia |
| `handoff.md` | cómo está **ahora** y qué sigue | se **reescribe**: solo lo vigente |
| `reporte.md` | qué se hizo y con qué evidencia | se le **agrega**: no se borra historia |

Fuera de los commits, actualízalo antes de una pregunta que pueda tardar y al pausar. Las sesiones se cortan sin avisar, y
lo que no está en el archivo se perdió. `**Estado:**` lleva `En curso`, `En pausa`, `Bloqueada: <por qué>` o `Terminada`,
tal cual, porque el tablero lo lee.

El siguiente paso tiene que poder ejecutarlo alguien sin contexto:

- ❌ "Falta terminar el repositorio y probar."
- ✅ "Implementar `InvoiceReportRepository.GetMonthlyAsync` (la interfaz ya está en `Interface/CustomDeclaration/Invoices/`);
  la prueba `GetMonthlyAsync_MesSinFacturas_RegresaVacio` ya está escrita y hoy falla."

Una sección sin nada que decir lleva "Nada." con su motivo si no es obvio. `_(por llenar)_` significa "nadie lo ha
revisado", y con eso la tarea no cierra.

**Compartido entre worktrees.** Todos usan la misma base local (user-secrets), los mismos puertos (5062/7279, 8080, 5432,
8000) y los mismos nombres de contenedor. No corras `dotnet ef database update` ni `docker compose up` desde el worktree:
verifica con las pruebas, que levantan su propia base, o con una base temporal de la tarea (`sidapa-backend`,
`references/ef-core.md`). El reader no trae entorno de Python; créalo en su worktree (`.venv` está ignorado por git):
`python -m venv .venv && .venv/Scripts/python -m pip install -r requirements-dev.txt`.

## 6. Jalar cambios de otras tareas

Cuando otra tarea entra a `dev`, y siempre antes de cerrar:

```bash
git -C <worktree> fetch origin && git -C <worktree> merge origin/dev
```

Merge, no rebase: la rama puede estar publicada. Después compila y prueba de nuevo, porque dos cambios que no chocan en
el texto pueden chocar en el comportamiento. Resuelve los conflictos leyendo el handoff de la otra tarea para conservar
su intención; si no queda claro qué versión gana, pregunta. Los PR se mergean con squash, así que una rama apilada puede
ver como conflicto los cambios de su propia base: gana lo que ya está en `dev`, más lo tuyo.

## 7. Cerrar

1. **Merge de `origin/dev`** (sección 6).
2. **Verifica y anota la salida real** en "Verificación" del reporte. Si algo falló o se omitió (Docker apagado, sin
   Tesseract), se escribe así; no se redondea a "todo bien". `dotnet test` imprime cientos de líneas de log: mándalo a un
   archivo temporal y lee el resumen del final y los fallos.

   | Repo | Comandos |
   |---|---|
   | SIDAPA | `dotnet build SIDAPA.sln` · `dotnet test --solution SIDAPA.sln` · `dotnet ef migrations has-pending-model-changes …` si tocaste persistencia · los checkers de las skills que apliquen |
   | reader | con `.venv/Scripts/python -m`: `ruff check .` · `ruff format --check .` · `mypy app` · `pytest`. Sin Tesseract en el equipo las de OCR se omiten: córrelas en la imagen del reader (`references/reparto-entre-repos.md`, al final) |

3. **Criterios de aceptación** uno por uno con su evidencia (la prueba, la pantalla). Terminada quiere decir probada, en el
   repo y documentada: si la tarea cambió permisos, estatus, contrato o una regla que el equipo consulta, su doc de `docs/`
   y el `CLAUDE.md` van en la misma rama. Un documento que registra una prueba ya hecha no se reescribe: se le agrega una
   nota con la clave de la tarea que cambió la regla.
4. **Qué se queda y qué va al otro proyecto.** Repasa el diff completo con las preguntas de
   `references/reparto-entre-repos.md`. El resultado va en "Para el otro proyecto" del handoff, aunque sea "Nada, porque…".
   Si algo falta allá y es de esta tarea, se hace ahora (`nueva-tarea.ps1 -Repo reader`); si es de otra tarea, deja el
   encargo listo para copiar.
5. **Handoff final** con `**Estado:** Terminada`. Si ya verificaste antes de commitear el último paso, va en ese mismo commit;
   si no, en uno de documentos.
6. `cerrar-tarea.ps1 -SoloRevisar`, corrige lo que marque, y `cerrar-tarea.ps1`. Hace `git push -u origin` de la rama en
   cada repo. Ese push es parte del flujo y no necesita otra confirmación; `--force`, empujar a `dev`/`main` y mergear
   el PR quedan fuera.
7. Dale al usuario la liga del PR que imprime el script (base `dev`; `gh` no está instalado; si no hay liga, rama y base), el título que empieza con
   la clave y, si hay dos PR, **cuál se mergea primero**. Abrir el PR es lo que mueve la tarjeta de Jira.

Los worktrees integrados se borran solo si el usuario lo pide (`git worktree remove <ruta>`, sin `--force`).

## Pausar o pasar a otra sesión

Commit de lo que haya aunque esté a medias (`SCRUM-84 avance: …`; el cuerpo dice qué no compila), handoff al día con
`En pausa`. En esta máquina los worktrees comparten el `.git`, así que las otras sesiones ven el commit sin push. Si
sigue otra persona u otra computadora, ofrécele al usuario publicar la rama.

Quien retoma: `estado-tareas.ps1 -Tarea 84` → handoff → plan → `git log origin/dev..HEAD`, y comprueba que lo que dice
el handoff siga siendo cierto antes de continuar. Si la rama está atrasada, haz el merge de `origin/dev` **al empezar**: el
código nuevo se escribe sobre lo vigente y se verifica una sola vez.
