import { expect, test } from "@playwright/test";

test("sin sesión, /panel redirige a /ingresar", async ({ page }) => {
  await page.goto("/panel");

  // Lleva `volver` para regresar al panel después de ingresar (RequirePersonal).
  await expect(page).toHaveURL(/\/ingresar\?volver=%2Fpanel$/);
  await expect(page.getByRole("heading", { level: 1, name: "Ingresar" })).toBeVisible();
});

test("el formulario pide completar los campos", async ({ page }) => {
  await page.goto("/ingresar");

  await page.getByRole("button", { name: "Ingresar", exact: true }).click();

  await expect(page.getByRole("alert").filter({ hasText: "Ingresá tu email y tu contraseña." })).toBeVisible();
});

test("credenciales incorrectas muestran un error claro", async ({ page }) => {
  // Se simula la respuesta de Firebase para que la prueba no dependa de internet ni de cuentas reales.
  await page.route("**/identitytoolkit.googleapis.com/**", (route) =>
    route.fulfill({
      status: 400,
      contentType: "application/json",
      headers: {
        "access-control-allow-origin": "*",
        "access-control-allow-headers": "*",
        "access-control-allow-methods": "*",
      },
      body: JSON.stringify({
        error: {
          code: 400,
          message: "INVALID_LOGIN_CREDENTIALS",
          errors: [{ message: "INVALID_LOGIN_CREDENTIALS", domain: "global", reason: "invalid" }],
        },
      }),
    }),
  );
  await page.goto("/ingresar");

  await page.getByLabel("Email").fill("alguien@ejemplo.com");
  // getByLabel("Contraseña") también encuentra el botón "Mostrar contraseña".
  await page.getByRole("textbox", { name: "Contraseña" }).fill("incorrecta");
  await page.getByRole("button", { name: "Ingresar", exact: true }).click();

  await expect(page.getByRole("alert").filter({ hasText: "Email o contraseña incorrectos." })).toBeVisible();
  await expect(page).toHaveURL(/\/ingresar$/);
});

test("olvidé mi contraseña: pide a Firebase el correo, en español, y lo avisa", async ({ page }) => {
  let pedido: { cuerpo: unknown; idioma: string | undefined } | null = null;
  await page.route("**/identitytoolkit.googleapis.com/**", (route) => {
    const request = route.request();
    const headers = {
      "access-control-allow-origin": "*",
      "access-control-allow-headers": "*, x-firebase-locale, x-client-version, content-type, x-firebase-gmpid",
      "access-control-allow-methods": "*",
    };
    if (request.method() === "OPTIONS") return route.fulfill({ status: 204, headers });
    if (request.url().includes("accounts:sendOobCode")) {
      pedido = { cuerpo: request.postDataJSON(), idioma: request.headers()["x-firebase-locale"] };
    }
    return route.fulfill({ status: 200, contentType: "application/json", headers, body: JSON.stringify({ email: "ana@ejemplo.com" }) });
  });
  await page.goto("/ingresar");
  await page.getByLabel("Email").fill("ana@ejemplo.com");
  await page.getByRole("button", { name: "¿Olvidaste tu contraseña?" }).click();
  await page.getByRole("button", { name: "Mandar correo" }).click();

  await expect(page.getByRole("status").filter({ hasText: "Si hay una cuenta con ana@ejemplo.com" })).toBeVisible();
  expect(pedido).toMatchObject({
    cuerpo: { requestType: "PASSWORD_RESET", email: "ana@ejemplo.com", continueUrl: expect.stringMatching(/\/ingresar$/) },
    idioma: "es",
  });
});
