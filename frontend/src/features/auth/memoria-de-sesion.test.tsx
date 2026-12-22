import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => ({ user: { uid: "u1", getIdToken: async () => "token" } }));
vi.mock("./auth-provider", () => ({ useAuth: () => ({ status: "signedIn", user: mocks.user }) }));

import { crearMemoriaDeSesion, MemoriaDeSesionContext, VIGENCIA_DE_SESION_MS } from "./memoria-de-sesion";
import { useSesion, type Sesion, type SesionPersonal } from "./use-sesion";

const personal: SesionPersonal = { tipo: "personal", nombre: "Gustavo", rol: "Administrador", permisos: [] };

function Pantalla() {
  const { estado, recargar } = useSesion();
  return (
    <button type="button" onClick={recargar}>
      {estado}
    </button>
  );
}

function servidor(sesion: Sesion) {
  const fetchMock = vi.fn(async () => new Response(JSON.stringify(sesion)));
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

let memoria = crearMemoriaDeSesion();
/** Abre otra pantalla, como al tocar una pestaña. */
function abrir() {
  cleanup();
  render(
    <MemoriaDeSesionContext.Provider value={memoria}>
      <Pantalla />
    </MemoriaDeSesionContext.Provider>,
  );
}
const boton = () => screen.getByRole("button");

beforeEach(() => {
  memoria = crearMemoriaDeSesion();
  mocks.user = { uid: "u1", getIdToken: async () => "token" };
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("la sesión confirmada se reusa entre pantallas", () => {
  it("cambiar de pantalla no vuelve a consultar ni muestra la espera", async () => {
    const fetchMock = servidor(personal);
    abrir();
    await waitFor(() => expect(boton()).toHaveTextContent("personal"));
    for (let i = 0; i < 5; i++) {
      abrir();
      expect(boton()).toHaveTextContent("personal");
    }
    await Promise.resolve();
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("vencida, vuelve a consultar", async () => {
    const fetchMock = servidor(personal);
    abrir();
    await waitFor(() => expect(boton()).toHaveTextContent("personal"));
    const despues = Date.now() + VIGENCIA_DE_SESION_MS;
    vi.spyOn(Date, "now").mockReturnValue(despues);
    abrir();
    expect(boton()).toHaveTextContent("cargando");
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
  });

  it("recargar siempre consulta", async () => {
    const fetchMock = servidor(personal);
    abrir();
    await waitFor(() => expect(boton()).toHaveTextContent("personal"));
    fireEvent.click(boton());
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
  });

  it("no sirve para otra cuenta, sin internet ni después de cerrar sesión", () => {
    memoria.guardar("u1", personal);
    expect(memoria.leer("u1")).toEqual(personal);
    expect(memoria.leer("u2")).toBeNull();
    expect(memoria.leer(undefined)).toBeNull();
    const red = vi.spyOn(navigator, "onLine", "get").mockReturnValue(false);
    expect(memoria.leer("u1")).toBeNull();
    red.mockRestore();
    memoria.olvidar();
    expect(memoria.leer("u1")).toBeNull();
  });

  it("la de un cliente no se guarda", async () => {
    const fetchMock = servidor({ tipo: "cliente", email: "ana@gmail.com", nombre: "Ana" });
    abrir();
    await waitFor(() => expect(boton()).toHaveTextContent("cliente"));
    abrir();
    expect(boton()).toHaveTextContent("cargando");
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
  });
});
