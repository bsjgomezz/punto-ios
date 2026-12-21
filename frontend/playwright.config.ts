import { defineConfig, devices } from "@playwright/test";

export default defineConfig({
  testDir: "./e2e",
  fullyParallel: true,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL: "http://localhost:3000",
    trace: "on-first-retry",
  },
  projects: [
    { name: "escritorio", use: { ...devices["Desktop Chrome"] } },
    { name: "celular", use: { ...devices["Pixel 7"] } },
  ],
  webServer: {
    command: "npm run dev",
    url: "http://localhost:3000",
    reuseExistingServer: true,
    timeout: 120_000,
    /*
     * Firebase y el backend se simulan con page.route, así que alcanza con una configuración de Firebase de prueba
     * (proyecto "e2e", el mismo de los tokens simulados). Sin ella `npm run dev` depende de frontend/.env.local: si
     * falta, el formulario de ingreso muestra "Falta la configuración de Firebase" y no se puede ingresar.
     */
    env: {
      NEXT_PUBLIC_FIREBASE_API_KEY: "e2e-api-key",
      NEXT_PUBLIC_FIREBASE_AUTH_DOMAIN: "e2e.firebaseapp.com",
      NEXT_PUBLIC_FIREBASE_PROJECT_ID: "e2e",
    },
  },
});
