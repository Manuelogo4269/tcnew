/**
 * ARCHIVO: app.js
 * Lógica del lado del cliente (página web)
 * Registro, monitorización del ciclo de vida y banco de pruebas
 */

// Elementos de la interfaz de usuario
const elSwSupport = document.getElementById('sw-support');
const elSwController = document.getElementById('sw-controller');
const elSwState = document.getElementById('sw-state');
const elSwScope = document.getElementById('sw-scope');
const elNetworkStatus = document.getElementById('network-status');
const elConsoleOutput = document.getElementById('console-output');

const btnFetch = document.getElementById('btn-fetch');
const btnUpdate = document.getElementById('btn-update');
const btnUnregister = document.getElementById('btn-unregister');
const btnClearCache = document.getElementById('btn-clear-cache');
const btnClearLogs = document.getElementById('btn-clear-logs');
const fetchResultBox = document.getElementById('fetch-result-box');
const fetchResultText = document.getElementById('fetch-result-text');

let swRegistration = null;

// Función utilitaria para registrar mensajes en DevTools y en la pantalla
function log(message, type = 'info') {
  const now = new Date();
  const timeStr = now.toLocaleTimeString() + '.' + String(now.getMilliseconds()).padStart(3, '0');
  
  // Consola estándar de DevTools
  if (type === 'err') console.error(`[App] ${message}`);
  else if (type === 'warn') console.warn(`[App] ${message}`);
  else console.log(`[App] ${message}`);

  // Consola visual integrada en la página
  if (elConsoleOutput) {
    const entry = document.createElement('div');
    entry.className = 'log-entry';
    let typeClass = 'log-page';
    if (type === 'sw') typeClass = 'log-sw';
    if (type === 'warn') typeClass = 'log-warn';
    if (type === 'err') typeClass = 'log-err';

    entry.innerHTML = `<span class="log-time">[${timeStr}]</span> <span class="${typeClass}">${message}</span>`;
    elConsoleOutput.appendChild(entry);
    elConsoleOutput.scrollTop = elConsoleOutput.scrollHeight;
  }
}

// Actualizar indicadores visuales de estado
function updateStatusUI() {
  // Estado de conexión a red
  if (navigator.onLine) {
    elNetworkStatus.textContent = 'Online';
    elNetworkStatus.className = 'pill pill-success';
  } else {
    elNetworkStatus.textContent = 'Offline';
    elNetworkStatus.className = 'pill pill-danger';
  }

  // Estado del controlador actual
  if (navigator.serviceWorker && navigator.serviceWorker.controller) {
    elSwController.textContent = 'Controlando esta página';
    elSwController.className = 'pill pill-success';
  } else {
    elSwController.textContent = 'Sin controlador activo';
    elSwController.className = 'pill pill-warning';
  }
}

// -------------------------------------------------------------------------
// REGISTRO DEL SERVICE WORKER (Puntos 19, 20, 21 de la investigación)
// -------------------------------------------------------------------------
function initServiceWorker() {
  // 1. Verificación de compatibilidad en el navegador
  if ('serviceWorker' in navigator) {
    elSwSupport.textContent = 'Compatible (Disponible)';
    elSwSupport.className = 'pill pill-success';
    log('API Service Worker soportada por el navegador.', 'page');

    // 2. Registrar el archivo './sw.js'
    navigator.serviceWorker.register('./sw.js', { scope: './' })
      .then((registration) => {
        swRegistration = registration;
        elSwScope.textContent = registration.scope;
        log(`Service Worker registrado con éxito. Ámbito (Scope): ${registration.scope}`, 'page');

        // Determinar estado actual
        if (registration.installing) {
          trackWorkerState(registration.installing, 'installing');
        } else if (registration.waiting) {
          trackWorkerState(registration.waiting, 'waiting');
        } else if (registration.active) {
          trackWorkerState(registration.active, 'active');
        }

        // 3. Escuchar si se encuentra una nueva versión (actualización)
        registration.addEventListener('updatefound', () => {
          const newWorker = registration.installing;
          log('Se detectó una nueva versión del Service Worker (updatefound).', 'warn');
          if (newWorker) {
            trackWorkerState(newWorker, 'installing (nueva versión)');
          }
        });
      })
      .catch((error) => {
        log(`Error al registrar el Service Worker: ${error.message}`, 'err');
        elSwState.textContent = 'Error de registro';
        elSwState.className = 'pill pill-danger';
      });

    // 4. Escuchar cuando cambie el controlador activo (e.g., tras clients.claim())
    navigator.serviceWorker.addEventListener('controllerchange', () => {
      log('¡El controlador del Service Worker ha cambiado! (controllerchange disparado)', 'sw');
      updateStatusUI();
    });

  } else {
    elSwSupport.textContent = 'No compatible';
    elSwSupport.className = 'pill pill-danger';
    log('Este navegador no soporta Service Workers.', 'err');
  }
}

