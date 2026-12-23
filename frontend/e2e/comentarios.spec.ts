import { expect, test, type Page, type Route } from "@playwright/test";
import type { ComentarioDelLocal } from "../src/features/comentarios/api";
import { delLocalDeEjemplo, misComentariosDeEjemplo, paginaDe, variosComentarios } from "../src/features/comentarios/ejemplos.test-utils";

/*
 * Comentarios de clientes, con el router y el CSS de verdad: la página de inicio, comentar una reparación desde el
 * seguimiento y borrar desde Ajustes. Firebase y el backend se simulan con page.route.
 */

const UID = "e2e-duena";
const EMAIL = "duena@puntoios.com";
const CORS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*", "access-control-allow-methods": "*" };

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

type Respuesta = { cuerpo: unknown; status?: number };

/** El backend: `rutas` responde por método y ruta ("GET /publico/comentarios"); lo demás, 404. */
async function servir(page: Page, rutas: (clave: string, url: URL, cuerpo: string | null) => Respuesta | null | Promise<Respuesta | null>) {
  await page.route(/\/health$|\/api\/v1\//, async (route) => {
    const pedido = route.request();
    if (pedido.method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    const url = new URL(pedido.url());
    if (url.pathname.endsWith("/health")) return route.fulfill({ status: 200, headers: CORS, body: "Healthy" });
    const respuesta = await rutas(`${pedido.method()} ${url.pathname.replace("/api/v1", "")}`, url, pedido.postData());
    return respuesta ? responder(route, respuesta.cuerpo, respuesta.status) : responder(route, { title: "No simulado" }, 404);
  });
}

const desborde = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);

const EQUIPOS = Array.from({ length: 6 }, (_, i) => ({
  id: `e${i}`,
  marca: "Apple",
  modelo: `iPhone 1${i}`,
  almacenamiento: "128 GB",
  color: "Negro",
  estadoFisico: { codigo: "muy_bueno", nombre: "Muy bueno" },
  saludBateria: 90,
  defectos: null,
  precioVenta: 750000,
  estado: "disponible",
  fotoIds: [],
}));

const seccion = (page: Page) => page.getByRole("region", { name: "Lo que dicen nuestros clientes" });

test.describe("página de inicio", () => {
  test("el catálogo no espera a los comentarios ni se mueve cuando llegan; Ver más muestra el resto", async ({ page }) => {
    let llegan = () => {};
    const llegaron = new Promise<void>((resolve) => (llegan = resolve));
    const comentarios = variosComentarios(5);
    comentarios[0].texto = "a".repeat(500);
    comentarios[1] = { ...comentarios[1], texto: "Primer renglón 👨‍👩‍👧‍👦\n\n\n\nSegundo", nombre: `${"Maximiliano".repeat(3)} P.`, equipo: "Samsung Galaxy ".repeat(5) };
    await servir(page, async (clave) => {
      if (clave === "GET /publico/celulares") return { cuerpo: EQUIPOS };
      if (clave !== "GET /publico/comentarios") return null;
      await llegaron;
      return { cuerpo: paginaDe(comentarios) };
    });
    await page.goto("/");
    const grilla = page.getByRole("list", { name: "Equipos" });
    await expect(grilla).toBeVisible();
    await expect(seccion(page)).toHaveCount(0);
    const antes = await grilla.boundingBox();

    llegan();
    await expect(seccion(page)).toBeVisible();
    expect(await grilla.boundingBox()).toEqual(antes);
    await expect(seccion(page).getByRole("listitem")).toHaveCount(3);
    await seccion(page).getByRole("button", { name: "Ver más" }).click();
    await expect(seccion(page).getByRole("listitem")).toHaveCount(5);
    await expect(seccion(page).getByRole("button", { name: "Ver más" })).toHaveCount(0);

    // La barra de filtros acompaña al catálogo, no tapa los comentarios.
    await seccion(page).getByRole("listitem").nth(2).scrollIntoViewIfNeeded();
    await page.mouse.wheel(0, 2000);
    await expect(page.getByRole("group", { name: "Modelo" })).not.toBeInViewport();

    await page.setViewportSize({ width: 320, height: 640 });
    expect(await desborde(page)).toBe(0);
  });

  for (const [caso, respuesta] of [
    ["sin comentarios", { cuerpo: paginaDe([]) }],
    ["con el servidor anterior", { cuerpo: { title: "Not Found" }, status: 404 }],
  ] as const) {
    test(`${caso} no hay sección ni aviso`, async ({ page }) => {
      await servir(page, (clave) =>
        clave === "GET /publico/celulares" ? { cuerpo: EQUIPOS } : clave === "GET /publico/comentarios" ? respuesta : null,
      );
      const consulta = page.waitForResponse(/\/publico\/comentarios/);
      await page.goto("/");
      await consulta;
      await expect(page.getByRole("list", { name: "Equipos" })).toBeVisible();
      await expect(seccion(page)).toHaveCount(0);
      await expect(page.locator("main").getByRole("alert")).toHaveCount(0);
    });
  }
});

