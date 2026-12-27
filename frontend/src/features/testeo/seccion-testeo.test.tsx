import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SeccionTesteo } from "./seccion-testeo";

const { user } = vi.hoisted(() => ({ user: { getIdToken: async () => "t" } }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user }) }));
vi.mock("@/features/pwa/use-puede-guardar", () => ({ usePuedeGuardar: () => true, tituloSinConexion: () => undefined }));

const TESTEO = {
  id: "t1",
  completadoEn: "2026-12-27T15:00:00Z",
  iniciadoPor: "Bautista",
  pruebas: [
    { codigo: "tactil", nombre: "Táctil", resultado: "anda" },
    { codigo: "microfono", nombre: "Micrófono", resultado: "falla" },
  ],
  notas: "Se oye lejos",
};

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status, headers: { "Content-Type": "application/json" } });

function stubApi(venceEn = "2026-12-27T17:00:00Z") {
  const api = { items: [] as unknown[], pedidos: [] as string[], caida: false };
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      api.pedidos.push(`${init?.method ?? "GET"} ${new URL(url).pathname}`);
      if (api.caida) return json({}, 500);
      return init?.method === "POST" ? json({ id: "t1", codigo: "ABCDEFGHJK", venceEn }, 201) : json({ items: api.items, totalCount: api.items.length });
    }),
  );
  return api;
}

const avanzar = (ms: number) => act(async () => void (await vi.advanceTimersByTimeAsync(ms)));

beforeEach(() => {
  vi.useFakeTimers();
  vi.setSystemTime(new Date("2026-12-27T15:00:00Z"));
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe("Testeo del equipo en la ficha", () => {
  it("muestra el QR y el código, y el resultado aparece solo", async () => {
    const api = stubApi();
    const onGuardado = vi.fn();
    render(<SeccionTesteo ficha="canjes" id="c1" puedeTestear onGuardado={onGuardado} />);
    await avanzar(0);
    expect(screen.getByText("Todavía no se testeó.")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Testear equipo" }));
    await avanzar(0);
    expect(api.pedidos).toContain("POST /api/v1/canjes/c1/testeos");
    expect(screen.getByRole("img", { name: "Código QR del testeo" })).toBeInTheDocument();
    expect(screen.getByText("ABCDE-FGHJK")).toBeInTheDocument();

    await avanzar(4000);
    expect(onGuardado).not.toHaveBeenCalled();
    api.items = [TESTEO];
    await avanzar(4000);
    expect(onGuardado).toHaveBeenCalledOnce();
    expect(screen.queryByText("ABCDE-FGHJK")).toBeNull();
    expect(screen.getByText(/1 falla · 1 anda/)).toBeInTheDocument();
    expect(screen.getByText("Notas: Se oye lejos")).toBeInTheDocument();
    // Las fallas, primero.
    expect(screen.getAllByRole("listitem").map((li) => li.textContent)).toEqual(["MicrófonoFalla", "TáctilAnda"]);

    const antes = api.pedidos.length;
    await avanzar(20000);
    expect(api.pedidos).toHaveLength(antes);
  });

  it("si vence sin usarse, lo dice y deja de preguntar", async () => {
    const api = stubApi("2026-12-27T15:00:06Z");
    render(<SeccionTesteo ficha="celulares" id="c1" puedeTestear />);
    await avanzar(0);
    fireEvent.click(screen.getByRole("button", { name: "Testear equipo" }));
    await avanzar(0);
    await avanzar(8000);
    expect(screen.getByText(/El código venció sin usarse/)).toBeInTheDocument();
    const antes = api.pedidos.length;
    await avanzar(20000);
    expect(api.pedidos).toHaveLength(antes);
  });

  it("sin permiso para testear se ven los resultados, pero no el botón", async () => {
    const api = stubApi();
    api.items = [TESTEO];
    render(<SeccionTesteo ficha="reparaciones" id="o1" puedeTestear={false} />);
    await avanzar(0);
    expect(screen.getByText(/1 falla · 1 anda/)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Testear equipo" })).toBeNull();
  });

  it("si no cargan, lo dice y se puede reintentar", async () => {
    const api = stubApi();
    api.caida = true;
    render(<SeccionTesteo ficha="reparaciones" id="o1" puedeTestear />);
    await avanzar(0);
    expect(screen.getByText(/No se pudieron cargar los testeos/)).toBeInTheDocument();
    api.caida = false;
    fireEvent.click(screen.getByRole("button", { name: "Volver a cargar testeos" }));
    await avanzar(0);
    expect(screen.getByText("Todavía no se testeó.")).toBeInTheDocument();
  });
});
