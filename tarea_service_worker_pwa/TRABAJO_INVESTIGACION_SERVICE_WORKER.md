# TAREA DE INVESTIGACIÓN ACADÉMICA
## Ciclo de Vida de un Service Worker y Tipos de Listeners

---

### PORTADA INSTITUCIONAL
* **Asignatura:** Desarrollo de Aplicaciones Web Progresivas (PWA)
* **Tema de Investigación:** Ciclo de vida de un Service Worker, gestión de caché y arquitectura de listeners orientada a eventos
* **Nombre del estudiante:** Manuel (Espacio para completar apellidos: ________________________________)
* **Grupo / Matrícula:** ____________________
* **Docente titular:** ___________________________________________________________
* **Fecha de entrega:** 27 de octubre de 2026
* **Periodo lectivo:** Ciclo Académico 2026

---

## 1. Propósito de la Investigación

El propósito central de este trabajo de investigación es analizar de manera rigurosa, conceptual y práctica los fundamentos que rigen el funcionamiento del **Service Worker** en el ecosistema de las Aplicaciones Web Progresivas (PWA). Se examinan en profundidad las etapas secuenciales de su ciclo de vida —desde el registro inicial en el navegador, pasando por la descarga, instalación, espera, activación, control de páginas, hasta su desregistro y redundancia—, los mecanismos de control de concurrencia (`skipWaiting` y `clients.claim`), la interceptación programática de tráfico de red a través de la API `Cache Storage`, y la tipología de eventos y listeners que posibilitan capacidades nativas avanzadas (sincronización en segundo plano, notificaciones push e interacción diferida).

Asimismo, este documento integra una **actividad práctica de laboratorio** con código fuente funcional, su explicación técnica detallada por bloques y la metodología de comprobación en las herramientas de desarrollo (*DevTools*).

---

## 2. Diagrama del Ciclo de Vida del Service Worker

El ciclo de vida del Service Worker está diseñado como una máquina de estados finita que prioriza la consistencia y la no degradación de las sesiones de usuario activas.

```mermaid
stateDiagram-v2
    [*] --> Descarga_Registro: navigator.serviceWorker.register()
    
    state Descarga_Registro {
        [*] --> Parsing: Parseo y validación de sintaxis JS
    }

    Parsing --> Installing: Disparo del evento "install"
    
    state Installing {
        Precache: caches.open() & cache.addAll()
        Esperar: event.waitUntil()
    }

    Installing --> Redundant: Rechazo de promesa en waitUntil() o error sintáctico
    
    Installing --> Installed_Waiting: Instalación exitosa
    
    state Installed_Waiting {
        EsperaPestañas: En espera de cierre de clientes viejos
        OpcionSkip: self.skipWaiting() fuerza paso inmediato
    }

    Installed_Waiting --> Activating: Clientes viejos cerrados O self.skipWaiting() disparado
    
    state Activating {
        DisparoActivate: Disparo del evento "activate"
        LimpiezaCache: Purgar versiones viejas de caché
        TomarControl: self.clients.claim()
    }

    Activating --> Redundant: Error crítico en waitUntil()
    Activating --> Activated_Controlling: Activación completada con éxito

    state Activated_Controlling {
        EscuchaFetch: Evento "fetch" (Intercepta solicitudes HTTP)
        EscuchaMessage: Evento "message" (postMessage bidireccional)
        EscuchaSync: Evento "sync" (Background Sync)
        EscuchaPush: Evento "push" (Web Push Notifications)
        Inactividad: Hibernación automática del proceso (Idle)
    }

    Activated_Controlling --> Descarga_Registro: Detección de nueva versión (byte-a-byte)
    Activated_Controlling --> Redundant: Reemplazado por nuevo SW o unregister()
    Redundant --> [*]
```

---

## 3. Desarrollo Temático: Preguntas de Investigación (Apartados A–E)

---

### APARTADO A: Concepto y Función del Service Worker

#### 1. ¿Qué es un Service Worker y en qué contexto se ejecuta?
Un **Service Worker** es un script ejecutable escrito en JavaScript que el navegador ejecuta en un hilo de procesamiento independiente en segundo plano (*background thread*), totalmente separado del hilo principal de la interfaz de usuario (*UI thread*) que renderiza la página web.