// Monitorizar transiciones de estado del worker
function trackWorkerState(worker, initialLabel) {
  elSwState.textContent = initialLabel || worker.state;
  elSwState.className = 'pill pill-warning';
  log(`Estado inicial del worker: ${worker.state}`, 'sw');

  worker.addEventListener('statechange', () => {
    log(`Transición de estado del SW: ${worker.state}`, 'sw');
    elSwState.textContent = worker.state;

    if (worker.state === 'activated') {
      elSwState.className = 'pill pill-success';
      updateStatusUI();
    } else if (worker.state === 'redundant') {
      elSwState.className = 'pill pill-danger';
    } else {
      elSwState.className = 'pill pill-warning';
    }
  });
}

// -------------------------------------------------------------------------
// BANCO DE PRUEBAS INTERACTIVO
// -------------------------------------------------------------------------

// Probar evento fetch
btnFetch.addEventListener('click', () => {
  log('Iniciando petición fetch("./manifest.json")...', 'page');
  const startTime = performance.now();

  fetch('./manifest.json')
    .then((res) => {
      const duration = (performance.now() - startTime).toFixed(1);
      return res.json().then(data => ({ data, duration }));
    })
    .then(({ data, duration }) => {
      fetchResultBox.classList.remove('hidden');
      fetchResultText.textContent = `Nombre: "${data.name}" | Tiempo: ${duration}ms | Estado: 200 OK`;
      log(`Petición fetch exitosa en ${duration}ms. Interceptada por el listener fetch del SW.`, 'page');
    })
    .catch((err) => {
      fetchResultBox.classList.remove('hidden');
      fetchResultText.textContent = `Error: ${err.message}`;
      log(`Error en fetch: ${err.message}`, 'err');
    });
});

// Forzar verificación de actualización
btnUpdate.addEventListener('click', () => {
  if (swRegistration) {
    log('Ejecutando registration.update() para comprobar si hay cambios en sw.js...', 'page');
    swRegistration.update()
      .then(() => log('Comprobación de actualización finalizada.', 'page'))
      .catch((err) => log(`Error al actualizar: ${err.message}`, 'err'));
  } else {
    log('No hay registro de Service Worker disponible.', 'warn');
  }
});

// Desregistrar Service Worker
btnUnregister.addEventListener('click', () => {
  if (swRegistration) {
    log('Solicitando unregister() al navegador...', 'warn');
    swRegistration.unregister()
      .then((success) => {
        if (success) {
          log('Service Worker desregistrado correctamente. Recarga la página para aplicar.', 'warn');
          elSwState.textContent = 'Desregistrado';
          elSwState.className = 'pill pill-danger';
        } else {
          log('No se pudo desregistrar el Service Worker.', 'err');
        }
      })
      .catch((err) => log(`Error en unregister: ${err.message}`, 'err'));
  }
});

// Borrar Cache Storage
btnClearCache.addEventListener('click', () => {
  log('Borrando caches mediante caches.keys() y caches.delete()...', 'warn');
  if ('caches' in window) {
    caches.keys().then((names) => {
      return Promise.all(names.map(name => caches.delete(name)));
    }).then(() => {
      log('Cache Storage purgado por completo.', 'page');
      alert('¡Cache Storage limpiado con éxito!');
    }).catch(err => log(`Error al borrar caché: ${err.message}`, 'err'));
  }
});

// Limpiar terminal de logs en pantalla
btnClearLogs.addEventListener('click', () => {
  elConsoleOutput.innerHTML = '';
});

// Detectar cambios en conectividad física
window.addEventListener('online', () => {
  log('Evento del navegador: Conexión recuperada (ONLINE).', 'page');
  updateStatusUI();
});

window.addEventListener('offline', () => {
  log('Evento del navegador: Pérdida de conexión (OFFLINE).', 'warn');
  updateStatusUI();
});

// Inicialización
window.addEventListener('load', () => {
  updateStatusUI();
  initServiceWorker();
});
