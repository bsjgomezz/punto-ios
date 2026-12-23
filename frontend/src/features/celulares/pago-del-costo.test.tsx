import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn(), push: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { MENSAJE_EN_DUDA } from "@/lib/envio-unico";
import type { Celular, CostosCelular, PagoDelCosto } from "./api";
import { CelularDetalle } from "./celular-detalle";

const GESTION = ["celulares.ver", "celulares.gestionar", "celulares.ver_costos"];
const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
const problema = (status: number, codigo: string, title: string, extras: object = {}) => json({ title, codigo, ...extras }, status);

const EFECTIVO: PagoDelCosto = { formaDePago: "efectivo", montoPagado: 600000, pagadoEn: "2026-12-10T15:00:00Z" };
const PENDIENTE: PagoDelCosto = { formaDePago: "pendiente", montoPagado: 600000, pagadoEn: null };

function costosCon(pagoCompra: PagoDelCosto | null | undefined, mas: Partial<CostosCelular> = {}): CostosCelular {
  return {
    costoCompra: 600000,
    gastos: [],
    totalGastos: 0,
    costoTotal: 600000,
    gananciaEstimada: 300000,
    margenSobreCosto: 50,
    editables: true,
    ...(pagoCompra === undefined ? {} : { pagoCompra }),
    ...mas,
  };
}

const gasto = (pago?: PagoDelCosto | null) => ({
  id: "g1",
  concepto: "Batería",
  monto: 20000,
  creadoEn: "2026-12-11T12:00:00Z",
  ...(pago === undefined ? {} : { pago }),
});

const celular = (costos: CostosCelular, mas: Partial<Celular> = {}): Celular => ({
  id: "c1",
  marca: "Apple",
  modelo: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "muy_bueno",
  saludBateria: 87,
  imeiEnmascarado: "•••••••••••7518",
  defectos: null,
  accesorios: [],
  otrosAccesorios: null,
  precioVenta: 900000,
  estado: "disponible",
  estadosDisponibles: [],
  editable: true,
  fotos: [],
  creadoEn: "2026-11-29T12:00:00Z",
  costos,
  ...mas,
});

type Respuesta = Response | Promise<Response>;

function stubApi(ficha: Celular, alGuardar: (n: number) => Respuesta = () => json(ficha.costos), permisos = GESTION, historial: unknown[] = []) {
  const envios: { metodo: string; ruta: string; cuerpo: Record<string, unknown> | null }[] = [];
  let lecturas = 0;
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      if (url.includes("/api/v1/me")) {
        return json({ uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos });
      }
      if (url.includes("/historial")) return json({ items: historial, page: 1, pageSize: 50, totalCount: historial.length, totalPages: 1 });
      if (init?.method && init.method !== "GET") {
        envios.push({
          metodo: init.method,
          ruta: url.slice(url.indexOf("/c1") + 3),
          cuerpo: init.body ? JSON.parse(String(init.body)) : null,
        });
        return alGuardar(envios.length);
      }
      if (url.endsWith("/celulares/c1")) lecturas++;
      return json(ficha);
    }),
  );
  return { envios, lecturas: () => lecturas };
}

const seccion = () => screen.findByRole("region", { name: "Costos y ganancia" });
const elegir = (nombre: string) => fireEvent.click(screen.getByRole("radio", { name: nombre }));
const escribir = (campo: string, valor: string) => fireEvent.change(screen.getByLabelText(campo), { target: { value: valor } });
const tocar = (nombre: string) => fireEvent.click(screen.getByRole("button", { name: nombre }));

async function abrir(ficha: Celular, ...resto: [((n: number) => Respuesta)?, string[]?, unknown[]?]) {
  const api = stubApi(ficha, ...resto);
  render(<CelularDetalle id="c1" />);
  return { ...api, costos: await seccion() };
}

