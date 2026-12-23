import { expect, test, type Page, type Route } from "@playwright/test";

/*
 * Vender: un iPhone y una funda en una sola venta, con el router de verdad (Next conserva las pantallas al navegar).
 * Firebase y el backend se simulan con page.route.
 */

const UID = "e2e-vendedora";
const EMAIL = "ventas@puntoios.com";
const CORS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*", "access-control-allow-methods": "*" };
const PERMISOS = ["ventas_mostrador.registrar", "celulares.ver", "celulares.vender", "accesorios.ver", "clientes.ver"];

const IPHONE = {
  celularId: "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c13",
  nombre: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "excelente",
  saludBateria: 91,
  precio: 900000,
  portadaFotoId: null,
};
const FUNDA = {
  varianteId: "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c21",
  productoId: "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c22",
  productoNombre: "Funda MagSafe",
  varianteNombre: "Negra",
  sku: "ACC-000001",
  tipoProducto: "funda",
  precio: 10000,
  disponible: 6,
  portadaFotoId: null,
};
/** Varias fundas: en el teléfono la venta queda abajo de la lista, fuera de la pantalla. */
const FUNDAS = [FUNDA, ...["Roja", "Azul", "Verde", "Rosa", "Lila", "Blanca"].map((color, i) => ({ ...FUNDA, varianteId: `otra-${i}`, varianteNombre: color, sku: `ACC-1${i}` }))];
const FICHA = {
  id: IPHONE.celularId,
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "excelente",
  saludBateria: 91,
  imeiEnmascarado: "•••••••••••7518",
  defectos: null,
  accesorios: [],
  otrosAccesorios: null,
  precioVenta: 900000,
  estado: "disponible",
  estadosDisponibles: [],
  editable: true,
  fotos: [],
  creadoEn: "2026-12-20T12:00:00Z",
  costos: null,
  reservaActiva: null,
  venta: null,
  reservas: [],
};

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

const responder = (route: Route, cuerpo: unknown, status = 200) =>
  route.fulfill({ status, contentType: "application/json", headers: CORS, body: JSON.stringify(cuerpo) });
const pagina = (items: unknown[]) => ({ items, page: 1, pageSize: 20, totalCount: items.length, totalPages: 1 });

/** Entra a Vender. Devuelve los cuerpos de las ventas cobradas, a medida que llegan. */
async function abrirVender(page: Page) {
  const token = idToken();
  const cobradas: unknown[] = [];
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
    const ruta = url.pathname.replace("/api/v1", "");
    const q = (url.searchParams.get("q") ?? "").toLowerCase();
    if (ruta === "/health") return route.fulfill({ status: 200, headers: CORS, body: "Healthy" });
    if (ruta === "/sesion") return responder(route, { tipo: "personal", nombre: "Vane", rol: "Ventas", permisos: PERMISOS });
    if (ruta === "/me") {
      return responder(route, { uid: UID, email: EMAIL, emailVerificado: true, nombre: "Vane", usuarioId: "u", rol: "Ventas", permisos: PERMISOS });
    }
    if (ruta === "/notificaciones/no-leidas") return responder(route, { cantidad: 0 });
    if (ruta === "/mostrador/celulares") {
      const hay = cobradas.length === 0 && (url.searchParams.get("id") ?? IPHONE.celularId) === IPHONE.celularId;
      return responder(route, pagina(hay && "iphone 13".includes(q) ? [IPHONE] : []));
    }
    if (ruta === "/mostrador/productos") return responder(route, pagina("funda magsafe".includes(q) ? FUNDAS : FUNDAS.filter((f) => f.sku.toLowerCase() === q)));
    if (ruta === "/mostrador/ventas" && request.method() === "POST") {
      const cuerpo = request.postDataJSON() as { metodoPago: string };
      cobradas.push(cuerpo);
      return responder(
        route,
        {
          id: "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c31",
          numero: "V-000045",
          estado: "registrada",
          items: [{ ...FUNDA, cantidad: 1, precioLista: 10000, precioUnitario: 10000, subtotal: 10000 }],
          celulares: [
            { celularId: IPHONE.celularId, nombre: "iPhone 13 128 GB Azul", precio: 900000, garantia: "30_dias", garantiaVenceEn: "2027-01-21" },
          ],
          unidades: 2,
          total: 910000,
          tieneDescuento: false,
          metodoPago: cuerpo.metodoPago,
          clienteId: null,
          cliente: null,
          nota: null,
          usuario: "Vane",
          registradaEn: "2026-12-22T15:30:00Z",
          anuladaEn: null,
          anuladaPor: null,
          motivoAnulacion: null,
        },
        201,
      );
    }
    if (ruta === `/celulares/${IPHONE.celularId}`) return responder(route, FICHA);
    if (ruta === `/celulares/${IPHONE.celularId}/historial`) return responder(route, pagina([]));
    return responder(route, { title: "No simulado" }, 404);
  });

  await page.goto("/ingresar?volver=%2Fmostrador");
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();
  await expect(page).toHaveURL(/\/mostrador$/);
  return cobradas;
}

