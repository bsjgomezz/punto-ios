import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Marca } from "@/components/marca";
import { BotonInstalar, equipoDelNavegador } from "./boton-instalar";
import { InstalacionProvider } from "./instalacion";

const UA_IPHONE =
  "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1";
const UA_ANDROID =
  "Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";
const UA_PC = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

type VentanaPrueba = Window & { __puntoiosInstalar?: unknown; __puntoiosInstalada?: boolean };

function simularNavegador({ userAgent = UA_PC, standalone = false }: { userAgent?: string; standalone?: boolean }) {
  vi.spyOn(navigator, "userAgent", "get").mockReturnValue(userAgent);
  vi.stubGlobal("matchMedia", (consulta: string) => ({
    matches: standalone && consulta.includes("display-mode: standalone"),
    addEventListener: () => {},
    removeEventListener: () => {},
  }));
}

/** Simula el `beforeinstallprompt` de Chrome: un evento con `prompt` y `userChoice`. */
function ofrecerInstalacion(outcome: "accepted" | "dismissed" = "accepted") {
  const evento = new Event("beforeinstallprompt", { cancelable: true }) as Event & {
    prompt: () => Promise<void>;
    userChoice: Promise<{ outcome: string }>;
  };
  evento.prompt = vi.fn(() => Promise.resolve());
  evento.userChoice = Promise.resolve({ outcome });
  act(() => {
    window.dispatchEvent(evento);
  });
  return evento;
}

function abrir() {
  fireEvent.click(screen.getByRole("button", { name: "Instalar app" }));
  return screen.getByRole("dialog", { name: "Instalar Punto iOS" });
}

beforeEach(() => {
  const w = window as VentanaPrueba;
  delete w.__puntoiosInstalar;
  delete w.__puntoiosInstalada;
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("equipoDelNavegador", () => {
  it("reconoce iPhone, iPad (que se presenta como Mac táctil), Android y computadora", () => {
    expect(equipoDelNavegador(UA_IPHONE)).toBe("iphone");
    expect(equipoDelNavegador("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Safari/605.1.15", 5)).toBe("iphone");
    expect(equipoDelNavegador("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) Safari/605.1.15", 0)).toBe("computadora");
    expect(equipoDelNavegador(UA_ANDROID)).toBe("android");
    expect(equipoDelNavegador(UA_PC)).toBe("computadora");
  });
});

describe("BotonInstalar", () => {
  it("aparece junto a la marca, sin tapar el nombre", () => {
    simularNavegador({});
    render(<Marca />);
    expect(screen.getByText("Punto iOS")).toHaveClass("brand");
    expect(screen.getByRole("button", { name: "Instalar app" })).toHaveAttribute("aria-haspopup", "dialog");
  });

  it("no aparece si ya se abrió como app instalada (Android y computadora)", () => {
    simularNavegador({ standalone: true });
    render(<Marca />);
    expect(screen.getByText("Punto iOS")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Instalar app" })).toBeNull();
  });

  it("no aparece en el iPhone si se abrió desde la pantalla de inicio (navigator.standalone)", () => {
    simularNavegador({ userAgent: UA_IPHONE });
    Object.defineProperty(navigator, "standalone", { value: true, configurable: true });
    try {
      render(<BotonInstalar />);
      expect(screen.queryByRole("button", { name: "Instalar app" })).toBeNull();
    } finally {
      Object.defineProperty(navigator, "standalone", { value: undefined, configurable: true });
    }
  });

  it("abre el diálogo con el ícono, las tres pestañas y los pasos; Escape lo cierra y el foco vuelve", () => {
    simularNavegador({});
    render(<BotonInstalar />);
    const dialogo = abrir();

    expect(dialogo).toHaveAttribute("aria-modal", "true");
    expect(dialogo.querySelector("img")).toHaveAttribute("src", "/icons/icon-192.png");
    expect(within(dialogo).getByRole("tablist").querySelectorAll('[role="tab"]')).toHaveLength(3);
    expect(within(dialogo).getAllByRole("tab").map((t) => t.textContent)).toEqual(["iPhone", "Android", "Computadora"]);
    expect(within(dialogo).getByRole("tabpanel").querySelector("ol")).not.toBeNull();
    expect(screen.getByRole("button", { name: "Instalar app" })).toHaveAttribute("aria-expanded", "true");
    // El foco entra al diálogo.
    expect(dialogo.contains(document.activeElement)).toBe(true);

    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.getByRole("button", { name: "Instalar app" })).toHaveFocus();
  });

  it("el botón Cerrar también cierra el diálogo", () => {
    simularNavegador({});
    render(<BotonInstalar />);
    const dialogo = abrir();
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar" }));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it.each([
    [UA_IPHONE, "iPhone", /Agregar a inicio/],
    [UA_ANDROID, "Android", /Agregar a la pantalla principal/],
    [UA_PC, "Computadora", /menú de inicio/],
  ])("abre en la pestaña del equipo (%#: %s)", (userAgent, pestana, paso) => {
    simularNavegador({ userAgent });
    render(<BotonInstalar />);
    const dialogo = abrir();
    expect(within(dialogo).getByRole("tab", { name: pestana })).toHaveAttribute("aria-selected", "true");
    expect(within(dialogo).getByRole("tabpanel")).toHaveTextContent(paso);
  });

  it("las flechas cambian de pestaña", () => {
    simularNavegador({ userAgent: UA_IPHONE });
    render(<BotonInstalar />);
    const dialogo = abrir();
    fireEvent.keyDown(within(dialogo).getByRole("tab", { name: "iPhone" }), { key: "ArrowRight" });
    const android = within(dialogo).getByRole("tab", { name: "Android" });
    expect(android).toHaveAttribute("aria-selected", "true");
    expect(android).toHaveFocus();
    fireEvent.click(within(dialogo).getByRole("tab", { name: "Computadora" }));
    expect(within(dialogo).getByRole("tabpanel")).toHaveTextContent(/Chrome o Edge/);
  });

  it("sin el aviso del navegador no muestra Instalar ahora", () => {
    simularNavegador({});
    render(
      <InstalacionProvider>
        <BotonInstalar />
      </InstalacionProvider>,
    );
    const dialogo = abrir();
    expect(within(dialogo).queryByRole("button", { name: "Instalar ahora" })).toBeNull();
  });

  it("si el navegador ofreció instalar, Instalar ahora llama a prompt() y cierra al aceptar", async () => {
    simularNavegador({ userAgent: UA_ANDROID });
    render(
      <InstalacionProvider>
        <BotonInstalar />
      </InstalacionProvider>,
    );
    const evento = ofrecerInstalacion("accepted");
    expect(evento.defaultPrevented).toBe(true);

    const dialogo = abrir();
    await act(async () => {
      fireEvent.click(within(dialogo).getByRole("button", { name: "Instalar ahora" }));
    });

    expect(evento.prompt).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("después de instalar (appinstalled) el botón desaparece", () => {
    simularNavegador({});
    render(
      <InstalacionProvider>
        <BotonInstalar />
      </InstalacionProvider>,
    );
    expect(screen.getByRole("button", { name: "Instalar app" })).toBeInTheDocument();
    act(() => {
      window.dispatchEvent(new Event("appinstalled"));
    });
    expect(screen.queryByRole("button", { name: "Instalar app" })).toBeNull();
  });
});