beforeEach(() => mocks.getIdToken.mockResolvedValue("t"));

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("Cargar el costo diciendo cómo se pagó", () => {
  const SIN_CARGAR = costosCon(null, { costoCompra: null, costoTotal: 0, gananciaEstimada: null, margenSobreCosto: null });

  it("ofrece las cuatro opciones y la plata puesta sigue al costo hasta que se toca", async () => {
    const { envios } = await abrir(celular(SIN_CARGAR));
    tocar("Editar costo");
    escribir("Costo de compra", "600.000");
    const formas = within(screen.getByRole("group", { name: "¿Cómo lo pagaste?" })).getAllByRole("radio");
    expect(formas.map((r) => r.parentElement!.textContent)).toEqual(["Efectivo", "Transferencia", "Todavía no", "No puse plata (canje)"]);
    expect(screen.queryByLabelText("¿Cuánta plata pusiste?")).not.toBeInTheDocument();

    elegir("Efectivo");
    expect(screen.getByLabelText("¿Cuánta plata pusiste?")).toHaveValue("600.000");
    escribir("Costo de compra", "650.000");
    expect(screen.getByLabelText("¿Cuánta plata pusiste?")).toHaveValue("650.000");
    escribir("¿Cuánta plata pusiste?", "200.000");
    escribir("Costo de compra", "700.000");
    expect(screen.getByLabelText("¿Cuánta plata pusiste?")).toHaveValue("200.000");

    tocar("Guardar costo");
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0]).toEqual({
      metodo: "PUT",
      ruta: "/costo",
      cuerpo: { costoCompra: 700000, formaDePago: "efectivo", montoPagado: 200000, operacionId: expect.any(String) },
    });
    await waitFor(() => expect(screen.queryByRole("form", { name: "Editar costo de compra" })).not.toBeInTheDocument());
  });

  it("sin elegir cómo, o poniendo más que el costo, lo dice y no manda nada", async () => {
    const { envios } = await abrir(celular(SIN_CARGAR));
    tocar("Editar costo");
    escribir("Costo de compra", "600.000");
    tocar("Guardar costo");
    expect(await screen.findByRole("alert")).toHaveTextContent("Elegí cómo lo pagaste.");

    elegir("Transferencia");
    escribir("¿Cuánta plata pusiste?", "700.000");
    tocar("Guardar costo");
    expect(await screen.findByRole("alert")).toHaveTextContent("no puede ser más que el costo");
    escribir("¿Cuánta plata pusiste?", "");
    tocar("Guardar costo");
    expect(await screen.findByRole("alert")).toHaveTextContent("Escribí cuánta plata pusiste");
    expect(envios).toHaveLength(0);
  });

  it("por canje no pide monto y manda cero", async () => {
    const { envios } = await abrir(celular(SIN_CARGAR));
    tocar("Editar costo");
    escribir("Costo de compra", "600.000");
    elegir("No puse plata (canje)");
    expect(screen.queryByLabelText(/Cuánta plata/)).not.toBeInTheDocument();
    tocar("Guardar costo");
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0].cuerpo).toMatchObject({ costoCompra: 600000, formaDePago: "sin_plata", montoPagado: 0 });
  });

  it("borrar el costo avisa que la plata vuelve y no manda forma de pago", async () => {
    const { envios } = await abrir(celular(costosCon(EFECTIVO)));
    tocar("Editar costo");
    expect(screen.getByRole("radio", { name: "Efectivo" })).toBeChecked();
    escribir("Costo de compra", "");
    expect(screen.getByRole("form", { name: "Editar costo de compra" })).toHaveTextContent(/que habías puesto vuelven a la cuenta/);
    tocar("Guardar costo");
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0].cuerpo).toEqual({ costoCompra: null, operacionId: expect.any(String) });
  });

  it("si se corta la red, el reintento manda el mismo id", async () => {
    const { envios } = await abrir(celular(SIN_CARGAR), (n) => (n === 1 ? Promise.reject(new TypeError("Failed to fetch")) : json(costosCon(EFECTIVO))));
    tocar("Editar costo");
    escribir("Costo de compra", "600.000");
    elegir("Efectivo");
    tocar("Guardar costo");
    expect(await screen.findByRole("alert")).toHaveTextContent(MENSAJE_EN_DUDA);
    tocar("Guardar costo");
    await waitFor(() => expect(envios).toHaveLength(2));
    expect(envios[1].cuerpo).toEqual(envios[0].cuerpo);
    await waitFor(() => expect(screen.queryByRole("alert")).not.toBeInTheDocument());
  });

  it("un 409 muestra lo que dice el servidor y vuelve a leer la ficha", async () => {
    const { lecturas } = await abrir(celular(SIN_CARGAR), () =>
      problema(409, "cuenta_no_configurada", "Falta configurar la cuenta de Mercado Pago."),
    );
    const antes = lecturas();
    tocar("Editar costo");
    escribir("Costo de compra", "600.000");
    elegir("Transferencia");
    tocar("Guardar costo");
    expect(await screen.findByRole("alert")).toHaveTextContent("Falta configurar la cuenta de Mercado Pago.");
    await waitFor(() => expect(lecturas()).toBeGreaterThan(antes));
  });
});