test("un iPhone y una funda se cobran juntos, con garantía y un solo comprobante", async ({ page, isMobile }) => {
  const cobradas = await abrirVender(page);
  const venta = page.getByRole("region", { name: "Esta venta" });
  await expect(venta).toContainText("Tocá Agregar en lo que se lleva el cliente.");

  await page.getByRole("button", { name: "Agregar iPhone 13 128 GB · Azul" }).click();
  await page.getByLabel("Buscar producto").fill("funda");
  await page.getByRole("button", { name: "Agregar Funda MagSafe · Negra" }).click();

  // En el teléfono la venta queda abajo: se llega por la barra. En la computadora ya está a la vista.
  const barra = page.getByRole("button", { name: /Ver venta$/ });
  if (isMobile) {
    await expect(barra).toContainText("2 productos");
    await barra.click();
  }
  await expect(barra).toBeHidden();
  await expect(venta.getByRole("heading", { name: "Esta venta" })).toBeInViewport();

  await venta.getByLabel("Garantía del celular").selectOption("30_dias");
  await venta.getByRole("button", { name: "Transferencia" }).click();
  await venta.getByRole("button", { name: /^Cobrar/ }).click();

  const comprobante = page.getByRole("region", { name: "Comprobante" });
  await expect(comprobante).toContainText("V-000045");
  await expect(comprobante).toContainText("Garantía: 30 días, hasta el 21/1/2027");
  await expect(comprobante.getByRole("heading")).toBeFocused();
  await expect(comprobante.getByRole("heading")).toBeInViewport();
  await expect(comprobante.getByRole("link", { name: "Compartir por WhatsApp" })).toHaveAttribute("href", /^https:\/\/wa\.me\/\?text=/);
  expect(cobradas).toEqual([
    {
      items: [{ varianteId: FUNDA.varianteId, cantidad: 1 }],
      celulares: [{ celularId: IPHONE.celularId, precio: 900000, garantia: "30_dias" }],
      metodoPago: "transferencia_bancaria",
      // Lo que evita cobrar dos veces si se reintenta.
      operacionId: expect.any(String),
    },
  ]);
  await expect(venta).toContainText("Tocá Agregar en lo que se lleva el cliente.");
});

test("ir a la ficha y tocar Vender trae el celular, sin perder lo que ya estaba", async ({ page }) => {
  await abrirVender(page);
  const venta = page.getByRole("region", { name: "Esta venta" });
  await page.getByRole("button", { name: "Agregar Funda MagSafe · Negra" }).click();
  await page.getByRole("link", { name: /^iPhone 13 128 GB/ }).click();
  await expect(page).toHaveURL(new RegExp(`/celulares/${IPHONE.celularId}$`));
  await expect(page.getByRole("link", { name: "Volver a la venta" })).toHaveAttribute("href", "/mostrador");

  await page.getByRole("region", { name: "Reserva y venta" }).getByRole("link", { name: "Vender" }).click();
  await expect(page.getByText("Agregamos el iPhone 13 128 GB a esta venta.")).toBeVisible();
  await expect(page).toHaveURL(/\/mostrador$/);
  const renglones = venta.getByRole("list", { name: "Productos de la venta" }).getByRole("listitem");
  await expect(renglones).toHaveCount(2);

  // Atrás a la ficha y otra vez adelante: no se agrega dos veces ni se pierde nada.
  await page.goBack();
  await expect(page).toHaveURL(new RegExp(`/celulares/${IPHONE.celularId}$`));
  await page.goForward();
  await expect(page).toHaveURL(/\/mostrador$/);
  await expect(renglones).toHaveCount(2);
});
