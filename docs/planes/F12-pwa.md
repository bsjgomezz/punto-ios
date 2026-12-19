# Fase 12 — App instalable, indicador de conexión y stock sin internet

Estado: plan aprobado por el dueño (19/12/2026). Reemplaza el alcance original de la Fase 12 del ROADMAP.

## Decisiones del dueño

- **Nada se carga sin internet.** No hay cola de operaciones, sincronización ni conflictos. Se descartan S36, S37 y S38 del ROADMAP.
- Sin conexión, lo único que funciona es **ver el stock** (accesorios y repuestos), solo lectura, con la última lista vista.
- Ícono: **opción A** (celular neón inclinado) en la pantalla de inicio y el ícono de instalación; **opción B** (la i con punto neón) solo en la pestaña del navegador.
- Logo de marca: opción A junto a "Punto.iOS" ("Punto." blanco, "iOS" en degradé). Lienzo de diseño: https://claude.ai/artifact/EUDiknNiNUvx3yEK8VvFyc

## Archivos de ícono (ya están en el repo)

| Archivo | Uso |
|---|---|
| `docs/marca/logo-a.svg` | Logo A con esquinas redondeadas (web, redes) |
| `docs/marca/icono-a-cuadrado.svg` | Fuente de los PNG de instalación (cuadrado lleno, sin esquinas) |
| `docs/marca/icono-a-maskable.svg` | Fuente del PNG maskable (dibujo achicado al 76 % para la zona segura de Android) |
| `docs/marca/favicon-b.svg` | Favicon B (fuente) |
| `docs/marca/favicon.ico` | Favicon B en 16, 32 y 48 px |
| `frontend/public/icons/icon-192.png`, `icon-512.png` | Manifest, `purpose: "any"` |
| `frontend/public/icons/icon-maskable-512.png` | Manifest, `purpose: "maskable"` |
| `frontend/public/icons/apple-touch-icon.png` | iPhone/iPad (180 px; iOS redondea solo) |
| `frontend/public/icons/favicon-32.png` | Favicon PNG de respaldo |

Colores: fondo `#07060d`, degradé de marca `#b46cff → #3b82f6 → #2ee59d`, pantalla `#38d6f5 → #5b4bff → #b46cff → #f4a6f0`.

## Reglas para quien implemente

- **Sin dependencias nuevas** (nada de next-pwa ni serwist): el service worker se escribe a mano en `frontend/public/sw.js`. Si algo parece necesitar una, parar y preguntar.
- No tocar el backend salvo que se indique.
- No tocar `.env` ni `.env.local`.
- Textos en español rioplatense, cortos y claros.
- Al terminar cada sesión: `npm run lint`, `npx tsc --noEmit`, `npm test`, `npm run build` en `frontend`, todo en verde.

## S35a — Manifest e íconos

1. Crear `frontend/src/app/manifest.ts` (Metadata Route de Next):
   - `name: "Punto iOS"`, `short_name: "Punto iOS"`, `description` = la de `layout.tsx`.
   - `start_url: "/panel"`, `scope: "/"`, `display: "standalone"`, `lang: "es"`.
   - `background_color: "#07060d"`, `theme_color: "#07060d"`.
   - `icons`: 192 y 512 `any`, 512 `maskable` (rutas `/icons/...`).
2. Reemplazar `frontend/src/app/favicon.ico` por `docs/marca/favicon.ico`. Agregar `frontend/src/app/icon.svg` copiando `docs/marca/favicon-b.svg`.
3. En `layout.tsx`, `metadata`: `icons.apple = "/icons/apple-touch-icon.png"`, `appleWebApp: { capable: true, title: "Punto iOS", statusBarStyle: "black-translucent" }`. Cambiar `viewport.themeColor` a `#07060d`.
4. Prueba: un test de `manifest.ts` que verifique nombre, `start_url`, `display` y los tres íconos.

**Listo cuando:** Chrome (DevTools › Application › Manifest) muestra el manifest sin errores y los íconos; el favicon de la pestaña es la i con punto.

## S35b — Service worker y aviso de versión nueva

