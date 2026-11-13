import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AVISO_FECHA_ESTIMADA, formatearMonto } from "@/features/reparaciones/api";
import type { PortalData, ReparacionPortal } from "./api";
import { PortalSeguimiento } from "./portal-seguimiento";

const iphone = { marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul", imeiUltimosDigitos: "4321" };
const iphoneViejo = { marca: "Apple", modelo: "iPhone X", almacenamiento: null, color: null, imeiUltimosDigitos: null };

const activa: ReparacionPortal = {
  numero: 101,
  estado: "esperando_aprobacion",
  activa: true,
  equipo: iphone,
  problemaInformado: "Se cayó y no da imagen",
  tiposReparacion: ["pantalla", "otro"],
  otroTipoDescripcion: "Cambio de vidrio trasero",
  fechaEstimadaEntrega: "2026-11-20",
  ingresoEn: "2026-11-10T15:00:00Z",
  entregadoEn: null,
  presupuesto: {
    numero: 2,
    items: [
      { descripcion: "Módulo de pantalla", tipo: "repuesto", monto: 85000 },
      { descripcion: "Colocación", tipo: "mano_obra", monto: 15000 },
    ],
    total: 100000,
    estado: "pendiente",
    respondidoEn: null,
  },
};

const cerrada: ReparacionPortal = {
  numero: 77,
  estado: "entregado",
  activa: false,
  equipo: iphoneViejo,
  problemaInformado: "Batería",
  tiposReparacion: ["bateria"],
  otroTipoDescripcion: null,
  fechaEstimadaEntrega: null,
  ingresoEn: "2026-05-02T12:00:00Z",
  entregadoEn: "2026-05-06T18:00:00Z",
  presupuesto: null,
};

const datos: PortalData = { nombre: "Ana", equipos: [iphone, iphoneViejo], reparaciones: [activa, cerrada] };

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

function stubFetch(...respuestas: (() => Promise<Response>)[]) {
  let i = 0;
  const fetchMock = vi.fn<(url: string, init?: RequestInit) => Promise<Response>>(() => {
    const respuesta = respuestas[Math.min(i, respuestas.length - 1)];
    i += 1;
    return respuesta();
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const ok = (cuerpo: unknown) => () => Promise.resolve(json(cuerpo));

/** Testing Library normaliza los espacios (Intl usa espacio duro entre "$" y el número). */
const monto = (valor: number) => formatearMonto(valor).replace(/\s+/g, " ");

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("PortalSeguimiento", () => {
  it("muestra el estado de carga mientras consulta", async () => {
    let responder: (r: Response) => void = () => {};
    stubFetch(() => new Promise<Response>((resolve) => (responder = resolve)));

    render(<PortalSeguimiento codigo="CARGA-1" />);
    expect(screen.getByRole("status")).toHaveTextContent("Cargando tus equipos…");

    responder(json(datos));
    expect(await screen.findByRole("heading", { level: 1, name: "Hola, Ana" })).toBeInTheDocument();
  });

  it("consulta sin Authorization y con el código en el cuerpo", async () => {
    const fetchMock = stubFetch(ok(datos));

    render(<PortalSeguimiento codigo="ABCD-EFGH" />);
    await screen.findByRole("heading", { level: 1 });

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toMatch(/\/api\/v1\/portal\/consulta$/);
    expect(new Headers(init?.headers).has("Authorization")).toBe(false);
    expect(JSON.parse(String(init?.body))).toEqual({ codigo: "ABCD-EFGH" });
  });

  it("saluda solo con el nombre y muestra las reparaciones en curso con sus datos", async () => {
    stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="LISTO-1" />);

    const saludo = await screen.findByRole("heading", { level: 1 });
    expect(saludo).toHaveTextContent(/^Hola, Ana$/);
    expect(screen.getByText("Acá podés seguir el estado de tus equipos.")).toBeInTheDocument();

    const enCurso = screen.getByRole("region", { name: "En curso" });
    const tarjeta = within(enCurso).getByRole("article", { name: "Orden 101" });
    expect(within(tarjeta).getByText("Esperando aprobación")).toHaveAttribute("data-estado", "esperando_aprobacion");
    expect(within(tarjeta).getByText("Te enviamos el presupuesto: esperamos tu respuesta")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Apple iPhone 13 · 128 GB · Azul · IMEI …4321")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Se cayó y no da imagen")).toBeInTheDocument();
    expect(within(tarjeta).getByText("Pantalla, Otro: Cambio de vidrio trasero")).toBeInTheDocument();
    expect(within(tarjeta).getByText("20 de noviembre de 2026")).toBeInTheDocument();
    expect(within(tarjeta).getByText(AVISO_FECHA_ESTIMADA)).toBeInTheDocument();

    // Las activas van antes que el historial.
    const historial = screen.getByRole("region", { name: "Historial" });
    expect(enCurso.compareDocumentPosition(historial) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("muestra el presupuesto pendiente con ítems, total y la leyenda de WhatsApp", async () => {
    stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="PRESU-1" />);

    const presupuesto = await screen.findByRole("region", { name: /Presupuesto/ });
    expect(presupuesto).toHaveTextContent("versión 2");
    expect(within(presupuesto).getByText("Módulo de pantalla")).toBeInTheDocument();
    expect(presupuesto).toHaveTextContent("Repuesto");
    expect(presupuesto).toHaveTextContent("Mano de obra");
    expect(within(presupuesto).getByText(monto(85000))).toBeInTheDocument();
    expect(within(presupuesto).getByText(monto(100000))).toBeInTheDocument();
    expect(within(presupuesto).getByText("Pendiente de tu respuesta")).toBeInTheDocument();
    expect(within(presupuesto).getByText("Para responder, comunicate con nosotros por WhatsApp.")).toBeInTheDocument();
    expect(within(presupuesto).queryByRole("button")).not.toBeInTheDocument();
  });

  it("muestra el presupuesto aprobado y el rechazado", async () => {
    const aprobada: ReparacionPortal = {
      ...activa,
      numero: 201,
      estado: "en_reparacion",
      presupuesto: { ...activa.presupuesto!, estado: "aprobado", respondidoEn: "2026-11-11T14:00:00Z" },
    };
    const rechazada: ReparacionPortal = {
      ...activa,
      numero: 202,
      estado: "presupuesto_rechazado",
      presupuesto: { ...activa.presupuesto!, estado: "rechazado", respondidoEn: "2026-11-11T14:00:00Z" },
    };
    stubFetch(ok({ ...datos, reparaciones: [aprobada, rechazada] }));
    render(<PortalSeguimiento codigo="PRESU-2" />);

    const tarjetaAprobada = await screen.findByRole("article", { name: "Orden 201" });
    expect(within(tarjetaAprobada).getByText(/^Aprobado/)).toBeInTheDocument();
    expect(within(tarjetaAprobada).queryByText("Pendiente de tu respuesta")).not.toBeInTheDocument();

    const tarjetaRechazada = screen.getByRole("article", { name: "Orden 202" });
    const estadoRechazo = within(tarjetaRechazada).getByText(/^Rechazado/);
    expect(estadoRechazo).toHaveTextContent(/noviembre de 2026/);
    expect(within(tarjetaRechazada).queryByText("Para responder, comunicate con nosotros por WhatsApp.")).not.toBeInTheDocument();
  });

  it("muestra el historial de las cerradas y la lista de equipos", async () => {
    stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="HIST-1" />);

    const historial = await screen.findByRole("region", { name: "Historial" });
    expect(within(historial).getByText("Orden 77")).toBeInTheDocument();
    expect(within(historial).getByText("Entregado")).toHaveAttribute("data-estado", "entregado");
    expect(historial).toHaveTextContent("Apple iPhone X");
    expect(historial).toHaveTextContent(/Entregado el .*mayo de 2026/);
    expect(within(historial).queryByText(/Presupuesto/)).not.toBeInTheDocument();

    const equipos = screen.getByRole("region", { name: "Tus equipos" });
    expect(within(equipos).getAllByRole("listitem")).toHaveLength(2);
    expect(within(equipos).getByText("Apple iPhone 13 · 128 GB · Azul · IMEI …4321")).toBeInTheDocument();
    expect(screen.getByText("Cualquier consulta, escribinos por WhatsApp.")).toBeInTheDocument();
  });

  it("sin reparaciones lo dice, y muestra igual los equipos", async () => {
    stubFetch(ok({ nombre: "Juan", equipos: [iphone], reparaciones: [] }));
    render(<PortalSeguimiento codigo="VACIO-1" />);

    expect(await screen.findByText("Todavía no tenés reparaciones registradas.")).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "En curso" })).not.toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Historial" })).not.toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Tus equipos" })).toHaveTextContent("Apple iPhone 13");
  });

  it("con 404 muestra el mensaje de código inválido y no ofrece reintentar", async () => {
    stubFetch(() => Promise.resolve(json({ title: "Código inválido", codigo: "codigo_invalido" }, 404)));
    render(<PortalSeguimiento codigo="NOEXISTE" />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "El código no es válido o ya no está vigente. Revisá el link que te enviamos o pedinos uno nuevo por WhatsApp.",
    );
    expect(screen.queryByRole("button", { name: "Reintentar" })).not.toBeInTheDocument();
  });

  it("con 429 dice cuántos minutos esperar", async () => {
    stubFetch(() =>
      Promise.resolve(json({ title: "Demasiados intentos", codigo: "demasiados_intentos", reintentarEnSegundos: 90 }, 429)),
    );
    render(<PortalSeguimiento codigo="LIMITE-1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Hiciste demasiadas consultas. Probá de nuevo en 2 minutos.");
  });

  it("con error de red ofrece reintentar y al hacerlo vuelve a consultar", async () => {
    const fetchMock = stubFetch(() => Promise.reject(new TypeError("Failed to fetch")), ok(datos));
    render(<PortalSeguimiento codigo="RED-1" />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar la información. Verificá tu conexión e intentá de nuevo.",
    );
    expect(fetchMock).toHaveBeenCalledTimes(1);

    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));

    expect(await screen.findByRole("heading", { level: 1, name: "Hola, Ana" })).toBeInTheDocument();
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
  });

  it("no consulta si el código está vacío", () => {
    const fetchMock = stubFetch(ok(datos));
    render(<PortalSeguimiento codigo="   " />);

    expect(screen.getByRole("alert")).toHaveTextContent("El código no es válido");
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