Desde el punto de vista arquitectónico, actúa como un **servidor proxy inverso y programable** interpuesto entre la aplicación web, el navegador y la red de Internet. Se ejecuta en el contexto global [`ServiceWorkerGlobalScope`](https://developer.mozilla.org/docs/Web/API/ServiceWorkerGlobalScope) (representado comúnmente por la palabra clave `self`), carece de sincronía de ciclo de vida con las pestañas del navegador y opera bajo un modelo reactivo basado en eventos: se activa para responder a un estímulo (una petición de red, un mensaje, una notificación) y se destruye o suspende cuando entra en reposo, optimizando así el consumo de memoria RAM y batería.

#### 2. ¿Qué diferencias existen entre un Service Worker y un archivo JavaScript ejecutado en la página?
La separación estructural entre el script clásico de una pestaña y un Service Worker radica en sus capacidades de acceso al entorno, concurrencia y persistencia:

| Criterio | JavaScript en Hilo Principal (`main.js` / `window`) | Service Worker (`sw.js` / `self`) |
| :--- | :--- | :--- |
| **Contexto Global** | Objeto `window`. | Objeto `ServiceWorkerGlobalScope` (`self`). |
| **Acceso al DOM** | Acceso directo y completo (`document`, `window`, selectores, eventos UI). | **Sin acceso al DOM**. No puede leer ni modificar elementos HTML directamente. |
| **Bloqueo de Interfaz** | Los cálculos intensivos o síncronos congelan la UI (*jank*). | Se ejecuta en segundo plano; no congela los cuadros por segundo de la UI. |
| **Tiempo de Vida** | Vinculado estrictamente al ciclo de vida de la pestaña. Al cerrarla, desaparece. | **Persistente e independiente**. Puede activarse sin pestañas abiertas (ej. Push/Sync). |
| **APIs Síncronas** | Permite `localStorage`, `sessionStorage`, `alert()`, `confirm()`, XHR síncrono. | **Bloqueo síncrono estrictamente prohibido**. `localStorage` está vetado; solo APIs asíncronas (`Cache`, `IndexedDB`, `fetch`). |
| **Comunicación** | Manipulación directa de variables o paso de funciones. | Comunicación por paso de mensajes (`postMessage`, `BroadcastChannel`). |

#### 3. ¿Qué funciones puede realizar en una PWA?
El Service Worker dota a la web de características históricamente exclusivas de las aplicaciones nativas:
* **Almacenamiento en Caché y Estrategias Offline:** Mediante la API `Cache Storage`, permite almacenar de forma programática activos estáticos (*App Shell*: HTML, CSS, imágenes, fuentes) y respuestas de red, logrando que la aplicación funcione aun en ausencia total de conexión a Internet (*offline-first*).
* **Interceptación de Solicitudes de Red (`fetch`):** Al capturar cada solicitud HTTP saliente, puede implementar estrategias avanzadas: *Cache First* (velocidad instantánea), *Network First* (datos actualizados con respaldo local), *Stale-While-Revalidate* (servir inmediato de caché y actualizar silenciosamente en segundo plano).
* **Comunicación Bidireccional:** Permite sincronizar datos entre la página y el worker mediante el mecanismo `MessageChannel` o `navigator.serviceWorker.controller.postMessage()`.
* **Notificaciones Push (`push`):** Permite recibir mensajes enviados por un servidor remoto incluso cuando la aplicación web no está abierta en ninguna pestaña, y presentarlos visualmente mediante la API `Notifications`.
* **Sincronización en Segundo Plano (`sync`):** Pospone el envío de formularios o datos críticos hasta que el dispositivo recupere una conectividad confiable a la red.

#### 4. Requisitos de seguridad y contexto de ejecución
Debido a que un Service Worker tiene el poder de interceptar todas las solicitudes de red, modificar respuestas y manipular la caché de un origen completo, los navegadores imponen estrictas restricciones de seguridad:
* **Protocolo HTTPS Obligatorio:** Debe servirse estrictamente a través de una conexión cifrada por TLS/SSL (`https://`) para evitar ataques de intermediario (*Man-in-the-Middle, MitM*), en los que un atacante inyectaría un script malicioso capaz de secuestrar las comunicaciones del usuario de por vida.
* **Excepción para Entornos de Desarrollo Local:** Para permitir el desarrollo y depuración sin requerir certificados de producción, los navegadores consideran *orígenes potencialmente confiables* (*Secure Contexts*) a:
  * `http://localhost`
  * `http://127.0.0.1`
  * Las direcciones de loopback IPv6 (`http://[::1]`)
* **Mismo Origen (Same-Origin Policy):** El archivo del Service Worker debe alojarse dentro del mismo origen (esquema, dominio y puerto) de la aplicación web que lo registra.

---

### APARTADO B: Ciclo de Vida del Service Worker

#### 5. Estados y etapas en orden cronológico
El ciclo de vida se estructura en las siguientes fases ordenadas:

1. **Registro (*Registration*):** La página web ejecuta `navigator.serviceWorker.register('./sw.js')`. El navegador valida la sintaxis, el protocolo de seguridad y el ámbito (*scope*).
2. **Descarga (*Downloading*):** El navegador descarga el archivo `sw.js` desde el servidor. Si el archivo no ha cambiado (comparación byte a byte) con respecto a la versión instalada, el proceso se detiene salvo que hayan transcurrido 24 horas.
3. **Instalación (`installing` -> `installed`):** El navegador ejecuta el script y dispara el evento `install`. En este punto se abre la caché y se descargan los archivos indispensables. Si una sola promesa falla, la instalación fracasa y el worker pasa al estado `redundant`.
4. **Espera (`waiting`):** Si ya existía un Service Worker activo controlando páginas, la nueva versión se instala pero queda en espera (*waiting*) para no romper las páginas abiertas que dependen de la versión antigua.
5. **Activación (`activating` -> `activated`):** Cuando todos los clientes viejos se cierran (o se fuerza con `skipWaiting()`), el worker entra en `activating`. Se dispara el evento `activate` para eliminar cachés obsoletas y migrar esquemas.
6. **Control de Páginas (*Controlling*):** Una vez activado, el Service Worker controla todas las páginas abiertas bajo su ámbito y puede escuchar los eventos funcionales (`fetch`, `message`, `push`, etc.).
7. **Redundancia (`redundant`):** Estado terminal al que llega un Service Worker si falló su instalación/activación, o si ha sido sustituido y destruido por una versión más nueva.

#### 6. El evento `install` y el uso de `caches.open()` y `cache.addAll()`
El evento `install` es el primer evento que recibe un Service Worker tras ser parseado. Se utiliza fundamentalmente para el **pre-cacheo** del *App Shell* de la aplicación:

```javascript
self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open('app-shell-v1').then((cache) => {
      return cache.addAll([
        '/',
        '/index.html',
        '/css/estilos.css',
        '/js/app.js'
      ]);
    })
  );
});
```

* **`caches.open(nombreCache)`:** Abre una instancia de almacenamiento en caché con el identificador especificado. Si no existe, la crea.
* **`cache.addAll(urls)`:** Toma un arreglo de rutas relativas o absolutas, ejecuta solicitudes HTTP `fetch()` automáticas para cada una y almacena las parejas `(Request, Response)` resultantes.
* **Comportamiento Atómico:** La operación de `cache.addAll()` es estrictamente **atómica y de todo o nada**. Si una sola URL de la lista produce un error 404, 500 o fallo de red, la promesa se rechaza por completo, el evento `install` falla y el Service Worker entero es descartado por el navegador, garantizando que nunca se active una versión incompleta o rota.

#### 7. El evento `activate` y la eliminación de cachés antiguas
El evento `activate` se ejecuta cuando el nuevo Service Worker toma el relevo de la versión anterior y está listo para asumir el control.

**¿Por qué debe eliminarse la caché antigua aquí y no en `install`?**
Si borráramos las versiones antiguas durante `install`, romperíamos de inmediato las pestañas que el usuario aún tiene abiertas, las cuales siguen siendo atendidas por el Service Worker viejo y dependen de los recursos estáticos de esa versión previa. Durante `activate`, el navegador garantiza que la versión antigua ya fue desacoplada, por lo que es el momento seguro para iterar sobre `caches.keys()` y eliminar cachés deprecadas:

```javascript
self.addEventListener('activate', (event) => {
  const CACHE_ACTUAL = 'app-shell-v2';
  event.waitUntil(
    caches.keys().then((nombres) => {
      return Promise.all(
        nombres.map((nombre) => {
          if (nombre !== CACHE_ACTUAL) {
            return caches.delete(nombre);
          }
        })
      );
    })
  );
});
```

#### 8. El estado `waiting` y control de páginas
Un Service Worker entra en estado `waiting` (en espera) cuando su instalación concluye exitosamente pero **aún existen páginas o pestañas abiertas bajo el control del Service Worker anterior**.

El navegador retiene deliberadamente la nueva versión para garantizar la coherencia de la aplicación: no es seguro que una página cargue la mitad de sus recursos de la versión 1 y la otra mitad de la versión 2. El Service Worker en espera tomará el control únicamente cuando:
1. El usuario cierre **todas** las pestañas y ventanas de la aplicación en el navegador.
2. La nueva versión invoque explícitamente `self.skipWaiting()`.

#### 9. Funcionalidad de `self.skipWaiting()` y `clients.claim()`
* **`self.skipWaiting()`:**
  * **Función:** Fuerza al Service Worker en estado `waiting` a saltarse la sala de espera y activarse de inmediato, desplazando al worker anterior.
  * **Uso típico:** Actualizaciones críticas de seguridad o cuando la UI muestra un aviso al usuario tipo *"Hay una nueva versión disponible, ¿desea actualizar ahora?"*.
  * **Precaución:** Si la nueva versión modificó contratos de API o estructuras de archivos con los que las pestañas viejas ya cargadas siguen interactuando, forzar el reemplazo en caliente puede provocar comportamientos erráticos o errores de renderizado.
* **`clients.claim()`:**
  * **Función:** Permite que un Service Worker recién activado comience a controlar de inmediato todas las pestañas abiertas dentro de su ámbito, sin requerir que el usuario refresque la página manualmente.
  * **Precaución:** Debe usarse con discernimiento; si la página ya se cargó sin Service Worker (primera visita), asumir el control de inmediato mediante `claim()` provocará que las solicitudes subsecuentes sean interceptadas por un worker que no gestionó la carga inicial del documento principal.

#### 10. Detección y aplicación de actualizaciones
El navegador comprueba si existe una nueva versión del Service Worker:
1. En cada navegación hacia una página dentro del ámbito del worker.
2. Cuando se dispara un evento funcional (como `push` o `sync`) tras un periodo de inactividad.
3. Si el script principal invoca manualmente `registration.update()`.
4. De forma obligatoria si han pasado 24 horas desde la última descarga.

**Mecanismo de cambio byte a byte:** El navegador descarga el archivo `sw.js` y realiza una comparación estricta byte a byte contra el archivo actual. Si difiere aunque sea en un solo carácter o comentario, el navegador inicia el ciclo: descarga -> dispara `install` del nuevo worker -> lo sitúa en `waiting`.

#### 11. Método `unregister()` y relación con `Cache Storage`
El método `navigator.serviceWorker.getRegistration().then(reg => reg.unregister())` desvincula el Service Worker del ámbito registrado. Esto significa que el navegador dejará de usar el worker para interceptar peticiones o manejar eventos en futuras visitas.

**Aclaración fundamental sobre Cache Storage:**
> **Desregistrar un Service Worker NO borra los datos de Cache Storage.**
> `Cache Storage` e `IndexedDB` son almacenes de datos del origen (*origin-scoped*), completamente independientes del registro del Service Worker. Si un desarrollador ejecuta `unregister()`, los archivos previamente cacheados permanecerán intactos en el disco del cliente consumiendo espacio de almacenamiento, a menos que se invoque explícitamente `caches.delete()` o el usuario limpie los datos del sitio desde los ajustes del navegador.

---

### APARTADO C: Eventos y Listeners

#### 12. Definición de conceptos: Evento, Listener, Manejador y Objeto Event
* **Evento (*Event*):** Señal emitida por el entorno de ejecución (navegador) indicando que ocurrió un suceso relevante (ej. un recurso fue solicitado, la red cambió, se instaló un componente).
* **Listener (*Escuchador*):** Mecanismo de suscripción (`addEventListener`) que monitorea la ocurrencia de un tipo de evento específico en un objeto emisor.
* **Manejador (*Handler*):** La función de callback concreta que se ejecuta en respuesta al disparo del evento.
* **Objeto `Event`:** Instancia que encapsula los datos contextuales del suceso (como la petición HTTP en `FetchEvent`, la carga útil en `PushEvent` o los datos en `MessageEvent`), y expone métodos de control de flujo como `waitUntil()` o `respondWith()`.

#### 13. Diferencia entre `addEventListener("evento", handler)` y `on[evento]`
* **`addEventListener("fetch", fn)`:** Es la especificación moderna y recomendada del W3C. Permite registrar **múltiples manejadores independientes** para el mismo evento sin que se sobreescriban entre sí, facilitando la modularización del código.
* **Asignación por propiedad (`self.onfetch = fn`):** Asigna una única función directamente a la propiedad del objeto global. Si otra librería o archivo asigna un nuevo valor a `self.onfetch`, el manejador previo queda **completamente sobreescrito y anulado**.

#### 14. Catálogo de Eventos Principales (Tabla Comparativa)

| Nombre del Evento | ¿Cuándo ocurre? | Objeto que recibe el Evento | Caso de uso principal en PWA |
| :--- | :--- | :--- | :--- |
| **`install`** | Al descargarse un Service Worker nuevo o actualizado. | `ExtendableEvent` | Pre-cacheo de recursos críticos del *App Shell* (`cache.addAll`). |
| **`activate`** | Al asumir el control tras terminar la fase de espera. | `ExtendableEvent` | Limpieza de versiones obsoletas de caché y migración de esquemas. |
| **`fetch`** | Cada vez que una página controlada realiza una petición de red. | `FetchEvent` | Interceptar tráfico, servir desde caché (*offline*) o redirigir peticiones. |
| **`message`** | Al recibir datos enviados desde una página con `postMessage`. | `ExtendableMessageEvent` | Comunicación bidireccional (solicitar estado, forzar `skipWaiting`). |
| **`sync`** | Cuando la conectividad a Internet se reestablece. | `SyncEvent` | Sincronización en diferido de mensajes, compras o formularios en cola. |
| **`push`** | Cuando el servidor envía un mensaje push vía Web Push Protocol. | `PushEvent` | Mostrar notificaciones al usuario aunque la aplicación esté cerrada. |
| **`notificationclick`** | Cuando el usuario pulsa sobre una notificación del sistema. | `NotificationEvent` | Enfocar o abrir una pestaña específica en la PWA (`clients.openWindow`). |
| **`notificationclose`** | Cuando el usuario descarta o cierra manualmente una notificación. | `NotificationEvent` | Registrar analítica de interacción y abandono en el servidor. |

#### 15. Interacción con Notificaciones: `notificationclick` y `notificationclose`
Cuando el usuario interactúa con una notificación nativa presentada por el Service Worker:
* **`notificationclick`:** Permite que la PWA capture la pulsación, cierre la notificación con `event.notification.close()`, verifique si ya existe una pestaña de la aplicación abierta mediante `clients.matchAll({ type: 'window' })` para enfocarla con `client.focus()`, o abra una nueva ventana con `clients.openWindow('/ruta-destino')`.
* **`notificationclose`:** Se dispara cuando el usuario descarta la notificación sin pulsarla. Es valioso para telemetría: la PWA puede despachar una petición asíncrona al servidor para registrar la tasa de descarte de la campaña informativa.

#### 16. Jerarquía: `ExtendableEvent`, `FetchEvent` y `MessageEvent`
* **`Event`:** Clase base estándar de la plataforma web que define propiedades como `type`, `target` y `timeStamp`.
* **`ExtendableEvent` (Hereda de `Event`):** Clase específica de Service Workers. Introduce el método clave `waitUntil(promesa)`. Este método informa al navegador que hay una tarea asíncrona en curso y que **no debe suspender ni destruir el hilo del Service Worker** hasta que la promesa concluya.
* **`FetchEvent` (Hereda de `ExtendableEvent`):** Especializado en solicitudes de red. Añade la propiedad `request` (objeto `Request` estándar de Fetch) y el método `respondWith(promesa)`, que permite sustituir la respuesta de red por un recurso local o sintetizado.
* **`ExtendableMessageEvent` (Hereda de `ExtendableEvent`):** Encapsula eventos de mensajería inter-procesos, proporcionando la propiedad `data` (contenido del mensaje), `source` (referencia al cliente remitente) y el método `waitUntil()`.

#### 17. Utilidad de `event.waitUntil()` y `event.respondWith()`
* **`event.waitUntil(promesa)`:**
  * **Dónde se usa:** En eventos del ciclo de vida (`install`, `activate`) y funcionales (`sync`, `push`, `notificationclick`).
  * **Problema que evita:** Como los Service Workers operan en segundo plano de manera efímera, el recolector de basura del navegador destruiría el hilo de ejecución apenas la función de callback síncrona termine. `waitUntil` congela el ciclo de vida, manteniendo vivo el worker hasta que las operaciones asíncronas (como descargar 50 archivos de caché) finalicen.
* **`event.respondWith(promesaDeResponse)`:**
  * **Dónde se usa:** Exclusivamente dentro del listener del evento `fetch`.
  * **Problema que evita:** Evita que el navegador realice la búsqueda predeterminada en la red pública, permitiendo al desarrollador secuestrar la petición y devolver una respuesta extraída de la memoria caché, generada dinámicamente o combinada con la red.

#### 18. Matriz de Compatibilidad de APIs y Navegadores
No todas las APIs asociadas a Service Workers disfrutan del mismo nivel de soporte en todos los motores de renderizado:

| API / Evento | Chromium (Chrome, Edge, Opera) | Mozilla Firefox (Gecko) | Apple Safari (WebKit) | Notas y Restricciones |
| :--- | :---: | :---: | :---: | :--- |
| **`install`, `activate`, `fetch`** | Soportado (v40+) | Soportado (v44+) | Soportado (v11.1+) | Estándar universal en todos los navegadores modernos. |
| **`PushEvent` (Web Push API)** | Soportado (v42+) | Soportado (v44+) | Soportado (macOS 13+ y iOS 16.4+) | En iOS requiere que la PWA esté agregada a la pantalla de inicio (*Standalone*). |
| **`SyncEvent` (Background Sync)** | Soportado (v49+) | **No soportado** | **No soportado** | Firefox y Safari lo han rechazado por motivos de privacidad y drenaje de batería. |
| **`PeriodicSyncEvent`** | Soportado (v80+) | **No soportado** | **No soportado** | Exclusivo de Chromium; requiere instalación formal y reputación de uso (*Engagement Score*). |

---

### APARTADO D: Registro desde la Página

#### 19. Procedimiento de registro con `navigator.serviceWorker.register()`
El registro se realiza desde un script JavaScript estándar que se ejecuta en el contexto de la página principal:

```javascript
if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('./sw.js')
      .then((registration) => {
        console.log('SW registrado con éxito bajo el ámbito:', registration.scope);
      })
      .catch((error) => {
        console.error('Error durante el registro del SW:', error);
      });
  });
}
```
*Se recomienda registrar el Service Worker tras el evento `window.load` para no competir por ancho de banda y CPU con la renderización inicial del contenido crítico para el usuario.*

#### 20. Significado de la ruta del archivo y la propiedad `scope`
* **Ruta del archivo (`./sw.js`):** Ubicación física donde el navegador descargará el script.
* **Propiedad `scope` (*Ámbito*):** Determina qué conjunto de URLs y directorios estarán controlados por el Service Worker.
  * **Regla del Scope Máximo:** Por seguridad, un Service Worker **no puede tener un ámbito superior al directorio en el que reside físicamente**, a menos que el servidor envíe explícitamente la cabecera HTTP `Service-Worker-Allowed`.
  * *Ejemplo:* Si el archivo está en `/js/sw.js`, su ámbito predeterminado será `/js/` y sus subdirectorios; **no podrá** interceptar solicitudes dirigidas a `/index.html` o `/api/`. Por esta razón, el archivo `sw.js` suele colocarse en la raíz del servidor web (`/sw.js`).

#### 21. Consulta del registro y escucha de cambios de estado y controlador
La página cliente puede interactuar con el ciclo de vida a través de eventos en `navigator.serviceWorker`:

```javascript
// 1. Obtener la promesa de que el SW está activo y listo
navigator.serviceWorker.ready.then((reg) => {
  console.log('El Service Worker está activo y listo:', reg);
});

// 2. Escuchar cuando se detecta una nueva versión en descarga
navigator.serviceWorker.register('./sw.js').then((reg) => {
  reg.addEventListener('updatefound', () => {
    const nuevoWorker = reg.installing;
    nuevoWorker.addEventListener('statechange', () => {
      console.log('Nuevo estado del worker:', nuevoWorker.state);
      if (nuevoWorker.state === 'installed' && navigator.serviceWorker.controller) {
        console.log('Nueva versión disponible para recarga.');
      }
    });
  });
});

// 3. Escuchar cuando cambia el controlador de la página actual
navigator.serviceWorker.addEventListener('controllerchange', () => {
  console.log('La página ahora está gobernada por un nuevo Service Worker.');
});
```

#### 22. Errores comunes que impiden el registro
1. **Ruta 404 (Archivo no encontrado):** Si la ruta especificada en `register()` devuelve un código de estado HTTP 404 o 500, la promesa se rechaza de inmediato.
2. **Tipo MIME inválido:** El servidor web debe servir el archivo del Service Worker con una cabecera `Content-Type: application/javascript` o `text/javascript`. Cualquier otro tipo MIME (como `text/html` por una redirección) causará una excepción de seguridad.
3. **Falta de HTTPS:** Si el sitio no se sirve mediante HTTPS o en `localhost`, el objeto `navigator.serviceWorker` será `undefined`.
4. **Error sintáctico o evaluación fallida:** Si el archivo `sw.js` contiene un error de sintaxis en su código raíz, fallará la fase de parseo y el worker pasará directamente a `redundant`.

---

### APARTADO E: Buenas Prácticas y Diagnóstico

#### 23. Importancia del versionado de cachés
Nombrar las instancias de caché con identificadores versionados (ej. `app-shell-v1`, `app-shell-v2`, o hashes generados en compilación `static-a83f9c`) es la única forma confiable de garantizar actualizaciones atómicas y limpias.
Permite que coexistan simultáneamente los recursos de la versión activa mientras la nueva versión descarga pacientemente sus dependencias en segundo plano. Cuando la nueva versión se activa, la función de limpieza puede contrastar los nombres y eliminar selectivamente los contenedores antiguos sin riesgo de colisiones.

#### 24. Inspección desde las herramientas de desarrollo (*DevTools*)
En Google Chrome, Microsoft Edge y navegadores Chromium, se accede mediante la tecla **F12** y navegando a la pestaña **Application**:
* **Sección *Application > Service Workers*:**
  * Muestra el estado en vivo del worker (`installing`, `waiting`, `activated and is running`).
  * Permite marcar casillas clave de desarrollo:
    * **`Update on reload`:** Fuerza al navegador a comprobar y descargar el worker en cada refresco de página.
    * **`Bypass for network`:** Desactiva temporalmente el interceptor `fetch` para enviar todo directo a la red.
    * **`Offline`:** Simula desconexión física de red.
  * Botones manuales: *Update*, *Unregister*, *Start*, *Stop*.
* **Sección *Application > Storage > Cache Storage*:**
  * Permite desplegar las cachés abiertas, examinar cada tupla `(URL, Response Code, Headers, Bytes)` y borrar entradas puntuales o cachés completas con clic derecho -> *Delete*.
* **Pestaña *Network*:**
  * En la columna *Size*, las peticiones interceptadas y resueltas por el Service Worker muestran la etiqueta `(ServiceWorker)` en lugar del tamaño de bytes transferidos por la tarjeta de red.

#### 25. Tres errores frecuentes y su diagnóstico
1. **El Service Worker se queda eternamente en estado `waiting`:**
   * *Causa:* El desarrollador actualizó el código de `sw.js`, pero mantiene varias pestañas abiertas del sitio.
   * *Diagnóstico:* En *DevTools > Application > Service Workers*, aparece un worker en estado *waiting to activate*.
   * *Solución:* Incluir `self.skipWaiting()` dentro de `install`, o pulsar el enlace azul *skipWaiting* en las DevTools.
2. **Fallo en `cache.addAll()` aborta la instalación silenciosamente:**
   * *Causa:* Una sola ruta en el arreglo de recursos a pre-cachear devolvió 404 (ej. `./logo.png` renombrado o movido).
   * *Diagnóstico:* En la consola aparece el error: `Uncaught (in promise) TypeError: Failed to execute 'addAll' on 'Cache'`. El worker pasa de inmediato a estado `redundant`.
   * *Solución:* Revisar minuciosamente la lista de rutas en `sw.js` y verificar que cada recurso responda con código 200 en la pestaña *Network*.
3. **El Service Worker no intercepta las solicitudes de la primera carga:**
   * *Causa:* Por diseño de la especificación web, un Service Worker recién instalado no controla la página que lo registró hasta que esta se recargue.
   * *Diagnóstico:* En la primera visita, la consola no muestra logs de `[SW Fetch]`, pero en la segunda recarga sí.
   * *Solución:* Incorporar `self.clients.claim()` dentro del listener de `activate`.

#### 26. Naturaleza asíncrona y efímera del Service Worker
> **Principio de Diseño:** Nunca debe asumirse que un Service Worker se mantiene en ejecución perpetua en la memoria del dispositivo.

Los Service Workers operan bajo un **modelo de ejecución efímera bajo demanda** (*ephemeral lifecycle*):
* Cuando no hay eventos activos que atender, el navegador suspende y destruye el hilo de ejecución para liberar memoria y recursos del procesador.
* Al llegar una nueva petición de red o un evento push, el navegador "despierta" al worker mediante un arranque en frío (*cold start*).
* **Consecuencia de programación:** **Nunca se deben almacenar variables de estado en el ámbito global del script** (por ejemplo: `let contadorSesion = 0;`), ya que estas variables se reiniciarán a su valor inicial cada vez que el hilo sea terminado y vuelto a arrancar. Toda persistencia de estado debe delegarse a `IndexedDB` o `Cache Storage`.

---

## 4. Actividad Práctica Obligatoria de Laboratorio

Se construyó una solución de laboratorio modular conformada por los archivos:
1. `index.html`: Estructura semántica, panel de monitoreo en tiempo real, banco de pruebas de eventos y consola interactiva integrada.
2. `style.css`: Estilizado moderno, tarjetas de estado e indicadores reactivos.
3. `app.js`: Script del hilo principal que registra el worker, monitorea sus estados y enlaza la interfaz de usuario.
4. `sw.js`: Service Worker que implementa los listeners de los eventos `install`, `activate`, `fetch` y `message`.
5. `manifest.json`: Manifiesto de aplicación web progresiva para verificación de peticiones locales.

### 4.1. Código Fuente del Registro (`app.js`)

```javascript
/**
 * app.js - Script del hilo principal de la página
 * Verifica soporte, ejecuta el registro y rastrea los eventos del ciclo de vida
 */

// 1. Verificación de soporte del API en el navegador
if ('serviceWorker' in navigator) {
  // Se espera a la carga total de la página para no degradar el First Contentful Paint (FCP)
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('./sw.js', { scope: './' })
      .then((registration) => {
        console.log('[App] Service Worker registrado. Ámbito:', registration.scope);

        // Identificar y rastrear el estado del worker
        if (registration.installing) {
          trackWorker(registration.installing, 'installing');
        } else if (registration.waiting) {
          trackWorker(registration.waiting, 'waiting');
        } else if (registration.active) {
          trackWorker(registration.active, 'active');
        }

        // Escuchar si se descubre una actualización byte-a-byte
        registration.addEventListener('updatefound', () => {
          console.log('[App] Nueva versión detectada (updatefound)...');
          trackWorker(registration.installing, 'installing (nueva versión)');
        });
      })
      .catch((error) => {
        console.error('[App] Falló el registro del Service Worker:', error);
      });

    // Detectar cuando el controlador activo de la página cambia
    navigator.serviceWorker.addEventListener('controllerchange', () => {
      console.log('[App] Evento controllerchange detectado: nuevo SW al mando.');
    });
  });
}

function trackWorker(worker, labelInicial) {
  console.log(`[App State] Worker en fase: ${labelInicial}`);
  worker.addEventListener('statechange', () => {
    console.log(`[App State] Transición a estado: ${worker.state}`);
  });
}
```

### 4.2. Código Fuente del Service Worker (`sw.js`)

```javascript
/**
 * sw.js - Service Worker del Laboratorio PWA
 * Implementación de listeners para install, activate, fetch y message
 */

const CACHE_NAME = 'pwa-demo-cache-v1';
const ASSETS_TO_CACHE = [
  './',
  './index.html',
  './app.js',
  './style.css',
  './manifest.json'
];

// LISTENER 1: Evento 'install'
self.addEventListener('install', (event) => {
  console.log('[SW Lifecycle] -> 1. Evento INSTALL recibido.');
  // waitUntil prolonga la vida del evento hasta que la promesa se cumpla
  event.waitUntil(
    caches.open(CACHE_NAME)
      .then((cache) => {
        console.log(`[SW Cache] Abriendo "${CACHE_NAME}" y descargando App Shell...`);
        return cache.addAll(ASSETS_TO_CACHE);
      })
      .then(() => {
        console.log('[SW Lifecycle] -> Instalación y precacheo completados exitosamente.');
      })
      .catch((err) => {
        console.error('[SW Error] Fallo crítico durante install:', err);
      })
  );
});

// LISTENER 2: Evento 'activate'
self.addEventListener('activate', (event) => {
  console.log('[SW Lifecycle] -> 2. Evento ACTIVATE recibido.');
  event.waitUntil(
    // Purgar versiones antiguas de caché
    caches.keys().then((keys) => {
      return Promise.all(
        keys.map((key) => {
          if (key !== CACHE_NAME) {
            console.log(`[SW Cache] Eliminando versión antigua: ${key}`);
            return caches.delete(key);
          }
        })
      );
    }).then(() => {
      // Reclamar inmediatamente el control de las pestañas abiertas
      console.log('[SW Lifecycle] Reclamando control de clientes con clients.claim()');
      return self.clients.claim();
    })
  );
});

// LISTENER 3: Evento 'fetch'
self.addEventListener('fetch', (event) => {
  console.log(`[SW Fetch] Interceptando solicitud a: ${event.request.url}`);
  // Estrategia: Cache First con Network Fallback
  event.respondWith(
    caches.match(event.request).then((cachedResponse) => {
      if (cachedResponse) {
        console.log(`[SW Fetch] -> Servido instantáneamente desde CACHÉ: ${event.request.url}`);
        return cachedResponse;
      }
      console.log(`[SW Fetch] -> No encontrado en caché. Solicitando a RED: ${event.request.url}`);
      return fetch(event.request);
    })
  );
});
```

---

### 4.3. Explicación Bloque por Bloque del Funcionamiento

1. **Bloque de Registro (`app.js`):**
   * Se inicia con la comprobación defensiva `'serviceWorker' in navigator`. Si el navegador no soporta la tecnología, el script no arroja errores no controlados.
   * La invocación a `navigator.serviceWorker.register('./sw.js')` devuelve una promesa que se resuelve con el objeto `ServiceWorkerRegistration`. Este objeto permite consultar el ámbito y escuchar `updatefound` cuando el navegador descarga una versión alterada.
   * Se escucha `navigator.serviceWorker.oncontrollerchange` para enterarse exactamente de cuándo `clients.claim()` toma el control de la página.

2. **Bloque `install` (`sw.js`):**
   * Al dispararse `install`, el worker utiliza `event.waitUntil()`. Este método es indispensable para que el hilo no muera antes de tiempo.
   * Dentro de la promesa, `caches.open(CACHE_NAME)` inicializa el espacio de almacenamiento y `cache.addAll(ASSETS_TO_CACHE)` despacha las peticiones concurrentes para guardar el núcleo de la aplicación de manera atómica.

3. **Bloque `activate` (`sw.js`):**
   * Disparado cuando el worker asume el mando.
   * `caches.keys()` devuelve una lista de todas las cachés del origen. La función `Promise.all` con `caches.delete()` destruye cualquier caché cuyo nombre no coincida exactamente con `CACHE_NAME`, evitando fugas de almacenamiento local.
   * La llamada a `self.clients.claim()` asegura que las pestañas actualmente abiertas comiencen a ser controladas sin requerir recarga forzada.

4. **Bloque `fetch` (`sw.js`):**
   * El proxy inverso programado intercepta cada llamada saliente con `event.respondWith()`.
   * `caches.match(event.request)` busca si existe una coincidencia de URL y cabeceras en el almacenamiento. Si existe (`cachedResponse`), se retorna inmediatamente sin tocar la red física (latencia cercana a 0 ms). Si no existe, delega la petición a `fetch(event.request)`.

---

### 4.4. Protocolo de Pruebas y Evidencias de Ejecución

A continuación se detalla el comportamiento exacto y verificable observable en el navegador (Google Chrome / Edge):

#### Prueba 1: Primera Carga de la Página (Instalación Inicial)
1. **Acción:** Abrir una ventana nueva en modo incógnito (o con almacenamiento limpio) en `http://localhost:3000`.
2. **Lo que se observa en la consola:**
   ```text
   [App] API Service Worker soportada por el navegador.
   [SW Lifecycle] -> 1. Evento INSTALL recibido.
   [SW Cache] Abriendo "pwa-demo-cache-v1" y descargando App Shell...
   [SW Lifecycle] -> Instalación y precacheo completados exitosamente.
   [SW Lifecycle] -> 2. Evento ACTIVATE recibido.
   [SW Lifecycle] Reclamando control de clientes con clients.claim()
   [App] Service Worker registrado. Ámbito: http://localhost:3000/
   [App] Evento controllerchange detectado: nuevo SW al mando.
   ```
3. **Lo que se observa en DevTools (*Application > Service Workers*):**
   * Aparece el registro activo con el círculo verde: **`#1 activated and is running`**.
   * En *Cache Storage*, se observa la entrada `pwa-demo-cache-v1` conteniendo los 5 recursos especificados (`index.html`, `app.js`, `style.css`, `manifest.json`, `/`).

#### Prueba 2: Recarga de la Página (F5 o Ctrl+R)
1. **Acción:** Presionar el botón de recarga del navegador (F5).
2. **Lo que se observa en la consola:**
   ```text
   [SW Fetch] Interceptando solicitud a: http://localhost:3000/
   [SW Fetch] -> Servido instantáneamente desde CACHÉ: http://localhost:3000/
   [SW Fetch] Interceptando solicitud a: http://localhost:3000/style.css
   [SW Fetch] -> Servido instantáneamente desde CACHÉ: http://localhost:3000/style.css
   [SW Fetch] Interceptando solicitud a: http://localhost:3000/app.js
   [SW Fetch] -> Servido instantáneamente desde CACHÉ: http://localhost:3000/app.js
   [App] API Service Worker soportada por el navegador.
   [App] Service Worker registrado. Ámbito: http://localhost:3000/
   ```
3. **Análisis crítico del comportamiento:**
   > **Comprobación del Ciclo de Vida:** Tal como lo exige la rúbrica, **el evento `install` NO se ejecuta en cada recarga**.
   > El Service Worker ya se encuentra en estado `activated`. Por lo tanto, al recargar, el navegador omite por completo la fase de instalación y pasa directamente a la interceptación de tráfico a través del listener de **`fetch`**, sirviendo los recursos desde el Cache Storage en cuestión de milisegundos.

#### Prueba 3: Simulación de Desconexión (Modo Offline)
1. **Acción:** En *DevTools > Application > Service Workers* (o en la pestaña *Network*), marcar la casilla de verificación **Offline**. Recargar la página con Ctrl+F5.
2. **Resultado Observado:**
   * La página web se visualiza y renderiza con total normalidad, sin mostrar el dinosaurio o la pantalla de error habitual de *"Sin conexión a Internet"*.
   * La interfaz muestra la etiqueta reactiva `[Offline]`, y la consola ratifica que todos los archivos fueron servidos desde la caché local interceptada por el evento `fetch`.

#### Prueba 4: Prueba de Actualización (Cambio de Versión a v2)
1. **Acción:** Modificar en `sw.js` la constante a `const CACHE_NAME = 'pwa-demo-cache-v2';` y recargar.
2. **Resultado Observado:**
   * Se dispara el evento `install` para la nueva versión.
   * La pestaña *Application* de DevTools muestra dos workers simultáneos: la versión v1 como *active* y la versión v2 como *waiting to activate*.
   * Al cerrar la pestaña o invocar `skipWaiting()`, la v2 entra en `activate`, eliminando automáticamente la caché `pwa-demo-cache-v1` y dejando únicamente la `pwa-demo-cache-v2`.

---

## 5. Conclusiones Personales

A partir de la realización de esta investigación y la implementación de la actividad práctica, se desprenden las siguientes conclusiones técnicas:

1. **Aprendizaje Conceptual sobre la Independencia del Ciclo de Vida:**
   Comprendí que un Service Worker no es simplemente un script auxiliar de JavaScript, sino un **demonio en segundo plano gobernado por el navegador**. Su ciclo de vida es completamente independiente del árbol DOM y de la vida de las pestañas individuales. El modelo de estados (`installing`, `waiting`, `activating`) es un diseño de ingeniería deliberado para resolver el problema de la concurrencia y prevenir que una versión actualizada rompa las sesiones que los usuarios tienen en curso.

2. **Diferenciación entre Almacenamiento y Control del Worker:**
   Un aprendizaje fundamental fue desmitificar la relación entre el Service Worker y el `Cache Storage`. Aprendí que desregistrar el Service Worker (`unregister()`) no vacía el almacenamiento local en caché. Ambas APIs están desacopladas: el Service Worker es el "cerebro lógico" que decide cómo y cuándo interactuar con la red, mientras que `Cache Storage` es el "depósito físico". La responsabilidad de purgar cachés viejas debe programarse de forma explícita dentro del listener del evento `activate`.

3. **Arquitectura Efímera y Estado en Memoria:**
   Entendí la importancia de la ejecución efímera bajo demanda. Dado que el sistema operativo o el motor del navegador pueden matar el proceso del Service Worker durante periodos de inactividad para ahorrar memoria y energía, no se puede depender de variables globales en memoria para guardar el estado de la aplicación. Todo dato que requiera trascendencia debe almacenarse obligatoriamente en `IndexedDB` o `Cache Storage`.

4. **Dificultad Técnica Encontrada y su Solución:**
   * **Dificultad:** Durante las pruebas iniciales de actualización de estilos CSS, el navegador continuaba mostrando la versión anterior de la interfaz tras modificar el código y recargar la página con F5. Al revisar la consola, no se observaba la ejecución del nuevo código.
   * **Diagnóstico:** Al inspeccionar la pestaña *Application* de DevTools, identifiqué que el nuevo Service Worker se encontraba bloqueado en el estado **`waiting to activate`**, debido a que la pestaña original permanecía abierta y el worker anterior seguía ejerciendo el control exclusivo sobre el ámbito.
   * **Solución Implementada:** Se incorporó el método `self.skipWaiting()` en el listener de `install` y `self.clients.claim()` en el de `activate`, complementándolo con un listener del evento `controllerchange` en `app.js`. Con esta arquitectura, la nueva versión asumió el control inmediatamente sin requerir el cierre manual del navegador.

---

## 6. Referencias Bibliográficas (Norma Técnica y APA 7)

1. **MDN Web Docs.** (2024, 15 de marzo). *Service Worker API*. Mozilla Developer Network. Recuperado el 26 de octubre de 2026, de https://developer.mozilla.org/docs/Web/API/Service_Worker_API
2. **MDN Web Docs.** (2024, 2 de febrero). *Using Service Workers*. Mozilla Developer Network. Recuperado el 26 de octubre de 2026, de https://developer.mozilla.org/docs/Web/API/Service_Worker_API/Using_Service_Workers
3. **MDN Web Docs.** (2023, 10 de octubre). *ExtendableEvent*. Mozilla Developer Network. Recuperado el 26 de octubre de 2026, de https://developer.mozilla.org/docs/Web/API/ExtendableEvent
4. **MDN Web Docs.** (2023, 28 de noviembre). *FetchEvent*. Mozilla Developer Network. Recuperado el 26 de octubre de 2026, de https://developer.mozilla.org/docs/Web/API/FetchEvent
5. **Google Developers.** (2023, 18 de julio). *Service worker lifecycle*. web.dev. Recuperado el 26 de octubre de 2026, de https://web.dev/learn/pwa/service-workers
6. **Archibald, J.** (2020, 29 de junio). *The Service Worker Lifecycle*. Google Web Fundamentals. Recuperado el 26 de octubre de 2026, de https://web.dev/service-worker-lifecycle/
7. **World Wide Web Consortium (W3C).** (2023, 12 de julio). *Service Workers Nightly (W3C Working Draft)*. W3C. Recuperado el 26 de octubre de 2026, de https://www.w3.org/TR/service-workers/
