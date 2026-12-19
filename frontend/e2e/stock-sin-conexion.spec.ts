import { expect, test, type Page, type Route } from "@playwright/test";

/*
 * F12 (S35d): entrar con red a Repuestos, cortar la red, recargar y ver la lista guardada.
 *
 * El service worker solo se registra en producción: correr contra `npm run build && npm start` (Playwright reusa el
 * servidor que ya esté en el puerto 3000). Con `npm run dev` la prueba se saltea.
 * Firebase y el backend se simulan con page.route: no hace falta internet ni el servidor del local.
 */

const UID = "e2e-tecnico";
const EMAIL = "tecnico@puntoios.com";

const CORS = {
  "access-control-allow-origin": "*",
  "access-control-allow-headers": "*",
  "access-control-allow-methods": "*",
};

const base64url = (texto: string) => Buffer.from(texto).toString("base64url");

/** ID Token con forma de JWT (el SDK de Firebase lee `exp` e `iat`, no verifica la firma). */
function idToken(): string {
  const ahora = Math.floor(Date.now() / 1000);
  const payload = {
    iss: "https://securetoken.google.com/e2e",
    aud: "e2e",
    auth_time: ahora,
    user_id: UID,
    sub: UID,
    iat: ahora,
    exp: ahora + 3600,
    email: EMAIL,
    email_verified: true,
    firebase: { identities: { email: [EMAIL] }, sign_in_provider: "password" },
  };
  return `${base64url(JSON.stringify({ alg: "RS256", typ: "JWT" }))}.${base64url(JSON.stringify(payload))}.firma`;
}

const repuestos = {
  items: [
    {
      id: "r1",
      tipo: "repuesto",
      tipoNombre: "Repuesto",
      nombre: "Pantalla iPhone 13",
      marca: "Incell",
      estado: "publicado",
      portadaFotoId: null,
      cantidadVariantes: 1,
      stockTotal: 4,
      precioDesde: 50000,
      precioHasta: 50000,
      stockBajo: false,
    },
    {
      id: "r2",
      tipo: "repuesto",
      tipoNombre: "Repuesto",
      nombre: "Batería iPhone 11",
      marca: "Original",
      estado: "publicado",
      portadaFotoId: null,
      cantidadVariantes: 1,
      stockTotal: 2,
      precioDesde: 30000,
      precioHasta: 30000,
      stockBajo: false,
    },
  ],
  page: 1,
  pageSize: 20,
  totalCount: 2,
  totalPages: 1,
};

const sesion = { tipo: "personal", nombre: "Tomás", rol: "Técnico", permisos: ["repuestos.ver"] };
const me = { uid: UID, email: EMAIL, emailVerificado: true, nombre: "Tomás", usuarioId: "us1", rol: "Técnico", permisos: ["repuestos.ver"] };

function responder(route: Route, cuerpo: unknown, status = 200) {
  return route.fulfill({ status, contentType: "application/json", headers: CORS, body: JSON.stringify(cuerpo) });
}

async function simularFirebaseYBackend(page: Page) {
  const token = idToken();
  await page.route("**/identitytoolkit.googleapis.com/**", (route) => {
    if (route.request().method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    if (route.request().url().includes("accounts:lookup")) {
      return responder(route, {
        users: [
          {
            localId: UID,
            email: EMAIL,
            emailVerified: true,
            providerUserInfo: [{ providerId: "password", email: EMAIL, federatedId: EMAIL, rawId: EMAIL }],
            lastLoginAt: String(Date.now()),
            createdAt: String(Date.now()),
          },
        ],
      });
    }
    return responder(route, { localId: UID, email: EMAIL, idToken: token, refreshToken: "refresco", expiresIn: "3600", registered: true });
  });

  await page.route(/\/(health|api\/v1\/.*)$|\/api\/v1\/[^?]*\?.*$/, (route) => {
    const request = route.request();
    if (request.method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    const url = request.url();
    if (url.includes("/health")) return route.fulfill({ status: 200, headers: CORS, body: "Healthy" });
    if (url.includes("/api/v1/sesion")) return responder(route, sesion);
    if (url.includes("/api/v1/me")) return responder(route, me);
    if (url.includes("/api/v1/repuestos")) return responder(route, repuestos);
    if (url.includes("/api/v1/notificaciones/no-leidas")) return responder(route, { cantidad: 0 });
    return responder(route, { title: "No simulado" }, 404);
  });
}

test("con la red cortada, Repuestos muestra el stock guardado entero en solo lectura, con búsqueda local", async ({ page, context }) => {
  await simularFirebaseYBackend(page);

  await page.goto("/ingresar?volver=%2Frepuestos");
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();

  await expect(page).toHaveURL(/\/repuestos$/);
  await expect(page.getByRole("link", { name: /Pantalla iPhone 13/ })).toBeVisible();
  // La copia completa del stock se baja en segundo plano después de la carga.
  await expect
    .poll(() => page.evaluate((clave) => localStorage.getItem(clave), `puntoios.stock.${UID}.repuestos`))
    .toContain("Batería iPhone 11");

  const conWorker = await page.evaluate(async () => {
    if (!("serviceWorker" in navigator)) return false;
    const esperar = new Promise<boolean>((resolve) => setTimeout(() => resolve(false), 10_000));
    return Promise.race([navigator.serviceWorker.ready.then(() => true), esperar]);
  });
  test.skip(!conWorker, "El service worker solo se registra en producción (npm run build && npm start).");

  // Con el worker ya activo, una recarga con red guarda el HTML y los archivos de la pantalla.
  await page.reload();
  await expect(page.getByRole("link", { name: /Pantalla iPhone 13/ })).toBeVisible();
  await expect.poll(() => page.evaluate(() => navigator.serviceWorker.controller !== null)).toBe(true);
  await page.waitForTimeout(500);

  // Sin red de verdad: ya no se simula nada; Firebase, el backend y el servidor de Next quedan inalcanzables.
  await page.unrouteAll({ behavior: "ignoreErrors" });
  await context.setOffline(true);
  await page.reload();

  await expect(page.getByText(/Sin conexión: mostrando el stock guardado a las \d\d:\d\d del \d\d\/\d\d\./)).toBeVisible({
    timeout: 15_000,
  });
  await expect(page.getByRole("link", { name: /Pantalla iPhone 13/ })).toContainText("Stock: 4");
  await expect(page.getByRole("link", { name: /Batería iPhone 11/ })).toContainText("Stock: 2");
  await expect(page.getByText("2 repuestos")).toBeVisible();

  // Búsqueda local sobre la copia, sin red.
  await page.getByRole("searchbox", { name: "Buscar en los repuestos guardados" }).fill("bateria");
  await expect(page.getByRole("link", { name: /Batería iPhone 11/ })).toBeVisible();
  await expect(page.getByRole("link", { name: /Pantalla iPhone 13/ })).toHaveCount(0);
  await expect(page.getByRole("button", { name: "Nuevo repuesto" })).toHaveCount(0);
  await expect(page.getByRole("status").filter({ hasText: "Sin conexión. Podés ver el stock" })).toBeVisible();
  // La sesión salió de la identidad guardada (el servidor no respondió), no del aviso de cuenta sin verificar.
  await expect(page.getByText("No pudimos verificar tu cuenta")).toHaveCount(0);

  await context.setOffline(false);
});
