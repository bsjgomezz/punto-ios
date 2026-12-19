import { describe, expect, it } from "vitest";
import manifest from "./manifest";

describe("manifest", () => {
  it("instala Punto iOS como app que arranca en el panel", () => {
    const m = manifest();
    expect(m.name).toBe("Punto iOS");
    expect(m.short_name).toBe("Punto iOS");
    expect(m.start_url).toBe("/panel");
    expect(m.scope).toBe("/");
    expect(m.display).toBe("standalone");
    expect(m.lang).toBe("es");
    expect(m.background_color).toBe("#07060d");
    expect(m.theme_color).toBe("#07060d");
    expect(m.description).toBe("Reparaciones, ventas, stock y caja del local de iPhone.");
  });

  it("trae los tres íconos: 192 y 512 normales y 512 maskable", () => {
    expect(manifest().icons).toEqual([
      { src: "/icons/icon-192.png", sizes: "192x192", type: "image/png", purpose: "any" },
      { src: "/icons/icon-512.png", sizes: "512x512", type: "image/png", purpose: "any" },
      { src: "/icons/icon-maskable-512.png", sizes: "512x512", type: "image/png", purpose: "maskable" },
    ]);
  });
});
