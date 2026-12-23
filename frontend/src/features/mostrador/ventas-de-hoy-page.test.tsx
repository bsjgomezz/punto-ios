import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn(async () => "t");
  return { user: { uid: "u1", email: "a@b.com", getIdToken } };
});
vi.mock("next/navigation", () => import("@/features/panel/navegacion.test-utils"));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { PermisosDeSesionContext } from "@/features/auth/permisos-de-sesion";
import type { VentaResumen } from "@/features/celulares/reservas-api";
import { hoyEnArgentina } from "@/features/compras/api";
import type { VentaDeMostrador } from "./api";
import { celularDeVenta, json, listado, pesos, venta } from "./ejemplos.test-utils";
import { VentasDeHoyPage } from "./ventas-de-hoy-page";

const REGISTRA = ["ventas_mostrador.registrar"];
const ANULA = [...REGISTRA, "ventas_mostrador.anular", "celulares.ver"];

const conSena: VentaResumen = {
  id: "vc1",
  celularId: "c9",
  marca: "Apple",
  modelo: "iPhone 11",
  almacenamiento: "64 GB",
  color: "Rojo",
  cliente: { id: "cl1", nombre: "Pérez, Ana", telefono: "3498 1" },
  precioFinal: 500000,
  senaAplicada: 100000,
  saldo: 400000,
  metodoPagoSaldo: "efectivo",
  garantia: "30_dias",
  garantiaVenceEn: "2027-01-21",
  vendidaEn: "2026-12-22T18:00:00Z",
  pedido: null,
  ventaMostradorId: null,
};

let pedidas: { url: URL; metodo: string; cuerpo: unknown }[] = [];

/** `ventas` es lo que hay hoy: anular una la deja anulada en la lectura siguiente. */
function montar({
  ventas = [],
  desdeLaFicha = [],
  permisos = ANULA,
  falla = () => false,
  anular,
}: {
  ventas?: VentaDeMostrador[];
  desdeLaFicha?: VentaResumen[] | "falla";
  permisos?: string[];
  falla?: () => boolean;
  anular?: () => Response;
} = {}) {
  let hoy = ventas;
  vi.stubGlobal(
    "fetch",
    vi.fn(async (direccion: string, init?: RequestInit) => {
      const url = new URL(direccion, "http://x");
      const metodo = init?.method ?? "GET";
      pedidas.push({ url, metodo, cuerpo: typeof init?.body === "string" ? JSON.parse(init.body) : undefined });
      if (url.pathname.endsWith("/anular")) {
        if (anular) return anular();
        const id = url.pathname.split("/").at(-2);
        hoy = hoy.map((v) => (v.id === id ? { ...v, estado: "anulada" } : v));
        return json(hoy.find((v) => v.id === id));
      }
      if (url.pathname.endsWith("/mostrador/ventas")) return falla() ? json({}, 500) : json(listado(hoy, Number(url.searchParams.get("page"))));
      if (url.pathname.endsWith("/celulares/ventas")) {
        if (desdeLaFicha === "falla") return json({}, 500);
        return json({ items: desdeLaFicha, page: 1, pageSize: 100, totalCount: desdeLaFicha.length, totalPages: 1 });
      }
      return json({}, 404);
    }),
  );
  render(
    <PermisosDeSesionContext.Provider value={permisos}>
      <VentasDeHoyPage />
    </PermisosDeSesionContext.Provider>,
  );
}

const delDia = () => screen.findByRole("list", { name: "Ventas del día" });
const aparte = () => screen.queryByRole("list", { name: "Celulares vendidos desde su ficha" });

