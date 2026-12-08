import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { CLAVE_ANIMACIONES, SCRIPT_ANIMACIONES, animacionesActivas, cambiarAnimaciones, preferenciaInicial } from "./animaciones";

function simularEquipo({ reducir = false, nucleos = 8, memoria }: { reducir?: boolean; nucleos?: number; memoria?: number }) {
  vi.stubGlobal("matchMedia", (consulta: string) => ({ matches: reducir && consulta.includes("reduced-motion") }));
  vi.spyOn(navigator, "hardwareConcurrency", "get").mockReturnValue(nucleos);
  Object.defineProperty(navigator, "deviceMemory", { value: memoria, configurable: true });
}

beforeEach(() => {
  localStorage.clear();
  document.documentElement.removeAttribute("data-animaciones");
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("preferencia de animaciones", () => {
  it("sin elección guardada, prende en un equipo común", () => {
    simularEquipo({});
    expect(preferenciaInicial()).toBe(true);
  });

  it.each([
    ["el sistema pide reducir movimiento", { reducir: true }],
    ["el equipo tiene 2 núcleos", { nucleos: 2 }],
    ["el equipo tiene 2 GB de memoria", { memoria: 2 }],
  ])("sin elección guardada, apaga si %s", (_caso, equipo) => {
    simularEquipo(equipo);
    expect(preferenciaInicial()).toBe(false);
  });

  it("la elección guardada manda sobre el equipo", () => {
    simularEquipo({ reducir: true });
    localStorage.setItem(CLAVE_ANIMACIONES, "on");
    expect(preferenciaInicial()).toBe(true);
  });

  it("cambiarlas actualiza <html> y el almacenamiento", () => {
    cambiarAnimaciones(false);
    expect(document.documentElement.getAttribute("data-animaciones")).toBe("off");
    expect(animacionesActivas()).toBe(false);
    expect(localStorage.getItem(CLAVE_ANIMACIONES)).toBe("off");
  });

  it("el script del <head> aplica la misma regla antes de pintar", () => {
    simularEquipo({ nucleos: 2 });
    new Function(SCRIPT_ANIMACIONES)();
    expect(document.documentElement.getAttribute("data-animaciones")).toBe("off");

    localStorage.setItem(CLAVE_ANIMACIONES, "on");
    new Function(SCRIPT_ANIMACIONES)();
    expect(document.documentElement.getAttribute("data-animaciones")).toBe("on");
  });
});
