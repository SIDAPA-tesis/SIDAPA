# Solicitud de documentos al cliente (SCRUM-58 · HU-04) y respuesta del cliente (SCRUM-64 · HU-05)

## HU-04 · Solicitar al cliente (SCRUM-58)

**HU-04 · Pedir documentos faltantes al cliente.** Como Capturador, quiero seleccionar los documentos faltantes,
escribir una nota y enviar la solicitud con un clic. Paso del proceso UPS: 4.6.

### Pantalla

En `GET /Expedientes/Detalle/{id}` (ver `docs/revision-de-expediente.md`), la **Lista de verificación** trae:

- Un **checkbox** en cada renglón **Faltante** o **Con error**, obligatorio u opcional ("No recibido"). Lo que llegó y
  está por revisar (Recibido) o ya está Correcto no se puede pedir. Al abrir la página salen marcados los
  **obligatorios** que faltan o vienen mal, así el caso normal (p. ej. falta el B/L) se envía con un clic.
- Al pie de la tarjeta: **Nota para el cliente** (opcional, máximo 300 caracteres) y el botón **"Solicitar al cliente"**.
  Los checkboxes se unen al formulario con el atributo `form="solicitud-cliente"`: el formulario no envuelve la lista,
  así que no hay formularios anidados ni lista repetida.
