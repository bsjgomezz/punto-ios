import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { uid: "u", email: "a@b.com", getIdToken } };
});
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user }) }));

import { CelularForm } from "./celular-form";
import { CostosDelCelular } from "./costos-celular";

const MAL_ESCRITO = 'Escribilo como "40.000" o "1.500,50".';
const COSTOS = { costoCompra: 1_250_000.5, gastos: [], totalGastos: 0, costoTotal: 1_250_000.5, gananciaEstimada: null, margenSobreCosto: null, editables: true };

let envios: { ruta: string; cuerpo: Record<string, unknown> }[];

beforeEach(() => {
  envios = [];
  mocks.getIdToken.mockResolvedValue("t");
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      envios.push({ ruta: new URL(url, "http://x").pathname, cuerpo: JSON.parse(String(init?.body)) });
      return new Response(JSON.stringify(COSTOS));
    }),
  );
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

const escribir = (etiqueta: string, valor: string) => fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: valor } });

const ESCRITOS = [
  ["45.000", 45000],
  ["1.250.000", 1250000],
  ["45000,50", 45000.5],
  ["45.000,50", 45000.5],
] as const;

describe("precio de venta del celular", () => {
  function abrir() {
    const guardar = vi.fn((...argumentos: [string, { precioVenta?: number; saludBateria?: number }, string]) => Promise.reject(argumentos));
    render(<CelularForm titulo="Cargar celular" etiquetaGuardar="Guardar" puedeDefinirPrecio guardar={guardar} onGuardado={vi.fn()} onCancelar={vi.fn()} />);
    escribir("Modelo", "iPhone 13");
    escribir("Almacenamiento", "128 GB");
    escribir("Estado físico", "bueno");
    escribir("IMEI", "356938035643809");
    return guardar;
  }
  const enviar = () => fireEvent.submit(screen.getByRole("form", { name: "Cargar celular" }));

  it.each(ESCRITOS)("«%s» es %d", async (texto, monto) => {
    const guardar = abrir();
    escribir("Precio de venta", texto);
    enviar();
    await waitFor(() => expect(guardar).toHaveBeenCalled());
    expect(guardar.mock.calls[0][1].precioVenta).toBe(monto);
  });

  it("uno dudoso no se guarda y lo dice", async () => {
    const guardar = abrir();
    escribir("Precio de venta", "45.00");
    expect(screen.getByText(MAL_ESCRITO)).toBeInTheDocument();
    enviar();
    expect(await screen.findByRole("alert")).toHaveTextContent("El precio de venta");
    expect(guardar).not.toHaveBeenCalled();
  });

  it("la batería tiene que ser un entero de 0 a 100", async () => {
    const guardar = abrir();
    for (const mala of ["101", "1.000", "88.5"]) {
      escribir("Salud de batería en % (opcional)", mala);
      enviar();
      expect(await screen.findByRole("alert")).toHaveTextContent("La salud de la batería va de 0 a 100 %.");
    }
    expect(guardar).not.toHaveBeenCalled();
  });
});

describe("costos del celular", () => {
  const abrir = () =>
    render(
      <CostosDelCelular celularId="c1" estado="disponible" precioVenta={null} costos={COSTOS} venta={null} puedeGestionar onCambio={vi.fn()} onRecalculada={vi.fn()} />,
    );

  it.each(ESCRITOS)("un gasto de «%s» es de %d", async (texto, monto) => {
    abrir();
    escribir("Concepto", "Batería");
    escribir("Monto", texto);
    fireEvent.click(screen.getByRole("button", { name: "Agregar gasto" }));
    await waitFor(() => expect(envios).toEqual([expect.objectContaining({ cuerpo: { concepto: "Batería", monto } })]));
  });

  it("el costo de compra se ve y se guarda como se escribe acá; vacío lo borra y uno dudoso no se manda", async () => {
    abrir();
    fireEvent.click(screen.getByRole("button", { name: "Editar costo" }));
    expect(screen.getByLabelText("Costo de compra")).toHaveValue("1.250.000,5");
    escribir("Costo de compra", "38.0000");
    expect(screen.getByText(MAL_ESCRITO)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Guardar costo" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("El costo de compra");
    expect(envios).toEqual([]);

    escribir("Costo de compra", "380.000");
    fireEvent.click(screen.getByRole("button", { name: "Guardar costo" }));
    await waitFor(() => expect(envios).toEqual([expect.objectContaining({ cuerpo: { costoCompra: 380000 } })]));
  });
});
