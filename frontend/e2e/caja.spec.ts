import { expect, test, type Page, type Route } from "@playwright/test";
import { CajaDePrueba } from "../src/features/finanzas/caja.test-utils";

/*
 * Contar la plata, con el router y el CSS de verdad. Firebase y el backend se simulan con page.route; el reloj queda en el
 * martes 22 de diciembre de 2026 a las 20:20. Tiene que haber $ 50.000.
 */

const UID = "e2e-duena";
const EMAIL = "duena@puntoios.com";
const AHORA = new Date("2026-12-22T23:20:00Z");
const CORS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*", "access-control-allow-methods": "*" };
const PERMISOS = ["caja.operar", "finanzas.ver", "finanzas.gastos"];

const base64url = (texto: string) => Buffer.from(texto).toString("base64url");

function idToken(): string {
  const ahora = Math.floor(AHORA.getTime() / 1000);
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

const responder = (route: Route, cuerpo: unknown, status = 200) =>
  route.fulfill({ status, contentType: "application/json", headers: CORS, body: JSON.stringify(cuerpo) });

/** Entra a Caja identificada, contra `caja`. */
async function abrir(page: Page, caja: CajaDePrueba) {
  const token = idToken();
  await page.clock.setFixedTime(AHORA);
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
            lastLoginAt: "1",
            createdAt: "1",
          },
        ],
      });
    }
    return responder(route, { localId: UID, email: EMAIL, idToken: token, refreshToken: "refresco", expiresIn: "3600", registered: true });
  });
  await page.route(/\/health$|\/api\/v1\//, (route) => {
    const pedido = route.request();
    if (pedido.method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    const url = new URL(pedido.url());
    if (url.pathname.endsWith("/health")) return route.fulfill({ status: 200, headers: CORS, body: "Healthy" });
    if (url.pathname.endsWith("/sesion")) return responder(route, { tipo: "personal", nombre: "Lucía", rol: "Dueña", permisos: PERMISOS });
    if (url.pathname.endsWith("/me")) {
      return responder(route, { uid: UID, email: EMAIL, emailVerificado: true, nombre: "Lucía", usuarioId: "us1", rol: "Dueña", permisos: PERMISOS });
    }
    if (url.pathname.endsWith("/no-leidas")) return responder(route, { cantidad: 0 });
    const respuesta = caja.responder(pedido.method(), url, pedido.postData());
    return respuesta ? responder(route, respuesta.cuerpo, respuesta.status) : responder(route, { title: "No simulado" }, 404);
  });

  await page.goto("/caja");
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Caja" })).toBeVisible();
}

const campo = (page: Page) => page.getByLabel("¿Cuánta plata hay?");
const cajon = (page: Page) => page.getByRole("region", { name: "En el cajón tiene que haber" });
const formulario = (page: Page) => page.getByRole("form", { name: "Contar la plata" });

async function contar(page: Page, cuanto: string) {
  await page.getByRole("button", { name: "Contar la plata" }).click();
  await expect(campo(page)).toBeFocused();
  await campo(page).fill(cuanto);
}

/** Nada queda más ancho que la pantalla y todo lo que se toca mide 44 px o más. */
async function sinProblemasDeTamano(page: Page) {
  await expect
    .poll(() => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth))
    .toBeLessThanOrEqual(0);
  const chicos = await page.locator(".plata-cuerpo").evaluate((cuerpo) =>
    [...cuerpo.querySelectorAll<HTMLElement>("button, a, input, textarea, summary")]
      .filter((x) => x.checkVisibility() && x.getBoundingClientRect().height < 44)
      .map((x) => `${x.textContent || x.id}: ${x.getBoundingClientRect().height}`),
  );
  expect(chicos).toEqual([]);
}