- Solo lo ven Capturador y Administrador (política `Capture`) mientras la referencia está **Recibida** o **En revisión**.
- La tarjeta **"Historial de solicitudes al cliente"** muestra un renglón por **envío** (cada clic en "Solicitar al
  cliente"), del más reciente al más antiguo: quién lo pidió y cuándo, la nota y sus documentos, cada uno **Pendiente**
  o **Entregado el …**. El envío dice **Pendiente**, **N de M entregados** o **Entregada**. `ope_solicitud_documento`
  guarda una fila por documento; el envío se rearma en `SolicitudExpedienteViewModel.Agrupar` porque las filas de un
  clic comparten usuario, `fecha_solicitud` y nota (se crean en la misma transacción con la misma hora). En **En espera
  de documentos** la página avisa que la referencia regresa a revisión cuando el cliente entregue el último.

`POST /Expedientes/Solicitar/{id}` (`Capture` + antiforgery) recibe `Solicitados` (uno por checkbox) y `NotaSolicitud`.
El usuario sale del claim `sub`. Si hay un error de negocio, `DomainExceptionFilter` vuelve a pintar **Detalle** (se le
pasa la vista porque la acción se llama distinto) con lo que se marcó y se escribió.

### Qué hace `DocumentRequestService.RequestAsync`

| Paso | Si falla |
|---|---|
| Nota sin espacios sobrantes; vacía = null; > 300 caracteres | `NotesTooLongException`, sin abrir transacción |
| Al menos un documento (los repetidos cuentan una vez) | `NoDocumentsSelectedException`, sin abrir transacción |
| **Transacción** con `SELECT … FOR UPDATE` de la referencia (mismo candado que HU-03 y HU-05) | |
| La referencia está Recibida o En revisión | `ExpedienteNotInReviewException` |
| Cada documento está en la lista de verificación **calculada en el servidor** y está Faltante o Con error (`DocumentRequestRule.EnsureCanRequest`) | `DocumentNotRequestableException` |
| Si estaba Recibida: Recibida → En revisión (bitácora "El Capturador comenzó a revisar el expediente.") | |
| En revisión → **En espera de documentos** (bitácora "Se le pidieron N documentos al cliente.") | Si otro la cambió: `ExpedienteNotInReviewException` |
| Una fila de `ope_solicitud_documento` por documento: `id_capturador` = quien pide, `fecha_solicitud` = ahora (UTC), la misma nota | Rollback de todo |
| Si la referencia no tenía Capturador, queda a nombre de quien pide | |
| **Después del commit:** `NotifyClientAsync` a todos los usuarios activos del cliente (panel + correo) | El correo nunca lanza |

**Registro de quién y cuándo:** cada fila de `ope_solicitud_documento` (`id_capturador`, `fecha_solicitud`) y el
renglón de `ope_bitacora_estatus` del cambio a En espera.

**Aviso al cliente** (`DocumentRequestRule.ClientMessage`): lista exacta, en el orden de la lista de verificación:

```
Necesitamos estos documentos de tu referencia R-000123:
- Documento de Transporte (B/L, Guía Aérea o Carta Porte)
Nota: El B/L no es legible
```

Un aviso no puede pasar de 500 caracteres (`NotificationRule`). Si no cabe con la nota, sale la lista completa y "La
nota del Capturador está en SIDAPA." (la tarjeta "Documentos que te pedimos" la muestra en cada documento). Solo si se
piden casi todos los documentos del catálogo, ni la lista cabe: se cortan los últimos con "- y N más: revisa
«Documentos que te pedimos» en SIDAPA.".

### Pruebas (HU-04)

| Proyecto | Clase |
|---|---|
| domain | `Rules/CaseFile/DocumentRequestRuleTests` (qué se puede pedir, aviso de 500 caracteres) |
| application | `Services/CaseFile/Documents/DocumentRequestServiceRequestTests` |
| infraestructure | `Repositories/CaseFile/Expediente/ExpedienteRepositoryTests` (`GetDetailAsync` trae las solicitudes) |
| presentation | `Controllers/CaseFile/Expediente/ExpedientesControllerTests` (roles, antiforgery, `sub`, re-pintado con lo marcado), `Models/CaseFile/Expediente/ExpedienteDetalleViewModelTests` |

## HU-05 · Subir el documento solicitado (SCRUM-64)

**HU-05 · Subir el documento que me piden.** Como Cliente, quiero que el sistema me avise qué documento falta y me dé
un botón para subir solo ese archivo. Esta tarea cubre la parte técnica: subir el archivo, agregarlo al expediente,
regresar la referencia a **En revisión** y avisar al Capturador.

### Flujo

1. El Capturador pide los documentos desde el detalle del expediente (HU-04, sección siguiente). Eso crea una fila en `ope_solicitud_documento` por documento y la
   referencia pasa a **En espera de documentos**.
2. En **Mis avisos de arribo** el cliente ve la tarjeta **"Documentos que te pedimos"**
   (`SolicitudesPendientesViewComponent`). Cada documento aparece con la nota del Capturador y un botón **Subir**.
3. **Subir** abre `GET /Solicitudes/Subir?requestId={id}`. La página tiene un solo campo de archivo; el tipo de
   documento no se elige, porque lo fija la solicitud.
4. `POST /Solicitudes/Subir` llama a `DocumentRequestService.AttendAsync`:

   | Paso | Dónde | Si falla |
   |---|---|---|
   | Busca la solicitud **junto con el `client_id` del token** | `GetForClientAsync` | `DocumentRequestNotFoundException` (otra empresa no puede ni verla) |
   | Revisa que siga abierta y que la referencia esté En espera | `DocumentRequestRule.EnsureCanAttend` | `DocumentRequestAlreadyAttendedException` / `ReferenciaNotAwaitingDocumentsException` |
   | Valida el archivo y lo sube al bucket | `DocumentService.StoreFileAsync` (fuera de la transacción) | Errores de archivo (SCRUM-50); no se sube nada |
   | **Transacción** (`IUnitOfWork`): `SELECT … FOR UPDATE` de la referencia → inserta `ope_documento` (RECIBIDO) → cierra la solicitud con `UPDATE … WHERE fecha_atencion IS NULL` → si ya no quedan abiertas, `En espera → En revisión` + bitácora | repositorios | Rollback + se borra el archivo del bucket |
   | Aviso al Capturador que pidió el documento (`RequestedByUserId`) | `INotificationService.NotifyUserAsync` (panel + correo) | El correo nunca lanza |

5. El cliente regresa a **Mis avisos** con la confirmación: cuántos documentos faltan, o que la referencia regresó a revisión.

### Reglas de negocio

- La referencia regresa a **En revisión** solo cuando el cliente atiende la **última** solicitud abierta. Con cada
  subida el Capturador recibe un aviso: *"El cliente subió "Lista de empaque" de la referencia R-000123. Falta 1
  documento por recibir."* o *"… Ya no hay documentos pendientes: la referencia regresó a En revisión."*
- Se avisa a quien pidió el documento (`ope_solicitud_documento.id_capturador`). `ope_referencia.id_capturador`
  lo asigna la revisión del expediente (HU-03, `docs/revision-de-expediente.md`) a quien marca el primer documento.
- El documento entra como **RECIBIDO**. El Capturador lo revisa; si también viene mal, la idea es pedirlo de nuevo con
  otra solicitud (HU-04). El documento rechazado anterior se conserva en el expediente.
- El documento nuevo no cuenta para **Expediente completo** (SCRUM-56) hasta que el Capturador lo marque CORRECTO.

### Concurrencia

- **Doble clic / doble envío:** el `UPDATE` condicional deja ganar solo al primero. El segundo recibe
  "Ya recibimos este documento" y su archivo se borra del bucket.
- **Dos documentos distintos subidos al mismo tiempo:** sin candado, cada subida vería abierta la solicitud de la otra
  (todavía sin confirmar), ninguna cambiaría el estatus y la referencia se quedaría en espera para siempre. El
  `FOR UPDATE` sobre la referencia hace que la segunda espere a la primera. Lo prueba
  `DocumentRequestRepositoryTests.DosSubidasAlMismoTiempo_ConCandado_…` con PostgreSQL real; sin el candado, esa prueba falla.
- `ChangeStatusAsync` se une a la transacción abierta si existe (EF no permite anidar transacciones).

### Probarlo a mano (Development)

Con `DEV_USERS_PASSWORD` definido, el seed crea la referencia **`DEMO-HU05`** de la empresa demo, en **En espera de
documentos**, con dos solicitudes abiertas (B/L y lista de empaque) de `capturador@sidapa.local`. El seed solo la crea
si no existe; para repetir la demo, bórrala.

1. Entra como `cliente@sidapa.local` → **Mis avisos de arribo** → tarjeta con 2 documentos.
2. Sube el primero: la referencia sigue En espera y la confirmación dice que falta 1.
3. Sube el segundo: la referencia pasa a **En revisión**.
4. Revisa `sidapa.ope_notificacion` (avisos del capturador) y `sidapa.ope_bitacora_estatus`.

### Pendiente / fuera de alcance

- **Bandeja de avisos en pantalla:** hoy el Capturador recibe el aviso como fila en `ope_notificacion` y por correo;
  todavía no hay pantalla que la muestre.
- Si el proceso se cae entre la subida al bucket y el commit, el archivo queda huérfano (igual que en SCRUM-48).

### Pruebas

| Proyecto | Clase |
|---|---|
| domain | `Rules/CaseFile/DocumentRequestRuleTests` |
| application | `Services/CaseFile/Documents/DocumentRequestServiceTests`, `DocumentServiceTests` (`StoreFileAsync`) |
| infraestructure | `Repositories/CaseFile/Documents/DocumentRequestRepositoryTests` (Testcontainers: cierre condicional, aislamiento por cliente, rollback, carrera) |
| presentation | `Controllers/CaseFile/Documents/SolicitudesControllerTests`, `Models/CaseFile/Documents/SolicitudesViewModelTests` |
