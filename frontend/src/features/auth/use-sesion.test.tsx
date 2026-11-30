import { act, cleanup, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return {
    getIdToken,
    user: { getIdToken },
    status: "loading" as string,
    tieneUsuario: true,
  };
});

vi.mock("./auth-provider", () => ({
  useAuth: () => ({
    status: mocks.status,
    user: mocks.tieneUsuario ? mocks.user : null,
  }),
}));

import { destinoTrasIngresar, rutaInternaSegura, useSesion, type Sesion } from "./use-sesion";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

const personal: Sesion = { tipo: "personal", nombre: "Gustavo", rol: "Administrador", permisos: ["usuarios.ver"] };
const cliente: Sesion = { tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" };

function Probe() {
  const { estado, sesion, recargar } = useSesion();
  return (
    <div>
      <p role="status">{estado}</p>
      <p data-testid="nombre">{sesion?.nombre ?? "sin nombre"}</p>
      <button type="button" onClick={recargar}>
        Recargar
      </button>
    </div>
  );
}

beforeEach(() => {
  mocks.status = "loading";
  mocks.tieneUsuario = true;
  mocks.getIdToken.mockResolvedValue("token");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

describe("useSesion", () => {
  it("mantiene cargando mientras Firebase define si hay sesión, sin pedir /sesion", () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    render(<Probe />);

    expect(screen.getByRole("status")).toHaveTextContent("cargando");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("sin sesión de Firebase no consulta el backend", async () => {
    mocks.status = "signedOut";
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    render(<Probe />);

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("sin-sesion"));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("muestra los datos del personal con el token de Firebase", async () => {
    mocks.status = "signedIn";
    const fetchMock = vi.fn((...args: [string, RequestInit?]) => {
      void args;
      return Promise.resolve(json(personal));
    });
    vi.stubGlobal("fetch", fetchMock);
    render(<Probe />);

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("personal"));
    expect(screen.getByTestId("nombre")).toHaveTextContent("Gustavo");
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/sesion$/);
    expect(new Headers(init?.headers).get("Authorization")).toBe("Bearer token");
  });

  it("muestra los datos de una cuenta de cliente", async () => {
    mocks.status = "signedIn";
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json(cliente))));
    render(<Probe />);

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("cliente"));
    expect(screen.getByTestId("nombre")).toHaveTextContent("Ana");
  });

  it("un 401 termina en sin-sesion, nunca en personal", async () => {
    mocks.status = "signedIn";
    vi.stubGlobal("fetch", vi.fn(() => Promise.resolve(json({ title: "No autorizado" }, 401))));
    render(<Probe />);

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("sin-sesion"));
  });

  it("un error del servidor o una respuesta rara también quedan en sin-sesion", async () => {
    mocks.status = "signedIn";
    const fetchMock = vi.fn(() => Promise.resolve(json({ tipo: "otro" })));
    vi.stubGlobal("fetch", fetchMock);
    render(<Probe />);

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("sin-sesion"));
    fetchMock.mockImplementationOnce(() => Promise.reject(new Error("sin red")));
    await act(async () => {
      fireEventClickRecargar();
    });
    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("sin-sesion"));
  });

  it("recargar vuelve a consultar y cancela la pedida anterior al desmontar", async () => {
    mocks.status = "signedIn";
    let señal: AbortSignal | undefined;
    const fetchMock = vi.fn((_url: string, init?: RequestInit) => {
      señal = init?.signal ?? undefined;
      return Promise.resolve(json(cliente));
    });
    vi.stubGlobal("fetch", fetchMock);
    const vista = render(<Probe />);

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent("cliente"));
    const antes = fetchMock.mock.calls.length;
    act(() => screen.getByRole("button", { name: "Recargar" }).click());
    await waitFor(() => expect(fetchMock.mock.calls.length).toBeGreaterThan(antes));

    const señalAnterior = señal;
    vista.unmount();
    expect(señalAnterior?.aborted).toBe(true);
  });

  it("acepta volver solo si es una ruta interna del panel", () => {
    expect(rutaInternaSegura("/clientes/abc?buscar=ana")).toBe("/clientes/abc?buscar=ana");
    expect(rutaInternaSegura("/panel")).toBe("/panel");
    expect(rutaInternaSegura("//sitio.com")).toBeNull();
    expect(rutaInternaSegura("/ingresar")).toBeNull();
    expect(rutaInternaSegura("/\\sitio.com")).toBeNull();
    expect(rutaInternaSegura("https://sitio.com")).toBeNull();
    expect(destinoTrasIngresar(cliente, "/reparaciones")).toBe("/mi-cuenta");
    expect(destinoTrasIngresar(personal, "/reparaciones")).toBe("/reparaciones");
    expect(destinoTrasIngresar(personal, "//sitio.com")).toBe("/panel");
  });
});

function fireEventClickRecargar() {
  screen.getByRole("button", { name: "Recargar" }).click();
}
