import { describe, expect, it } from "vitest";
import nextConfig from "../../next.config";

/** Las cabeceras que Next le pone a una ruta: si dos reglas dan la misma, vale la última. */
async function cabecerasDe(ruta: string): Promise<Record<string, string>> {
  const resultado: Record<string, string> = {};
  for (const { source, headers } of await nextConfig.headers!()) {
    // Alcanza para las rutas de next.config.ts: ":path*" es "lo que siga" y el resto ya es una expresión regular.
    if (new RegExp(`^${source.replace("/:path*", "(?:/.*)?")}$`).test(ruta)) {
      for (const { key, value } of headers) resultado[key] = value;
    }
  }
  return resultado;
}

describe("cabeceras de seguridad", () => {
  it("no dice con qué está hecho", () => {
    expect(nextConfig.poweredByHeader).toBe(false);
  });

  it.each(["/", "/ingresar", "/panel", "/reparaciones/o1", "/sw.js", "/seguimiento/ABC"])("%s va con todas", async (ruta) => {
    const cabeceras = await cabecerasDe(ruta);
    expect(cabeceras["X-Content-Type-Options"]).toBe("nosniff");
    expect(cabeceras["Permissions-Policy"]).toContain("camera=()");
    const csp = cabeceras["Content-Security-Policy"].split(";").map((d) => d.trim());
    expect(csp).toEqual(expect.arrayContaining(["frame-ancestors 'self'", "object-src 'none'", "base-uri 'self'", "form-action 'self'"]));
  });

  it("la cámara y el micrófono solo se pueden usar en el testeo", async () => {
    const cabeceras = await cabecerasDe("/testeo");
    expect(cabeceras["Permissions-Policy"]).toContain("camera=(self), microphone=(self)");
    expect(cabeceras["X-Content-Type-Options"]).toBe("nosniff");
    expect((await cabecerasDe("/testeo/otra"))["Permissions-Policy"]).toContain("camera=(), microphone=()");
  });

  it("el portal sigue sin mandar su dirección (lleva el código del cliente)", async () => {
    expect((await cabecerasDe("/seguimiento/ABC"))["Referrer-Policy"]).toBe("no-referrer");
    expect((await cabecerasDe("/tienda"))["Referrer-Policy"]).toBe("strict-origin-when-cross-origin");
  });

  it("al ingreso con Google (/__/auth, que sirve Firebase) no se le agrega nada", async () => {
    expect(await cabecerasDe("/__/auth/handler")).toEqual({});
    expect(await cabecerasDe("/__/auth/iframe")).toEqual({});
  });

  it("no restringe scripts ni conexiones, ni aísla la ventana: rompería el ingreso con Google", async () => {
    const cabeceras = await cabecerasDe("/ingresar");
    expect(cabeceras["Content-Security-Policy"]).not.toMatch(/script-src|connect-src|default-src|frame-src/);
    expect(cabeceras["Cross-Origin-Opener-Policy"]).toBeUndefined();
  });
});