test("comentar una reparación desde el seguimiento, con el teclado y sin que el código salga en ninguna dirección", async ({ page }) => {
  const CODIGO = "SECRETO-E2E";
  const equipo = { marca: "Apple", modelo: "iPhone X", almacenamiento: null, color: null, imeiUltimosDigitos: null };
  const publicados: unknown[] = [];
  const direcciones: string[] = [];
  const consola: string[] = [];
  page.on("console", (mensaje) => consola.push(mensaje.text()));
  await servir(page, (clave, url, cuerpo) => {
    direcciones.push(url.href);
    if (clave === "POST /portal/consulta") {
      return {
        cuerpo: {
          nombre: "Ana",
          apellido: "Pérez",
          equipos: [equipo],
          reparaciones: [
            {
              numero: 77,
              estado: "entregado",
              activa: false,
              equipo,
              problemaInformado: "Batería",
              tiposReparacion: ["bateria"],
              otroTipoDescripcion: null,
              fechaEstimadaEntrega: null,
              ingresoEn: "2026-05-02T12:00:00Z",
              entregadoEn: "2026-05-06T18:00:00Z",
              presupuesto: null,
            },
          ],
        },
      };
    }
    if (clave === "POST /portal/comentarios/consulta") {
      return { cuerpo: misComentariosDeEjemplo({ paraComentar: misComentariosDeEjemplo().paraComentar.slice(0, 1) }) };
    }
    if (clave === "POST /portal/comentarios") {
      publicados.push(JSON.parse(cuerpo!));
      return { cuerpo: { id: "c1", estrellas: 4 }, status: 201 };
    }
    return null;
  });
  await page.setViewportSize({ width: 320, height: 640 });
  await page.goto(`/seguimiento/${CODIGO}`);
  await page.getByRole("button", { name: /^Contanos cómo te fue/ }).click();

  for (const estrella of await page.getByRole("radio").all()) {
    const caja = (await estrella.boundingBox())!;
    expect(Math.min(caja.width, caja.height)).toBeGreaterThanOrEqual(44);
  }
  // El foco ya está en las estrellas: la barra elige la primera y las flechas siguen.
  await page.keyboard.press("Space");
  await page.keyboard.press("ArrowRight");
  await page.keyboard.press("ArrowRight");
  await page.keyboard.press("ArrowRight");
  await expect(page.getByRole("radio", { name: "4 de 5 estrellas" })).toBeChecked();
  await page.keyboard.press("Tab");
  await page.keyboard.type("Quedó como nuevo y me trataron muy bien.");
  await expect(page.getByText("Se publica como Ana P.")).toBeVisible();
  expect(await desborde(page)).toBe(0);

  await page.getByRole("button", { name: "Publicar" }).dblclick();
  await expect(page.getByText("¡Gracias! Ya se ve en la página.")).toBeFocused();
  await expect(page.getByText("Quedó como nuevo y me trataron muy bien.")).toBeVisible();
  expect(publicados).toEqual([{ codigo: CODIGO, id: "rep-77", estrellas: 4, texto: "Quedó como nuevo y me trataron muy bien." }]);
  expect(direcciones.filter((direccion) => direccion.includes(CODIGO))).toEqual([]);
  expect(consola.filter((linea) => linea.includes(CODIGO))).toEqual([]);
});

