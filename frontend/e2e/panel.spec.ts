import { expect, test, type Page, type Route } from "@playwright/test";

/*
 * Panel simple: de "Para hacer hoy" a la lista ya filtrada. Next conserva las pantallas al navegar (cacheComponents), así
 * que lo que importa acá es entrar, sacar el filtro, volver al panel y entrar de nuevo, con el router de verdad.
 * Firebase y el backend se simulan con page.route.
 */

const UID = "e2e-duena";
const EMAIL = "duena@puntoios.com";
const CORS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*", "access-control-allow-methods": "*" };
const PERMISOS = ["pedidos.ver", "pedidos.gestionar", "canjes.ver", "repuestos.ver", "roles.ver"];

const base64url = (texto: string) => Buffer.from(texto).toString("base64url");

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

const pedido = (numero: string, cliente: string, estadoDePago: string) => ({
  id: numero,
  numero,
  estado: "pendiente",
  entrega: "retiro",
  total: 50000,
  cantidadDeUnidades: 1,
  creadoEn: "2026-12-22T10:00:00Z",
  venceEn: "2099-12-23T10:00:00Z",
  cliente: { nombre: cliente, telefono: "3498 123456" },
  formaDePago: "transferencia",
  estadoDePago,
  celulares: [],
});
const PEDIDOS = [pedido("PED-000041", "Ana Pérez", "informado"), pedido("PED-000042", "Beto Gómez", "sin_pagar")];

const responder = (route: Route, cuerpo: unknown, status = 200) =>
  route.fulfill({ status, contentType: "application/json", headers: CORS, body: JSON.stringify(cuerpo) });

async function ingresarAlPanel(page: Page) {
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
            lastLoginAt: "1",
            createdAt: "1",
          },
        ],
      });
    }
    return responder(route, { localId: UID, email: EMAIL, idToken: token, refreshToken: "refresco", expiresIn: "3600", registered: true });
  });
  await page.route(/\/health$|\/api\/v1\//, (route) => {
    const request = route.request();
    if (request.method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    const url = new URL(request.url());
    if (url.pathname.endsWith("/health")) return route.fulfill({ status: 200, headers: CORS, body: "Healthy" });
    if (url.pathname.endsWith("/sesion")) return responder(route, { tipo: "personal", nombre: "Dueña", rol: "Dueña", permisos: PERMISOS });
    if (url.pathname.endsWith("/me")) {
      return responder(route, { uid: UID, email: EMAIL, emailVerificado: true, nombre: "Dueña", usuarioId: "u", rol: "Dueña", permisos: PERMISOS });
    }
    if (url.pathname.endsWith("/panel/pendientes")) return responder(route, { pendientes: [{ codigo: "comprobantes_por_revisar", cantidad: 1 }] });
    if (url.pathname.endsWith("/no-leidas")) return responder(route, { cantidad: 0 });
    if (url.pathname.endsWith("/pedidos")) {
      const pago = url.searchParams.get("pago");
      const items = PEDIDOS.filter((p) => !pago || p.estadoDePago === pago);
      return responder(route, { items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });
    }
    return responder(route, { title: "No simulado" }, 404);
  });

  await page.goto("/ingresar?volver=%2Fpanel");
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();
  await expect(page).toHaveURL(/\/panel$/);
}

test("de lo pendiente a la lista filtrada, ver todo, y otra vez desde el panel", async ({ page }) => {
  await ingresarAlPanel(page);
  const secciones = page.getByRole("navigation", { name: "Secciones" }).getByRole("link");
  await expect(secciones.locator(".panel-link-name")).toHaveText(["Reparaciones", "Tienda web", "Repuestos y compras", "Clientes"]);
  const renglon = page.getByRole("link", { name: "1 comprobante para revisar" });
  const aviso = page.getByText("Estás viendo solo los pedidos con un comprobante para revisar.");

  await renglon.click();
  await expect(page).toHaveURL(/\/pedidos\?pago=informado$/);
  await expect(aviso).toBeVisible();
  await expect(page.getByRole("status").filter({ hasText: "1 pedido" })).toBeVisible();

  await page.getByRole("button", { name: "Ver todos los pedidos" }).click();
  await expect(aviso).toBeHidden();
  await expect(page).toHaveURL(/\/pedidos$/);
  await expect(page.getByRole("status").filter({ hasText: "2 pedidos" })).toBeVisible();

  await page.getByRole("link", { name: "Volver al panel" }).click();
  await renglon.click();
  await expect(aviso).toBeVisible();
  await expect(page.getByRole("status").filter({ hasText: "1 pedido" })).toBeVisible();
});

test("las pestañas llevan a las pantallas de la sección y la ruedita a Ajustes", async ({ page }) => {
  await ingresarAlPanel(page);
  await page.getByRole("link", { name: /^Tienda web/ }).click();
  const pestanas = page.getByRole("navigation", { name: "Tienda web" });
  await expect(pestanas.getByRole("link", { name: "Pedidos" })).toHaveAttribute("aria-current", "page");

  await pestanas.getByRole("link", { name: "Canjes" }).click();
  await expect(page).toHaveURL(/\/canjes$/);
  await expect(pestanas.getByRole("link", { name: "Canjes" })).toHaveAttribute("aria-current", "page");

  await page.getByRole("link", { name: "Ajustes" }).click();
  await expect(page).toHaveURL(/\/roles$/);
});

test("al volver de la tienda el panel recupera su fondo, sin las cintas", async ({ page }) => {
  await ingresarAlPanel(page);
  const cintas = page.locator(".fc-raiz");
  await expect(cintas).toBeHidden();

  await page.getByRole("link", { name: "Ver catálogo" }).click();
  await expect(page).toHaveURL(/\/$/);
  await expect(cintas).toBeVisible();

  await page.goBack();
  await expect(page).toHaveURL(/\/panel$/);
  await expect(page.getByRole("heading", { name: "Panel" })).toBeVisible();
  await expect(cintas).toBeHidden();
});
