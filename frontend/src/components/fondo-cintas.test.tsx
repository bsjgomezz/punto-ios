import { cleanup, render } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { FondoCintas } from "./fondo-cintas";

function simularVisibilidad(estado: DocumentVisibilityState) {
  vi.spyOn(document, "visibilityState", "get").mockReturnValue(estado);
  document.dispatchEvent(new Event("visibilitychange"));
}

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("FondoCintas", () => {
  it("es decorativo y tiene la imagen base, la capa de flujo, el barrido y la viñeta", () => {
    const { container } = render(<FondoCintas />);
    const raiz = container.querySelector(".fc-raiz");

    expect(raiz).toHaveAttribute("aria-hidden", "true");
    expect(raiz?.querySelector(".fc-base .fc-deriva")).not.toBeNull();
    expect(raiz?.querySelector(".fc-flujo")).not.toBeNull();
    expect(raiz?.querySelector(".fc-barrido")).not.toBeNull();
    expect(raiz?.querySelector(".fc-vineta")).not.toBeNull();
  });

  it("pausa las animaciones mientras la pestaña está oculta", () => {
    const { container } = render(<FondoCintas />);
    const raiz = container.querySelector(".fc-raiz");
    expect(raiz).not.toHaveAttribute("data-oculto");

    simularVisibilidad("hidden");
    expect(raiz).toHaveAttribute("data-oculto");

    simularVisibilidad("visible");
    expect(raiz).not.toHaveAttribute("data-oculto");
  });
});