1. `frontend/public/sw.js` (JS plano, sin build):
   - `CACHE` con versión (`puntoios-v1`); en `activate` borrar cachés viejos.
   - **`/_next/static/*`, `/icons/*`, fuentes:** cache-first (son archivos con hash).
   - **Navegaciones (HTML) del mismo origen:** network-first; si falla la red, devolver la copia guardada de esa ruta; si no hay copia, `/sin-conexion`.
   - **Nunca cachear:** pedidos a otro origen (el backend en Tailscale), `/seguimiento/*`, `/ingresar`, cualquier método que no sea GET.
   - Precache en `install`: `/sin-conexion` y los íconos.
   - No llamar `skipWaiting()` solo: esperar el mensaje `{ tipo: "ACTUALIZAR" }` del cliente.
2. `frontend/src/app/sin-conexion/page.tsx`: página estática "Sin conexión. Esta pantalla no se guardó para verla sin internet." y un link a Repuestos y Accesorios.
3. `frontend/src/features/pwa/registrar-sw.tsx` (client component, montado en `layout.tsx`):
   - Registra `/sw.js` solo en producción (`process.env.NODE_ENV === "production"`).
   - Si hay un worker `waiting`, muestra un aviso fijo abajo: "Hay una versión nueva de Punto iOS" con botón **Actualizar**. El botón manda `ACTUALIZAR`; al `controllerchange`, recarga una vez.
4. Pruebas: vitest del componente con un `navigator.serviceWorker` simulado (aviso aparece con worker en espera; el botón manda el mensaje).

**Listo cuando:** con `npm run build && npm start`, Chrome ofrece "Instalar app"; después de un build nuevo aparece el aviso de versión y Actualizar recarga con la versión nueva.

## S35c — Indicador de conexión y botones que guardan

Ojo: el backend corre en la notebook del local. Puede haber internet y el servidor estar apagado. Son dos estados distintos.

1. `frontend/src/features/pwa/use-conexion.ts`: hook que devuelve `"en-linea" | "sin-internet" | "sin-servidor"`.
   - `sin-internet`: `navigator.onLine === false` (escuchar `online`/`offline`).
   - `sin-servidor`: hay internet pero `probeEndpoint(API_BASE_URL + "/health")` falla. Consultar al montar, al volver `online`, al volver a la pestaña (`visibilitychange`) y cada 30 s mientras esté en `sin-servidor` (no consultar en loop cuando todo anda).
   - Un `ConexionProvider` en `layout.tsx` para que haya un solo sondeo en toda la app.
2. `frontend/src/features/pwa/aviso-conexion.tsx`: franja fija arriba, visible solo si no está `en-linea`:
   - `sin-internet`: "Sin conexión. Podés ver el stock; para cobrar, abrir o cerrar la caja o cargar gastos esperá a que vuelva internet."
   - `sin-servidor`: "No se puede conectar con el servidor del local. Revisá que la notebook esté prendida."
   - `role="status"`, `aria-live="polite"`. Estilo en `consola.css` siguiendo la consola existente (no agregar colores nuevos fuera de los tokens, salvo los de marca de este plan).
3. `frontend/src/features/pwa/use-puede-guardar.ts`: `true` solo con `"en-linea"`.
4. Desactivar con `disabled` (y un `title` con el motivo) los botones que guardan en todo el panel. Como mínimo: Cobrar en mostrador, Abrir caja, Cerrar caja, Cargar gasto, Registrar retiro, Transferir, Cobrar y entregar (pedidos), Guardar en formularios de reparaciones, clientes, compras, accesorios y repuestos. Buscar todos los `type="submit"` y botones de acción dentro de `features/` y aplicar el hook; si un formulario ya tiene `disabled` por validación, combinar las dos condiciones.
5. Pruebas: vitest del hook (cambia con `offline`/`online`, distingue servidor caído) y de dos pantallas (mostrador y caja) con el botón desactivado sin conexión.

**Listo cuando:** con la red cortada en DevTools aparece la franja y los botones de guardar quedan grises; al volver la red todo se reactiva solo, sin recargar. Con el backend apagado aparece el mensaje del servidor.

## S35d — Ver stock sin internet

1. `frontend/src/features/pwa/copia-stock.ts`: guardar y leer en `localStorage` la última respuesta de `listarAccesorios` para cada sección (accesorios y repuestos), con clave por usuario: `puntoios.stock.<uid>.<seccion>` = `{ guardadoEn: ISO, datos }`. Guardar solo la lista (sin fotos en base64).
2. En `features/accesorios/accesorios-page.tsx` (lo usan Accesorios y Repuestos):
   - Cada carga exitosa guarda la copia.
   - Si la carga falla por red (no `ApiError` con status del servidor) o el estado es `sin-internet`/`sin-servidor`, mostrar la copia en modo solo lectura con un aviso: "Sin conexión: mostrando el stock guardado a las 13:40 del 19/12." Ocultar los botones de crear, editar, movimientos y fotos.
   - Sin copia: "Todavía no hay stock guardado en este equipo. Abrí esta pantalla una vez con internet."