test("contar justo: dice de dónde sale, que está justo, y la próxima arranca desde ahí", async ({ page }) => {
  const caja = new CajaDePrueba();
  await abrir(page, caja);
  await expect(cajon(page)).toContainText(/50\.000,00.*Contaste \$\s20\.000,00 ayer a las 20:10\. Desde ahí entraron \$\s45\.000,00 y salieron \$\s15\.000,00\./);
  await sinProblemasDeTamano(page);

  await contar(page, "50.000");
  await expect(formulario(page)).toContainText("Está justo");
  await expect(formulario(page)).not.toContainText("Fijate");
  await page.getByRole("button", { name: "Guardar" }).click();

  const guardado = page.getByRole("region", { name: "Guardado. Está justo" });
  await expect(guardado).toBeFocused();
  await expect(guardado).toBeInViewport();
  await expect(cajon(page)).toContainText(/Contaste \$\s50\.000,00 hoy a las 20:15\. Desde ahí no entró ni salió nada\./);
  expect(caja.envios).toEqual([{ contado: 50000, esperado: 50000, nota: null }]);
});

test("contar con faltante: lo dice mientras se escribe, deja ir a Gastos sin perder lo escrito y queda en las anteriores", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 700 });
  const caja = new CajaDePrueba();
  await abrir(page, caja);
  await contar(page, "49.500,50");
  await expect(formulario(page)).toContainText(/Faltan \$\s499,50/);
  await page.getByLabel("Nota (opcional)").fill("Faltó un vuelto");
  await sinProblemasDeTamano(page);

  // Va a cargar el gasto que faltaba; al volver sigue lo escrito y el número ya es el nuevo.
  await page.getByRole("link", { name: "Ir a Gastos" }).click();
  await expect(page).toHaveURL(/\/finanzas\/gastos$/);
  caja.mover(-300, "Cinta");
  await page.getByRole("navigation", { name: "Plata" }).getByRole("link", { name: "Caja" }).click();
  await expect(campo(page)).toHaveValue("49.500,50");
  await expect(formulario(page)).toContainText(/Faltan \$\s199,50/);
  await expect(formulario(page).getByRole("alert")).toContainText(/ahora son \$\s49\.700,00/);

  await page.getByRole("button", { name: "Guardar" }).click();
  await expect(page.getByRole("region", { name: /Guardado\. Faltan \$\s199,50/ })).toBeFocused();
  await page.getByText("Cuentas anteriores").click();
  const cuentas = page.getByRole("group").filter({ hasText: "Cuentas anteriores" }).getByRole("listitem");
  await expect(cuentas).toHaveCount(2);
  await expect(cuentas.first()).toContainText(/Hoy a las 20:15.*49\.500,50.*Faltaron \$\s199,50.*Faltó un vuelto/);
  await sinProblemasDeTamano(page);
});

test("cambió mientras contaba: no guarda, muestra lo nuevo y no borra lo escrito", async ({ page }) => {
  const caja = new CajaDePrueba();
  await abrir(page, caja);
  await contar(page, "52000");
  await expect(formulario(page)).toContainText(/Sobran \$\s2\.000,00/);
  await page.getByLabel("Nota (opcional)").fill("Conté dos veces");
  caja.mover(2000, "Vidrio templado");
  await page.getByRole("button", { name: "Guardar" }).click();

  const aviso = formulario(page).getByRole("alert");
  await expect(aviso).toContainText(/cambió lo que tiene que haber: ahora son \$\s52\.000,00/);
  await expect(aviso).toBeInViewport();
  await expect(campo(page)).toHaveValue("52000");
  await expect(formulario(page)).toContainText("Está justo");
  await expect(page.getByRole("region", { name: "Lo que entró y salió" })).toContainText("Vidrio templado");
  expect(caja.conteos).toHaveLength(1);

  await page.getByRole("button", { name: "Guardar" }).click();
  await expect(page.getByRole("region", { name: "Guardado. Está justo" })).toContainText("Nota: Conté dos veces");
  expect(caja.envios.at(-1)).toEqual({ contado: 52000, esperado: 52000, nota: "Conté dos veces" });
});