test("borrar desde Ajustes: confirma, sale de Publicados y se puede volver a mostrar", async ({ page }) => {
  const PERMISOS = ["comentarios.gestionar", "tienda.configurar", "reparaciones.ver"];
  let comentarios: ComentarioDelLocal[] = [
    delLocalDeEjemplo(),
    delLocalDeEjemplo({ id: "c2", nombre: "Otra P.", texto: "Segundo texto de prueba.", referencia: { tipo: "pedido", id: "p1", numero: "PED-000041" } }),
  ];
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
  await servir(page, (clave, url) => {
    if (clave === "GET /sesion") return { cuerpo: { tipo: "personal", nombre: "Dueña", rol: "Dueña", permisos: PERMISOS } };
    if (clave === "GET /me") {
      return { cuerpo: { uid: UID, email: EMAIL, emailVerificado: true, nombre: "Dueña", usuarioId: "u", rol: "Dueña", permisos: PERMISOS } };
    }
    if (clave === "GET /notificaciones/no-leidas") return { cuerpo: { cantidad: 0 } };
    if (clave === "GET /tienda/datos-para-transferir") return { cuerpo: { alias: null, cbu: null, titular: null, banco: null, cuit: null } };
    if (clave === "GET /comentarios") {
      const borrados = url.searchParams.get("estado") === "borrados";
      return { cuerpo: paginaDe(comentarios.filter((c) => (c.estado === "borrado") === borrados)) };
    }
    const accion = /^POST \/comentarios\/(.+)\/(borrar|mostrar)$/.exec(clave);
    if (!accion) return null;
    const borrado = accion[2] === "borrar";
    comentarios = comentarios.map((c) =>
      c.id === accion[1]
        ? { ...c, estado: borrado ? "borrado" : "visible", borradoPor: borrado ? "Dueña" : null, borradoEn: borrado ? "2026-12-23T15:00:00Z" : null }
        : c,
    );
    return { cuerpo: comentarios.find((c) => c.id === accion[1]) };
  });

  await page.goto("/ingresar?volver=%2Fpanel");
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();
  await page.getByRole("link", { name: "Ajustes" }).click();
  await page.getByRole("navigation", { name: "Ajustes" }).getByRole("link", { name: "Comentarios" }).click();
  await expect(page).toHaveURL(/\/comentarios$/);
  await expect(page.getByText("2 comentarios publicados")).toBeVisible();
  // Ve reparaciones pero no pedidos: el pedido queda sin enlace.
  await expect(page.getByRole("link", { name: "Orden 1042" })).toHaveAttribute("href", "/reparaciones/rep-1");
  await expect(page.getByText(/Pedido PED-000041/)).toBeVisible();
  await expect(page.getByRole("link", { name: /PED-000041/ })).toHaveCount(0);

  await page.getByRole("button", { name: "Borrar el comentario de Prueba P." }).click();
  const dialogo = page.getByRole("dialog", { name: "¿Borrar el comentario de Prueba P.?" });
  await expect(dialogo.getByRole("button", { name: "Sí, borrar" })).toBeFocused();
  await page.keyboard.press("Escape");
  await expect(dialogo).toBeHidden();
  await expect(page.getByRole("button", { name: "Borrar el comentario de Prueba P." })).toBeFocused();

  await page.keyboard.press("Enter");
  await dialogo.getByRole("button", { name: "Sí, borrar" }).click();
  await expect(page.getByText(/^Listo: el comentario de Prueba P\. ya no se ve en la página/)).toBeFocused();
  await expect(page.getByText("1 comentario publicado")).toBeVisible();
  await expect(page.getByText("Texto de prueba para el local.")).toHaveCount(0);

  await page.getByRole("button", { name: "Borrados" }).click();
  await expect(page.getByText(/^Lo borró Dueña el/)).toBeVisible();
  await page.getByRole("button", { name: "Volver a mostrar el comentario de Prueba P." }).click();
  await expect(page.getByText("No hay comentarios borrados.")).toBeVisible();
  await page.getByRole("button", { name: "Publicados" }).click();
  await expect(page.getByText("2 comentarios publicados")).toBeVisible();
});