3. **Identidad sin internet:** `features/auth/server-identity.tsx` llama `/api/v1/me`. Sin conexión eso falla y hoy deja afuera al usuario. Guardar el último `UsuarioActual` exitoso por `uid` (`puntoios.me.<uid>`) y, si el pedido falla **por red** (no por 401/403), usar esa copia marcada como `sinConexion: true`. Con esa copia solo se habilitan las pantallas de stock; el resto muestra la página de sin conexión. Un 401/403 real nunca usa la copia.
4. **Privacidad:** al cerrar sesión borrar todas las claves `puntoios.stock.*` y `puntoios.me.*` de ese usuario.
5. El service worker de S35b ya guarda el HTML de `/accesorios` y `/repuestos` cuando se visitan; verificar que abren sin red.
6. Pruebas: vitest de `copia-stock` (guarda, lee, borra al salir) y de `accesorios-page` mostrando la copia con el aviso y sin botones de edición. Un E2E de Playwright con `context.setOffline(true)`: entrar con red a Repuestos, cortar la red, recargar y ver la lista guardada.

**Listo cuando:** con la red cortada, Repuestos y Accesorios muestran la última lista con la hora; nada se puede editar; al cerrar sesión la copia desaparece.

## S35e — Botón "Instalar app" con paso a paso

Pedido del dueño: un botón arriba, cerca de la marca "Punto iOS", que explique cómo instalar la app.

1. Componente `frontend/src/features/pwa/boton-instalar.tsx`, al lado de la marca (`.brand`) en todas las pantallas donde aparece. Si no existe, crear un componente `Marca` y usarlo en todas.
   - Botón chico tipo píldora: ícono de descarga + "Instalar app". `aria-haspopup="dialog"`.
   - No se muestra si la app ya está instalada (`matchMedia("(display-mode: standalone)")` o `navigator.standalone` en iPhone).
2. Al tocarlo abre un diálogo "Instalar Punto iOS" con el ícono A arriba (`/icons/icon-192.png`, 64 px):
   - Si el navegador ofreció `beforeinstallprompt` (Chrome/Edge en Android y PC), botón principal **Instalar ahora**, que llama `prompt()`. Guardar el evento en un provider que lo escuche desde que carga la página.
   - Debajo, tres pestañas: **iPhone**, **Android**, **Computadora**. Se abre en la que corresponde al equipo (por `navigator.userAgent`).
   - iPhone: 1) Abrí esta página en Safari (si estás en Instagram o WhatsApp, tocá ⋯ y "Abrir en Safari"). 2) Tocá el botón Compartir (el cuadrado con la flecha hacia arriba). 3) Bajá y tocá "Agregar a inicio". 4) Tocá "Agregar". El ícono aparece en tu pantalla de inicio.
   - Android: 1) Abrí esta página en Chrome. 2) Tocá los tres puntos ⋮ arriba a la derecha. 3) Tocá "Instalar app" (o "Agregar a la pantalla principal"). 4) Confirmá con "Instalar".
   - Computadora: 1) Abrí esta página en Chrome o Edge. 2) En la barra de direcciones, a la derecha, hacé clic en el ícono de instalar (una pantalla con una flecha). 3) Hacé clic en "Instalar". La app queda en el escritorio y en el menú de inicio.
   - Los pasos son una lista numerada (`<ol>`), con los íconos de Compartir y ⋮ dibujados en SVG en línea.
3. Accesible: foco atrapado en el diálogo, Escape cierra, pestañas con `role="tablist"`.
4. Pruebas: vitest del botón (se oculta instalado; abre el diálogo; pestaña según userAgent; "Instalar ahora" llama `prompt`).

**Listo cuando:** el botón aparece junto a la marca, abre el paso a paso correcto en cada equipo y no aparece cuando la app ya está instalada.

## Orden y estimación

S35a → S35b → S35e → S35c → S35d. Las cinco son solo frontend. Cerrar cada una con commit propio.

## Fuera de alcance

Carga de datos sin internet, cola de pendientes, sincronización, notificaciones push, IndexedDB.
