import { expect, test, type Page, type Route } from "@playwright/test";
import { NEGOCIO, responderPlata, type Negocio } from "../src/features/finanzas/servidor.test-utils";

/*
 * Cuánto quedó: la cuenta del período, un costo que falta, cambiar de período y abrir un día, con el router y el CSS de
 * verdad. Firebase y el backend se simulan con page.route; el reloj queda en el 22 de diciembre de 2026 a la noche.
 */

const UID = "e2e-duena";
const EMAIL = "duena@puntoios.com";
const HOY = new Date("2026-12-23T01:30:00Z");
const CORS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*", "access-control-allow-methods": "*" };
const PERMISOS = [
  "finanzas.ver",
  "caja.operar",
  "pedidos.ver",
  "celulares.ver",
  "celulares.gestionar",
  "celulares.ver_costos",
  "ventas_mostrador.registrar",
];

/** El de siempre, con una venta en la que al vidrio le falta el costo y al iPhone no. */
const CON_UNA_MIXTA: Negocio = {
  ...NEGOCIO,
  ventas: [
    ...NEGOCIO.ventas,
    {
      id: "d1",
      fuente: "mostrador",
      numero: "V-000060",
      descripcion: "iPhone 12 128 GB Blanco y Vidrio templado",
      fecha: "2026-12-21T16:20:00Z",
      renglones: [
        [520000, 390000],
        [12000, null],
      ],
    },
  ],
};

const base64url = (texto: string) => Buffer.from(texto).toString("base64url");

function idToken(): string {
  const ahora = Math.floor(HOY.getTime() / 1000);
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

/** Entra por `direccion` y se identifica. Devuelve los pedidos de Plata, a medida que se hacen. */
async function abrir(page: Page, direccion = "/finanzas") {
  const token = idToken();
  const pedidos: string[] = [];
  await page.clock.setFixedTime(HOY);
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
    if (route.request().method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    const url = new URL(route.request().url());
    if (url.pathname.endsWith("/health")) return route.fulfill({ status: 200, headers: CORS, body: "Healthy" });
    if (url.pathname.endsWith("/sesion")) return responder(route, { tipo: "personal", nombre: "Dueña", rol: "Dueña", permisos: PERMISOS });
    if (url.pathname.endsWith("/me")) {
      return responder(route, { uid: UID, email: EMAIL, emailVerificado: true, nombre: "Dueña", usuarioId: "u", rol: "Dueña", permisos: PERMISOS });
    }
    if (url.pathname.endsWith("/no-leidas")) return responder(route, { cantidad: 0 });
    const plata = responderPlata(CON_UNA_MIXTA, url);
    if (!plata) return responder(route, { title: "No simulado" }, 404);
    pedidos.push(plata.pedido);
    return responder(route, plata.cuerpo);
  });

  await page.goto(direccion);
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();
  await expect(page).toHaveURL(/\/finanzas$/);
  return pedidos;
}

/** Nada queda más ancho que la pantalla. */
const sinDesborde = (page: Page) =>
  expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);

test("la cuenta termina en lo que quedó y dice qué hacer con lo que no tiene costo", async ({ page }) => {
  await abrir(page);
  const cuenta = page.getByRole("region", { name: "La cuenta" });
  // 1.939.000,50 − 1.401.000,25 − 170.000 − 24.000 = 344.000,25.
  await expect(cuenta.getByRole("listitem")).toContainText([
    /Vendiste.*1\.939\.000,50/,
    /Te costó.*1\.401\.000,25/,
    /Gastaste.*170\.000,00/,
    /Sin costo cargado.*24\.000,00/,
    /Te quedó.*344\.000,25/,
  ]);
  await expect(cuenta.getByText("$ 344.000,25", { exact: true })).toBeVisible();

  const aviso = page.getByRole("region", { name: "A 2 productos les falta el costo" });
  await expect(aviso.getByRole("link", { name: "Ver celulares sin costo" })).toHaveAttribute("href", "/celulares?pendiente=costo");
  // 60.000,25 + 224.000 + 230.000 = 514.000,25, que menos los gastos es lo que quedó.
  await expect(page.getByRole("region", { name: "De dónde salió" }).getByRole("listitem")).toContainText([
    /Reparaciones.*60\.000,25/,
    /En el local.*224\.000,00/,
    /Por la web.*230\.000,00/,
    /Antes de los gastos.*514\.000,25/,
  ]);
  await sinDesborde(page);
  await page.getByText("Más detalle").click();
  await expect(page.getByRole("button", { name: "Descargar planilla" })).toBeVisible();
  await sinDesborde(page);
});