beforeEach(() => {
  pedidas = [];
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("Ventas de hoy", () => {
  it("muestra el total por método y qué se llevó cada cliente", async () => {
    montar({ ventas: [venta({ id: "a", numero: "V-000046", celulares: [celularDeVenta], unidades: 3, total: 920000 }), venta()] });
    const lista = await delDia();
    expect(lista).toHaveTextContent("V-000046");
    expect(lista).toHaveTextContent("iPhone 13 128 GB + 2 accesorios · Efectivo");
    expect(lista).toHaveTextContent("2 unidades · Efectivo");
    expect(screen.getByRole("list", { name: "Total por método de pago" })).toHaveTextContent(`Efectivo ${pesos(940000)}`);
    expect(screen.getByText("2 ventas")).toBeInTheDocument();
  });

  it("con más de 50 ventas, 'Ver más' muestra las que faltan y anular no las esconde", async () => {
    const muchas = Array.from({ length: 63 }, (_, i) => venta({ id: `v${i}`, numero: `V-${String(63 - i).padStart(6, "0")}` }));
    montar({ ventas: muchas });
    const lista = await delDia();
    expect(within(lista).getAllByRole("listitem")).toHaveLength(50);
    expect(screen.getByText("63 ventas")).toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    await waitFor(() => expect(within(lista).getAllByRole("listitem")).toHaveLength(63));
    expect(screen.queryByRole("button", { name: "Ver más" })).not.toBeInTheDocument();

    fireEvent.click(within(lista).getByRole("button", { name: "Anular V-000001" }));
    fireEvent.change(screen.getByLabelText(/Motivo/), { target: { value: "Se arrepintió" } });
    fireEvent.click(screen.getByRole("button", { name: /^Anular (y devolver stock|la venta)$/ }));
    await waitFor(() => expect(lista).toHaveTextContent("Anulada"));
    expect(within(lista).getAllByRole("listitem")).toHaveLength(63);
  }, 15_000);

  it("sin ventas lo dice", async () => {
    montar();
    expect(await screen.findByText("Todavía no hay ventas hoy.")).toBeInTheDocument();
  });

  it("Ver acerca el comprobante con el foco, y Cerrar vuelve al botón", async () => {
    montar({ ventas: [venta()] });
    await delDia();
    fireEvent.click(screen.getByRole("button", { name: "Ver V-000045" }));
    const papel = screen.getByRole("region", { name: "Comprobante" });
    expect(within(papel).getByRole("heading")).toHaveFocus();
    expect(within(papel).queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
    fireEvent.click(within(papel).getByRole("button", { name: "Cerrar" }));
    expect(screen.queryByRole("region", { name: "Comprobante" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Ver V-000045" })).toHaveFocus();
  });

  it("anula con motivo, avisa antes qué pasa con el celular y se actualiza", async () => {
    montar({ ventas: [venta({ celulares: [celularDeVenta] })] });
    const lista = await delDia();
    fireEvent.click(screen.getByRole("button", { name: "Ver V-000045" }));
    fireEvent.click(within(lista).getByRole("button", { name: "Anular V-000045" }));
    expect(lista).toHaveTextContent("El iPhone 13 128 GB va a quedar en “Volver a publicar”.");
    fireEvent.click(within(lista).getByRole("button", { name: "Anular y devolver stock" }));
    expect(within(lista).getByRole("alert")).toHaveTextContent("Escribí el motivo");
    fireEvent.change(within(lista).getByLabelText("Motivo de la anulación de V-000045"), { target: { value: "Error de carga" } });
    fireEvent.click(within(lista).getByRole("button", { name: "Anular y devolver stock" }));

    await waitFor(async () => expect(await delDia()).toHaveTextContent("Anulada"));
    expect(pedidas.find((p) => p.url.pathname.endsWith("/ventas/venta1/anular"))?.cuerpo).toEqual({ motivo: "Error de carga" });
    expect(screen.getByRole("heading", { name: "Comprobante V-000045 · Anulada" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Anular V-000045" })).not.toBeInTheDocument();
  });

  it("si un celular ya no está vendido por esa venta, muestra lo que dice el servidor", async () => {
    montar({
      ventas: [venta({ celulares: [celularDeVenta] })],
      anular: () => json({ title: "No se puede anular: ya no figura vendido por esta venta: iPhone 13.", codigo: "celular_no_vendido" }, 409),
    });
    const lista = await delDia();
    fireEvent.click(within(lista).getByRole("button", { name: "Anular V-000045" }));
    fireEvent.change(within(lista).getByLabelText(/^Motivo/), { target: { value: "Error" } });
    fireEvent.click(within(lista).getByRole("button", { name: "Anular y devolver stock" }));
    expect(await within(lista).findByRole("alert")).toHaveTextContent("ya no figura vendido por esta venta");
  });

  it("sin permiso de anular no lo ofrece", async () => {
    montar({ ventas: [venta()], permisos: REGISTRA });
    await delDia();
    expect(screen.queryByRole("button", { name: /^Anular/ })).not.toBeInTheDocument();
  });

  it("suma los entregados desde su ficha, sin repetir los de Vender ni los de un pedido", async () => {
    montar({
      desdeLaFicha: [
        conSena,
        { ...conSena, id: "vc2", modelo: "iPhone 13", ventaMostradorId: "venta1" },
        { ...conSena, id: "vc3", modelo: "iPhone 14", pedido: { id: "p1", numero: "PED-000001" } },
      ],
    });
    await screen.findByText("Todavía no hay ventas hoy.");
    const lista = aparte()!;
    expect(within(lista).getAllByRole("link")).toHaveLength(1);
    expect(lista).toHaveTextContent("iPhone 11 64 GB · Rojo");
    expect(lista).toHaveTextContent(`Pérez, Ana · Seña ${pesos(100000)} · Cobrado hoy ${pesos(400000)} (Efectivo)`);
    expect(within(lista).getByRole("link")).toHaveAttribute("href", "/celulares/c9");
    const consulta = pedidas.find((p) => p.url.pathname.endsWith("/celulares/ventas"))!.url.searchParams;
    expect([consulta.get("desde"), consulta.get("hasta")]).toEqual([hoyEnArgentina(), hoyEnArgentina()]);
  });

  it("si esos no se pueden leer, el resto igual se ve; y sin permiso no se piden", async () => {
    montar({ ventas: [venta()], desdeLaFicha: "falla" });
    await delDia();
    expect(screen.getByRole("alert")).toHaveTextContent("No se pudieron cargar los celulares vendidos hoy desde su ficha.");
    cleanup();
    pedidas = [];
    montar({ ventas: [venta()], permisos: REGISTRA });
    await delDia();
    expect(pedidas.some((p) => p.url.pathname.endsWith("/celulares/ventas"))).toBe(false);
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("si falla la conexión ofrece reintentar", async () => {
    let falla = true;
    montar({ ventas: [venta()], falla: () => falla });
    expect(await screen.findByRole("alert")).toHaveTextContent("No se pudieron cargar las ventas de hoy.");
    falla = false;
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await delDia()).toHaveTextContent("V-000045");
  });
});
