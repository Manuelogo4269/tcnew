/**
 * ARCHIVO: sw.js
 * Service Worker para la Práctica de Laboratorio PWA
 * Asignatura: Desarrollo de Aplicaciones Web Progresivas
 */

// 1. Constantes de versión y recursos a cachear
const CACHE_NAME = 'pwa-demo-cache-v1';
const ASSETS_TO_CACHE = [
  './',
  './index.html',
  './app.js',
  './style.css',
  './manifest.json'
];

/**
 * ----------------------------------------------------
 * EVENTO: install
 * ----------------------------------------------------
 * Se dispara una sola vez cuando el navegador descarga el Service Worker
 * por primera vez o detecta cambios byte a byte respecto a la versión anterior.
 * Ideal para el "pre-cacheo" de recursos críticos (App Shell).
 */
self.addEventListener('install', (event) => {
  console.log('[SW Lifecycle] -> Evento INSTALL disparado.');

  // event.waitUntil() extiende la vida del evento hasta que la promesa se resuelva.
  // Si la promesa se rechaza, el Service Worker entra en estado 'redundant' y se descarta.
  event.waitUntil(
    caches.open(CACHE_NAME)
      .then((cache) => {
        console.log(`[SW Cache] Almacenando en caché precache (${CACHE_NAME})...`);
        return cache.addAll(ASSETS_TO_CACHE);
      })
      .then(() => {
        console.log('[SW Lifecycle] Instalación completada con éxito.');
        // Opcional para forzar avance inmediato:
        // return self.skipWaiting();
      })
      .catch((error) => {
        console.error('[SW Error] Falló el pre-cacheo durante install:', error);
      })
  );
});

/**
 * ----------------------------------------------------
 * EVENTO: activate
 * ----------------------------------------------------
 * Se dispara cuando el Service Worker adquiere el control y ninguna página
 * está ejecutando ya la versión antigua del worker.
 * Es el lugar idóneo para purgar cachés obsoletas y migrar esquemas de datos.
 */
self.addEventListener('activate', (event) => {
  console.log('[SW Lifecycle] -> Evento ACTIVATE disparado.');

  event.waitUntil(
    // 1. Limpieza de versiones viejas de caché
    caches.keys().then((cacheNames) => {
      return Promise.all(
        cacheNames.map((existingCache) => {
          if (existingCache !== CACHE_NAME) {
            console.log(`[SW Cache] Eliminando versión antigua obsoleta: ${existingCache}`);
            return caches.delete(existingCache);
          }
        })
      );
    }).then(() => {
      // 2. clients.claim() toma el control inmediato de todos los clientes (pestañas)
      // dentro de su ámbito sin necesidad de recargar la página.
      console.log('[SW Lifecycle] Tomando control de clientes con clients.claim()');
      return self.clients.claim();
    })
  );
});

/**
 * ----------------------------------------------------
 * EVENTO: fetch
 * ----------------------------------------------------
 * Se dispara cada vez que la página controlada realiza una petición de red
 * (HTML, CSS, JS, imágenes, peticiones fetch() o XMLHttpRequest).
 * Actúa como proxy inverso dentro del navegador.
 */
self.addEventListener('fetch', (event) => {
  const requestUrl = event.request.url;
  console.log(`[SW Fetch] Interceptando solicitud: ${requestUrl}`);

  // event.respondWith() toma el control de la respuesta que recibirá la página.
  event.respondWith(
    caches.match(event.request)
      .then((cachedResponse) => {
        if (cachedResponse) {
          console.log(`[SW Fetch] -> Servido desde CACHE: ${requestUrl}`);
          return cachedResponse;
        }

        console.log(`[SW Fetch] -> Solicitando a RED: ${requestUrl}`);
        return fetch(event.request).catch((err) => {
          console.warn(`[SW Fetch] Fallo de red (posible offline): ${requestUrl}`, err);
          // Si quisiéramos, aquí podríamos devolver una página offline fallback personalizada:
          // return caches.match('./offline.html');
          throw err;
        });
      })
  );
});

/**
 * ----------------------------------------------------
 * EVENTO: message
 * ----------------------------------------------------
 * Permite recibir mensajes directos enviados desde la página cliente
 * mediante navigator.serviceWorker.controller.postMessage().
 */
self.addEventListener('message', (event) => {
  console.log('[SW Message] Mensaje recibido del cliente:', event.data);

  if (event.data && event.data.action === 'SKIP_WAITING') {
    console.log('[SW Message] Ejecutando self.skipWaiting() solicitado por cliente.');
    self.skipWaiting();
  }
});