test("cambiar el período cambia toda la pantalla y el filtro solo las ventas", async ({ page }) => {
  const pedidos = await abrir(page);
  const cuenta = page.getByRole("region", { name: "La cuenta" });
  const totales = page.getByLabel("Totales de estas ventas");
  await expect(cuenta).toContainText("Del 1 al 22 de dic");
  await expect(totales).toContainText("6 ventas");

  await page.getByRole("button", { name: "7 días" }).click();
  await expect(cuenta).toContainText("Del 16 al 22 de dic");
  await expect(cuenta).toContainText(/Te quedó.*220\.000,00/);
  await expect(totales).toContainText("2 ventas");
  expect(pedidos).toEqual(expect.arrayContaining(["resumen 2026-12-16 2026-12-22", "periodo 2026-12-16 2026-12-22 todas"]));

  const resumenes = pedidos.filter((p) => p.startsWith("resumen")).length;
  await page.getByRole("button", { name: "Por la web" }).click();
  await expect(page.getByText("No hubo ventas por la web en este período.")).toBeVisible();
  await expect(cuenta).toContainText(/Te quedó.*220\.000,00/);
  expect(pedidos.filter((p) => p.startsWith("resumen"))).toHaveLength(resumenes);
});

test("tocar un día del gráfico abre sus ventas, y cada venta cuenta cuánto llevabas antes", async ({ page }) => {
  await abrir(page);
  // Arranca en el último día con ventas, con la venta a la que le falta un costo.
  await expect(page.getByRole("heading", { name: "Lun 21 de dic" })).toBeVisible();
  const mixta = page.getByRole("list", { name: "Ventas del Lun 21 de dic" }).getByRole("button");
  await expect(mixta).toContainText("130.000,00");
  await expect(mixta).toContainText("Falta un costo");

  const zona = page.locator(".ven-zona");
  await zona.scrollIntoViewIfNeeded();
  const { width } = (await zona.boundingBox())!;
  await zona.click({ position: { x: (width / 22) * 4.5, y: 120 } });
  await expect(page.getByRole("heading", { name: "Sáb 5 de dic" })).toBeInViewport();

  const ventas = page.getByRole("list", { name: "Ventas del Sáb 5 de dic" });
  await expect(ventas.getByRole("listitem")).toHaveCount(3);
  await ventas.getByRole("button", { name: /iPhone 13 128 GB Azul/ }).click();
  await expect(ventas).toContainText(/Antes de esta venta llevabas \(en todas\).*9\.000,00/);
  await expect(ventas.getByRole("link", { name: "Ver pedido PED-000012" })).toHaveAttribute("href", "/pedidos/b3");
  await sinDesborde(page);
});

test("un enlace guardado a Ventas lleva a Cuánto quedó", async ({ page }) => {
  await abrir(page, "/ventas");
  await expect(page.getByRole("heading", { level: 1, name: "Cuánto quedó" })).toBeVisible();
  const pestanas = page.getByRole("navigation", { name: "Plata" }).getByRole("link");
  await expect(pestanas).toHaveText(["Caja", "Cuánto quedó", "Gastos"]);
  // Ya identificada, también.
  await page.goto("/ventas");
  await expect(page).toHaveURL(/\/finanzas$/);
  await expect(page.getByRole("region", { name: "La cuenta" })).toContainText("Te quedó");
});
