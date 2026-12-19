import { act, cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AvisoConexion } from "./aviso-conexion";
import { ConexionProvider } from "./conexion-provider";
import { INTERVALO_SIN_SERVIDOR_MS, useConexion } from "./use-conexion";
import { MOTIVO_SIN_CONEXION, usePuedeGuardar } from "./use-puede-guardar";

let enLinea = true;

function Estado() {
  const estado = useConexion();
  const puedeGuardar = usePuedeGuardar();
  return (
    <>
      <p data-testid="estado">{estado}</p>
      <button type="button" disabled={!puedeGuardar} title={puedeGuardar ? undefined : MOTIVO_SIN_CONEXION}>
        Guardar
      </button>
    </>
  );
}

function montar() {
  return render(
    <ConexionProvider>
      <Estado />
      <AvisoConexion />
    </ConexionProvider>,
  );
}

const estado = () => screen.getByTestId("estado").textContent;

/** Deja correr las promesas pendientes (el sondeo a /health). */
async function vaciar() {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
    await Promise.resolve();
  });
}

beforeEach(() => {
  enLinea = true;
  vi.spyOn(window.navigator, "onLine", "get").mockImplementation(() => enLinea);
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

describe("useConexion / ConexionProvider", () => {
  it("sin provider vale en línea (nunca bloquea por accidente)", () => {
    render(<Estado />);
    expect(estado()).toBe("en-linea");
    expect(screen.getByRole("button", { name: "Guardar" })).toBeEnabled();
  });

  it("con el servidor respondiendo queda en línea, sin franja, y consulta /health una sola vez", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response("", { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    montar();
    await vaciar();

    expect(estado()).toBe("en-linea");
    expect(String(fetchMock.mock.calls[0][0])).toMatch(/\/health$/);
    expect(fetchMock).toHaveBeenCalledTimes(1);
    expect(screen.getByRole("status")).toBeEmptyDOMElement();
  });

  it("cambia con offline/online y reactiva los botones solo, sin recargar", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 200 })));
    montar();
    await vaciar();

    enLinea = false;
    act(() => {
      window.dispatchEvent(new Event("offline"));
    });
    expect(estado()).toBe("sin-internet");
    expect(screen.getByRole("button", { name: "Guardar" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Guardar" })).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    expect(screen.getByRole("status")).toHaveTextContent(
      "Sin conexión. Podés ver el stock; para cobrar, abrir o cerrar la caja o cargar gastos esperá a que vuelva internet.",
    );

    enLinea = true;
    act(() => {
      window.dispatchEvent(new Event("online"));
    });
    await vaciar();
    expect(estado()).toBe("en-linea");
    expect(screen.getByRole("button", { name: "Guardar" })).toBeEnabled();
  });

  it("distingue el servidor caído (hay internet) y lo vuelve a consultar cada 30 s hasta que responde", async () => {
    vi.useFakeTimers();
    const fetchMock = vi.fn().mockRejectedValue(new TypeError("Failed to fetch"));
    vi.stubGlobal("fetch", fetchMock);

    montar();
    await vaciar();

    expect(estado()).toBe("sin-servidor");
    expect(screen.getByRole("status")).toHaveTextContent(
      "No se puede conectar con el servidor del local. Revisá que la notebook esté prendida.",
    );
    expect(screen.getByRole("button", { name: "Guardar" })).toBeDisabled();
    expect(fetchMock).toHaveBeenCalledTimes(1);

    fetchMock.mockResolvedValue(new Response("", { status: 200 }));
    await act(async () => {
      await vi.advanceTimersByTimeAsync(INTERVALO_SIN_SERVIDOR_MS);
    });
    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(estado()).toBe("en-linea");

    // Con todo andando no se consulta en loop.
    await act(async () => {
      await vi.advanceTimersByTimeAsync(INTERVALO_SIN_SERVIDOR_MS * 3);
    });
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });

  it("un 5xx de /health también cuenta como servidor caído", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue(new Response("", { status: 503 })));
    montar();
    await vaciar();
    expect(estado()).toBe("sin-servidor");
  });

  it("vuelve a consultar al volver a la pestaña", async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response("", { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);
    montar();
    await vaciar();

    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));
    vi.spyOn(document, "visibilityState", "get").mockReturnValue("visible");
    act(() => {
      document.dispatchEvent(new Event("visibilitychange"));
    });
    await vaciar();

    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(estado()).toBe("sin-servidor");
  });

  it("sin internet no consulta al servidor", async () => {
    enLinea = false;
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    montar();
    await vaciar();

    expect(estado()).toBe("sin-internet");
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
