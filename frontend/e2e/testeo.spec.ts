import { expect, test, type Page } from "@playwright/test";

/* Testeo del equipo, con cámara y micrófono simulados por Chromium. El backend se simula con page.route. */
test.use({
  permissions: ["camera", "microphone"],
  launchOptions: { args: ["--use-fake-ui-for-media-stream", "--use-fake-device-for-media-stream"] },
});

const CORS = { "access-control-allow-origin": "*", "access-control-allow-headers": "*", "access-control-allow-methods": "*" };

async function simularApi(page: Page) {
  const guardados: { codigo: string; resultados: { codigo: string; resultado: string }[] }[] = [];
  await page.route("**/api/v1/publico/testeos/*", async (route) => {
    if (route.request().method() === "OPTIONS") return route.fulfill({ status: 204, headers: CORS });
    if (route.request().url().endsWith("/resultado")) guardados.push(route.request().postDataJSON());
    return route.fulfill({ headers: CORS, json: { equipo: "Apple iPhone 13 128 GB", venceEn: "2099-01-01T00:00:00Z" } });
  });
  return guardados;
}

const titulo = (page: Page, name: string) => expect(page.getByRole("heading", { level: 1, name })).toBeVisible();
const anda = (page: Page) => page.getByRole("button", { name: "Anda", exact: true }).click();

test("de punta a punta: táctil, pantalla, cámaras, parlante, micrófono y guardar", async ({ page }) => {
  const guardados = await simularApi(page);
  const respuesta = await page.goto("/testeo#ABCDEFGHJK");
  expect(respuesta!.headers()["permissions-policy"]).toContain("camera=(self), microphone=(self)");

  await titulo(page, "Táctil");
  await page.getByRole("button", { name: "Empezar" }).click();
  const { width, height } = (await page.getByTestId("lienzo").boundingBox())!;
  await page.mouse.move(2, 2);
  await page.mouse.down();
  for (let y = 2, ida = true; y < height + 20; y += 20, ida = !ida) {
    const fila = Math.min(y, height - 2);
    await page.mouse.move(ida ? 2 : width - 2, fila);
    await page.mouse.move(ida ? width - 2 : 2, fila);
  }
  await page.mouse.up();
  await expect(page.getByText("Se pintó toda la pantalla")).toBeVisible();
  await anda(page);

  await titulo(page, "Pantalla");
  await page.getByRole("button", { name: "Ver los colores" }).click();
  for (const color of ["blanco", "negro", "rojo", "verde", "azul"]) {
    await page.getByRole("button", { name: `Pantalla en ${color}. Tocá para seguir` }).click();
  }
  await anda(page);

  for (const camara of ["Cámara trasera", "Cámara frontal"]) {
    await titulo(page, camara);
    await expect
      .poll(() => page.getByLabel("Lo que ve la cámara").evaluate((v: HTMLVideoElement) => v.videoWidth > 0 && v.currentTime > 0))
      .toBe(true);
    await anda(page);
  }

  await titulo(page, "Parlante");
  await page.getByRole("button", { name: "Reproducir" }).click();
  await expect(page.locator(".testeo-prueba [role=alert]")).toHaveCount(0);
  await anda(page);

  await titulo(page, "Micrófono");
  await page.getByRole("button", { name: "Grabar" }).click();
  await page.getByRole("button", { name: "Escuchar" }).click({ timeout: 15_000 });
  await expect(page.locator(".testeo-prueba [role=alert]")).toHaveCount(0);
  await page.getByRole("button", { name: "Falla", exact: true }).click();

  await titulo(page, "Sensor de movimiento");
  await page.getByRole("button", { name: "Ir al resumen" }).click();
  await titulo(page, "Resumen");
  await expect(page.getByText("1 falla · 5 andan · 8 sin probar")).toBeVisible();
  await page.getByRole("button", { name: "Guardar" }).click();
  await titulo(page, "Testeo guardado");
  expect(guardados).toHaveLength(1);
  expect(guardados[0].resultados.find((r) => r.codigo === "microfono")!.resultado).toBe("falla");
});

test("sin poder escanear el QR se escribe el código", async ({ page }) => {
  await simularApi(page);
  await page.goto("/testeo");
  await page.getByLabel("Código que aparece debajo del QR").fill("abcde-fghjk");
  await page.getByRole("button", { name: "Empezar" }).click();
  await titulo(page, "Táctil");
});
