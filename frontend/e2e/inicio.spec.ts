import { expect, test, type Page, type Route } from "@playwright/test";

/*
 * /estado es solo para el personal (RequirePersonal): sin sesión manda a /ingresar. Se ingresa con Firebase y el
 * backend simulados con page.route, sin internet ni el servidor del local.
 */

const UID = "e2e-personal";
const EMAIL = "admin@puntoios.com";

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

function responder(route: Route, cuerpo: unknown, status = 200) {
  return route.fulfill({ status, contentType: "application/json", headers: CORS, body: JSON.stringify(cuerpo) });
}

async function mockApi(page: Page, ready: number) {
  await page.route("**/health", (route) =>
    route.fulfill({ status: 200, headers: CORS, body: "Healthy" }),
  );
  await page.route("**/health/ready", (route) =>
    route.fulfill({ status: ready, headers: CORS, body: ready === 200 ? "Healthy" : "Unhealthy" }),
  );
}

/** Entra a /estado como personal: la página manda a ingresar y, con la sesión, vuelve a /estado. */
async function ingresarComoPersonal(page: Page) {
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
  await page.route("**/api/v1/**", (route) => {
    if (route.request().method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    if (route.request().url().includes("/api/v1/sesion")) {
      return responder(route, { tipo: "personal", nombre: "Admin", rol: "Administrador", permisos: [] });
    }
    return responder(route, { title: "No simulado" }, 404);
  });

  await page.goto("/estado");
  await expect(page).toHaveURL(/\/ingresar\?volver=%2Festado$/);
  await page.getByLabel("Email").fill(EMAIL);
  await page.getByRole("textbox", { name: "Contraseña" }).fill("secreta123");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();
  await expect(page).toHaveURL(/\/estado$/);
}

test("la página de estado muestra el sistema operativo", async ({ page }) => {
  await mockApi(page, 200);
  await ingresarComoPersonal(page);

  await expect(page.getByRole("heading", { level: 1, name: "Punto iOS" })).toBeVisible();
  const servidor = page.getByRole("listitem").filter({ hasText: "Servidor" });
  const baseDeDatos = page.getByRole("listitem").filter({ hasText: "Base de datos" });
  await expect(servidor).toContainText("Responde");
  await expect(baseDeDatos).toContainText("Conectada");
});

test("si la base falla, explica cómo resolverlo", async ({ page }) => {
  await mockApi(page, 503);
  await ingresarComoPersonal(page);

  const baseDeDatos = page.getByRole("listitem").filter({ hasText: "Base de datos" });
  await expect(baseDeDatos).toContainText("No disponible");
  await expect(baseDeDatos).toContainText("docker compose up -d");
});
