import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { MENSAJE_ACTUALIZAR, RegistrarSw, urlDelServiceWorker } from "./registrar-sw";

type Escuchas = Record<string, ((event?: Event) => void)[]>;

function emisor() {
  const escuchas: Escuchas = {};
  return {
    escuchas,
    addEventListener: vi.fn((tipo: string, fn: (event?: Event) => void) => {
      (escuchas[tipo] ??= []).push(fn);
    }),
    removeEventListener: vi.fn((tipo: string, fn: (event?: Event) => void) => {
      escuchas[tipo] = (escuchas[tipo] ?? []).filter((f) => f !== fn);
    }),
    emitir(tipo: string) {
      (escuchas[tipo] ?? []).forEach((fn) => fn());
    },
  };
}

function workerSimulado(state: string = "installed") {
  return { ...emisor(), state, postMessage: vi.fn() };
}

/** `navigator.serviceWorker` simulado; `waiting` es el worker nuevo que espera, si hay. */
function simularServiceWorker({
  waiting = null,
  controller = {},
}: {
  waiting?: ReturnType<typeof workerSimulado> | null;
  controller?: object | null;
} = {}) {
  const registro = {
    ...emisor(),
    waiting,
    installing: null as ReturnType<typeof workerSimulado> | null,
    update: vi.fn(() => Promise.resolve()),
  };
  const contenedor = {
    ...emisor(),
    controller,
    register: vi.fn(() => Promise.resolve(registro)),
    getRegistrations: vi.fn(() => Promise.resolve([] as { unregister: () => Promise<boolean> }[])),
  };
  Object.defineProperty(navigator, "serviceWorker", { value: contenedor, configurable: true });
  return { registro, contenedor };
}

afterEach(() => {
  cleanup();
  vi.unstubAllEnvs();
  vi.restoreAllMocks();
  Reflect.deleteProperty(navigator, "serviceWorker");
});

describe("urlDelServiceWorker", () => {
  it("lleva la versión del build en la URL", () => {
    expect(urlDelServiceWorker("abc 1")).toBe("/sw.js?v=abc%201");
    expect(urlDelServiceWorker(undefined)).toBe("/sw.js");
  });
});

describe("RegistrarSw", () => {
  it("en producción registra /sw.js y no muestra nada si no hay versión nueva", async () => {
    vi.stubEnv("NODE_ENV", "production");
    const { contenedor } = simularServiceWorker();
    await act(async () => {
      render(<RegistrarSw />);
    });
    expect(contenedor.register).toHaveBeenCalledTimes(1);
    expect(contenedor.register.mock.calls[0]).toEqual([expect.stringMatching(/^\/sw\.js/)]);
    expect(screen.queryByText("Hay una versión nueva de Punto iOS")).toBeNull();
  });

  it("fuera de producción no registra (y saca un worker viejo que haya quedado)", async () => {
    vi.stubEnv("NODE_ENV", "development");
    const { contenedor } = simularServiceWorker();
    const viejo = { unregister: vi.fn(() => Promise.resolve(true)) };
    contenedor.getRegistrations.mockResolvedValue([viejo]);
    await act(async () => {
      render(<RegistrarSw />);
    });
    expect(contenedor.register).not.toHaveBeenCalled();
    expect(viejo.unregister).toHaveBeenCalled();
  });

  it("con un worker en espera muestra el aviso, y Actualizar le manda ACTUALIZAR", async () => {
    vi.stubEnv("NODE_ENV", "production");
    const enEspera = workerSimulado();
    simularServiceWorker({ waiting: enEspera });
    await act(async () => {
      render(<RegistrarSw />);
    });

    expect(screen.getByRole("status")).toHaveTextContent("Hay una versión nueva de Punto iOS");
    fireEvent.click(screen.getByRole("button", { name: "Actualizar" }));
    expect(enEspera.postMessage).toHaveBeenCalledWith(MENSAJE_ACTUALIZAR);
    expect(MENSAJE_ACTUALIZAR).toEqual({ tipo: "ACTUALIZAR" });
  });

  it("la primera instalación (sin controlador) no se anuncia como versión nueva", async () => {
    vi.stubEnv("NODE_ENV", "production");
    simularServiceWorker({ waiting: workerSimulado(), controller: null });
    await act(async () => {
      render(<RegistrarSw />);
    });
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("avisa cuando una versión nueva termina de instalarse mientras la página está abierta", async () => {
    vi.stubEnv("NODE_ENV", "production");
    const { registro } = simularServiceWorker();
    await act(async () => {
      render(<RegistrarSw />);
    });
    expect(screen.queryByRole("status")).toBeNull();

    const nuevo = workerSimulado("installing");
    registro.installing = nuevo;
    act(() => registro.emitir("updatefound"));
    registro.waiting = nuevo;
    nuevo.state = "installed";
    act(() => nuevo.emitir("statechange"));

    expect(screen.getByRole("status")).toHaveTextContent("Hay una versión nueva de Punto iOS");
  });

  it("al cambiar de controlador recarga una sola vez", async () => {
    vi.stubEnv("NODE_ENV", "production");
    const recargar = vi.fn();
    vi.spyOn(window, "location", "get").mockReturnValue({ ...window.location, reload: recargar });
    const { contenedor } = simularServiceWorker({ waiting: workerSimulado() });
    await act(async () => {
      render(<RegistrarSw />);
    });
    contenedor.emitir("controllerchange");
    contenedor.emitir("controllerchange");
    expect(recargar).toHaveBeenCalledTimes(1);
  });
});
