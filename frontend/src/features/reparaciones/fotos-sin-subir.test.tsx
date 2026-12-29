import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import { NuevaOrdenForm } from "./nueva-orden-form";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const EQUIPO = { id: "d1", clienteId: "c1", marca: "Apple", modelo: "iPhone 13", almacenamiento: null, color: null, imeiSerieEnmascarado: null, observaciones: null };

/** Fotos que el servidor no acepta por ahora, por nombre. */
let fallan: Set<string>;
let subidas: string[];
let ordenes: number;

beforeEach(() => {
  fallan = new Set();
  subidas = [];
  ordenes = 0;
  mocks.getIdToken.mockResolvedValue("t");
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      if (init?.method === "POST" && url.endsWith("/fotos")) {
        const { name } = (init.body as FormData).values().next().value as File;
        if (fallan.has(name)) throw new TypeError("Failed to fetch");
        subidas.push(name);
        return json({ id: name });
      }
      if (init?.method === "POST") {
        ordenes += 1;
        return json({ id: "o25", numero: 25 }, 201);
      }
      return url.endsWith("/dispositivos") ? json([EQUIPO]) : json([]);
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

async function recibirCon(nombres: string[]) {
  const onCreada = vi.fn();
  render(<NuevaOrdenForm cliente={{ id: "c1", nombre: "Ana", apellido: "Pérez" }} onCreada={onCreada} onCancelar={vi.fn()} />);
  await screen.findByRole("radio", { name: /iPhone 13/ });
  fireEvent.change(screen.getByLabelText("Elegir fotos"), { target: { files: nombres.map((n) => new File(["x"], n, { type: "image/jpeg" })) } });
  fireEvent.change(screen.getByLabelText("Problema que cuenta el cliente"), { target: { value: "No carga" } });
  fireEvent.click(screen.getByRole("checkbox", { name: "Pantalla" }));
  fireEvent.click(screen.getByRole("button", { name: "Recibir equipo" }));
  return onCreada;
}

describe("fotos que no subieron al recibir el equipo", () => {
  it("dice cuántas y cuáles, y reintenta solo esas sin crear otra orden", async () => {
    fallan = new Set(["b.jpg", "c.jpg"]);
    const onCreada = await recibirCon(["a.jpg", "b.jpg", "c.jpg"]);

    expect(await screen.findByRole("alert")).toHaveTextContent("2 fotos no subieron (de 3)");
    // El foco se pone en un efecto, que puede correr un instante después de que aparece el aviso.
    await waitFor(() => expect(screen.getByRole("heading", { name: "Equipo recibido: orden 25" })).toHaveFocus());
    expect(screen.queryByText("a.jpg")).not.toBeInTheDocument();
    expect(onCreada).not.toHaveBeenCalled();

    fallan = new Set(["c.jpg"]);
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    await waitFor(() => expect(screen.getByRole("alert")).toHaveTextContent("1 foto no subió (de 3)"));
    expect(screen.getByText("c.jpg")).toBeInTheDocument();

    fallan = new Set();
    fireEvent.click(await screen.findByRole("button", { name: "Reintentar" }));
    await waitFor(() => expect(onCreada).toHaveBeenCalledWith(expect.objectContaining({ id: "o25" })));
    expect(subidas).toEqual(["a.jpg", "b.jpg", "c.jpg"]);
    expect(ordenes).toBe(1);
  });

  it("se puede ir a la orden sin las que faltan", async () => {
    fallan = new Set(["a.jpg"]);
    const onCreada = await recibirCon(["a.jpg"]);
    fireEvent.click(await screen.findByRole("button", { name: "Ir a la orden sin esas fotos" }));
    expect(onCreada).toHaveBeenCalledWith(expect.objectContaining({ id: "o25" }));
  });
});
