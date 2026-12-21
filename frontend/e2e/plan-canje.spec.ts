import { expect, test } from "@playwright/test";

test("sin sesión, /plan-canje?equipo=c1 muestra el plan y ofrece ingresar volviendo al plan", async ({ page }) => {
  await page.goto("/plan-canje?equipo=c1");

  await expect(page.getByRole("heading", { level: 1, name: "Plan canje" })).toBeVisible();
  await expect(page.getByRole("link", { name: "Ingresar o crear cuenta" })).toHaveAttribute(
    "href",
    "/ingresar?volver=%2Fplan-canje%3Fequipo%3Dc1",
  );
});