describe("Gastos de reacondicionamiento con su pago", () => {
  it("al escribir el monto pregunta cómo se pagó, y lo manda", async () => {
    const { envios } = await abrir(celular(costosCon(EFECTIVO)));
    expect(screen.queryByRole("group", { name: "¿Cómo lo pagaste?" })).not.toBeInTheDocument();
    escribir("Concepto", "Batería");
    escribir("Monto", "20.000");
    elegir("Todavía no");
    expect(screen.getByLabelText("¿Cuánta plata vas a poner?")).toHaveValue("20.000");
    tocar("Agregar gasto");
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0]).toMatchObject({
      metodo: "POST",
      ruta: "/gastos",
      cuerpo: { concepto: "Batería", monto: 20000, formaDePago: "pendiente", montoPagado: 20000 },
    });
    await waitFor(() => expect(screen.getByLabelText("Monto")).toHaveValue(""));
  });

  it("quitar uno pagado avisa que la plata vuelve; si ya no estaba, solo vuelve a leer", async () => {
    const pagado = gasto({ formaDePago: "transferencia", montoPagado: 20000, pagadoEn: "2026-12-11T12:00:00Z" });
    const { envios, lecturas, costos } = await abrir(celular(costosCon(EFECTIVO, { gastos: [pagado] })), () =>
      problema(404, "gasto_inexistente", "Ese gasto no existe."),
    );
    const antes = lecturas();
    tocar("Quitar el gasto Batería");
    expect(costos).toHaveTextContent(/que pusiste vuelven a la cuenta/);
    tocar("Sí, quitar");
    await waitFor(() => expect(lecturas()).toBeGreaterThan(antes));
    expect(envios[0]).toMatchObject({ metodo: "DELETE", ruta: "/gastos/g1" });
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });
});

describe("Ver cómo se pagó, marcarlo pagado y corregirlo", () => {
  it("muestra el pago del equipo y de cada arreglo", async () => {
    const { costos } = await abrir(
      celular(
        costosCon(
          { ...EFECTIVO, montoPagado: 150000 },
          { gastos: [gasto({ formaDePago: "transferencia", montoPagado: 20000, pagadoEn: "2026-12-11T12:00:00Z" })] },
        ),
      ),
    );
    expect(costos).toHaveTextContent(/Pusiste \$\s?150\.000,00 en efectivo · 10 dic 2026/);
    expect(costos).toHaveTextContent(/Pagado por transferencia · 11 dic 2026/);
    expect(screen.queryByText("Falta pagar")).not.toBeInTheDocument();
  });

  it("por canje y sin dato", async () => {
    const { costos } = await abrir(
      celular(costosCon({ formaDePago: "sin_plata", montoPagado: 0, pagadoEn: null }, { gastos: [gasto(null)] })),
    );
    expect(costos).toHaveTextContent("No pusiste plata (canje)");
    expect(costos).toHaveTextContent("Sin dato de cómo se pagó");
    expect(screen.getByRole("button", { name: "Anotarlo: Batería" })).toBeInTheDocument();
  });

  it("falta pagar: se marca pagado, también en un vendido que ya no admite cambios de costo", async () => {
    const { envios, lecturas } = await abrir(celular(costosCon(PENDIENTE, { editables: false }), { estado: "vendido", editable: false }));
    expect(screen.getByText("Falta pagar")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Editar costo" })).not.toBeInTheDocument();
    const antes = lecturas();
    tocar("Marcar como pagado: el equipo");
    const dialogo = screen.getByRole("dialog", { name: "Marcar como pagado: el equipo" });
    expect(within(dialogo).getAllByRole("radio")).toHaveLength(2);
    expect(within(dialogo).getByRole("radio", { name: "Efectivo" })).toHaveFocus();
    expect(dialogo).toHaveTextContent("La plata sale de la cuenta con la fecha de hoy. El costo no cambia.");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Marcar como pagado" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Elegí cómo lo pagaste.");
    elegir("Transferencia");
    expect(screen.getByLabelText("¿Cuánta plata pusiste?")).toHaveValue("600.000");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Marcar como pagado" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(envios).toEqual([
      {
        metodo: "PUT",
        ruta: "/costo/pago",
        cuerpo: { formaDePago: "transferencia", montoPagado: 600000, operacionId: expect.any(String) },
      },
    ]);
    expect(screen.getByRole("heading", { name: "Costos y ganancia" })).toHaveFocus();
    await waitFor(() => expect(lecturas()).toBeGreaterThan(antes));
  });

  it("corregir el pago de un arreglo entra con lo guardado, y Escape vuelve al botón", async () => {
    const { envios } = await abrir(
      celular(costosCon(EFECTIVO, { gastos: [gasto({ formaDePago: "efectivo", montoPagado: 5000, pagadoEn: "2026-12-11T12:00:00Z" })] })),
    );
    tocar("Corregir: Batería");
    fireEvent.keyDown(document, { key: "Escape" });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Corregir: Batería" })).toHaveFocus();

    tocar("Corregir: Batería");
    const dialogo = screen.getByRole("dialog", { name: "Cómo se pagó: Batería" });
    expect(dialogo).toHaveTextContent("Lo que habías anotado vuelve a la cuenta y sale lo nuevo, con la fecha de hoy.");
    expect(within(dialogo).getByRole("radio", { name: "Efectivo" })).toBeChecked();
    expect(screen.getByLabelText("¿Cuánta plata pusiste?")).toHaveValue("5.000");
    escribir("¿Cuánta plata pusiste?", "15.000");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Guardar" }));
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0]).toMatchObject({ metodo: "PUT", ruta: "/gastos/g1/pago", cuerpo: { formaDePago: "efectivo", montoPagado: 15000 } });
  });

  it("un corte de red deja el diálogo abierto y reintenta con el mismo id", async () => {
    const { envios } = await abrir(celular(costosCon(PENDIENTE)), (n) =>
      n === 1 ? Promise.reject(new TypeError("Failed to fetch")) : json(costosCon(EFECTIVO)),
    );
    tocar("Marcar como pagado: el equipo");
    elegir("Efectivo");
    const dialogo = screen.getByRole("dialog");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Marcar como pagado" }));
    expect(await within(dialogo).findByRole("alert")).toHaveTextContent(MENSAJE_EN_DUDA);
    fireEvent.click(within(dialogo).getByRole("button", { name: "Marcar como pagado" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(envios[1].cuerpo).toEqual(envios[0].cuerpo);
  });

  it("si el arreglo ya no está, cierra el diálogo y lo dice en la sección", async () => {
    const { lecturas } = await abrir(celular(costosCon(EFECTIVO, { gastos: [gasto({ ...PENDIENTE, montoPagado: 20000 })] })), () =>
      problema(404, "gasto_inexistente", "Ese gasto ya no está."),
    );
    const antes = lecturas();
    tocar("Marcar como pagado: Batería");
    elegir("Efectivo");
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Marcar como pagado" }));
    expect(await screen.findByRole("alert")).toHaveTextContent("Ese gasto ya no está.");
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    await waitFor(() => expect(lecturas()).toBeGreaterThan(antes));
  });

  it("sin celulares.gestionar se ve cómo se pagó y no se toca", async () => {
    const { costos } = await abrir(celular(costosCon(PENDIENTE)), undefined, ["celulares.ver", "celulares.ver_costos"]);
    expect(costos).toHaveTextContent("Falta pagar");
    expect(screen.queryByRole("button", { name: /Marcar como pagado|Corregir/ })).not.toBeInTheDocument();
  });

  it("con un servidor anterior no pregunta ni muestra nada del pago", async () => {
    const { costos, envios } = await abrir(celular(costosCon(undefined, { gastos: [gasto()] })));
    expect(costos).not.toHaveTextContent(/Cómo se pagó|Sin dato/);
    tocar("Editar costo");
    escribir("Costo de compra", "650.000");
    expect(screen.queryByRole("group", { name: "¿Cómo lo pagaste?" })).not.toBeInTheDocument();
    tocar("Guardar costo");
    await waitFor(() => expect(envios).toHaveLength(1));
    expect(envios[0].cuerpo).toEqual({ costoCompra: 650000 });
  });

  it("el historial dice qué cambió del pago con palabras", async () => {
    await abrir(celular(costosCon(EFECTIVO)), undefined, GESTION, [
      {
        id: "h1",
        accion: "pago_de_costo_cambiado",
        fecha: "2026-12-12T12:00:00Z",
        usuario: "Ana",
        cambios: [
          { campo: "forma_de_pago", anterior: "pendiente", nuevo: "efectivo" },
          { campo: "monto_pagado", anterior: "600000.00", nuevo: "200000.00" },
        ],
      },
    ]);
    const historial = await screen.findByText(/Pago del costo cambiado/);
    const fila = historial.closest("li")!;
    expect(fila).toHaveTextContent(/Cómo se pagó.*Todavía no.*Efectivo/);
    expect(fila).toHaveTextContent(/Plata puesta.*600\.000.*200\.000/);
  });
});
