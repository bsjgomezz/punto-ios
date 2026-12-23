import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const mocks = vi.hoisted(() => {
  const getIdToken = vi.fn();
  // Referencia estable, como el `user` real del AuthProvider (los efectos dependen de [user]).
  return { getIdToken, user: { email: "a@b.com", getIdToken } };
});

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn() }) }));
vi.mock("@/features/auth/auth-provider", () => ({ useAuth: () => ({ user: mocks.user, signOut: vi.fn() }) }));

import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import { formatearMonto } from "@/features/reparaciones/api";
import { API_BASE_URL } from "@/lib/api/config";
import type { CanjePanel, OfertaDeCanje } from "../api";
import { CanjeDetalle } from "./canje-detalle";

const VER = ["canjes.ver"];
const GESTION = ["canjes.ver", "canjes.gestionar", "precios.definir"];

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
// Sin Blob de jsdom en el cuerpo: el Response de Node no lo sabe leer.
const imagen = () => new Response("jpg", { headers: { "Content-Type": "image/jpeg" } });
const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

const oferta = (cambios: Partial<OfertaDeCanje> = {}): OfertaDeCanje => ({
  numero: 2,
  monto: 450000,
  nota: "Con la pantalla original",
  plazoHasta: "2026-12-22",
  creadaEn: "2026-12-20T15:00:00Z",
  respuesta: null,
  respondidaEn: null,
  ...cambios,
});

const anterior = oferta({
  numero: 1,
  monto: 400000,
  nota: null,
  plazoHasta: "2026-12-19",
  respuesta: "rechazada",
  respondidaEn: "2026-12-19T20:00:00Z",
});

const canje = (cambios: Partial<CanjePanel> = {}): CanjePanel => ({
  id: "c4",
  numero: "CAN-000004",
  estado: "cotizada",
  modelo: "iphone_13",
  modeloNombre: "iPhone 13",
  almacenamiento: "128 GB",
  creadaEn: "2026-12-19T15:00:00Z",
  actualizadaEn: "2026-12-20T15:00:00Z",
  ofertaVigente: oferta(),
  plazoFinalizado: false,
  porcentajeBateria: 87,
  imei: "356938035643809",
  sinHistorialDePiezas: false,
  comentario: "Tiene un rayón en la tapa",
  celularInteresId: "cel-1",
  celularInteresNombre: "iPhone 15 Pro 256 GB",
  imagenes: [
    { id: "i1", tipo: "historial" },
    { id: "i2", tipo: "foto" },
    { id: "i3", tipo: "foto" },
  ],
  ofertas: [anterior, oferta()],
  motivoCierre: null,
  cerradaEn: null,
  canceladaEn: null,
  notaCierre: null,
  cliente: { cuentaClienteId: "cc1", clienteId: null, nombre: "Ana Pérez", telefono: "3498 123456" },
  ...cambios,
});

const nueva = () => canje({ estado: "nueva", ofertaVigente: null, ofertas: [] });

function me(permisos: string[]) {
  return { uid: "u", email: "a@b.com", emailVerificado: true, nombre: null, usuarioId: "id", rol: "Gestión", permisos };
}

type Manejador = (init?: RequestInit) => Response | Promise<Response>;

const DETALLE = "GET /api/v1/canjes/c4";
const OFERTAS = "POST /api/v1/canjes/c4/ofertas";
const CERRAR = "POST /api/v1/canjes/c4/cerrar";

/** Responde /me, las imágenes y las rutas dadas (`"METODO /ruta"`). */
function stubServidor(permisos: string[], rutas: Record<string, Manejador>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const ruta = url.replace(API_BASE_URL, "");
    if (ruta === "/api/v1/me") return json(me(permisos));
    if (ruta.includes("/imagenes/")) return imagen();
    const manejador = rutas[`${init?.method ?? "GET"} ${ruta}`];
    return manejador ? manejador(init) : json({ title: "sin stub" }, 500);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

const llamadas = (fetchMock: ReturnType<typeof stubServidor>, clave: string) =>
  fetchMock.mock.calls.filter(([url, init]) => `${init?.method ?? "GET"} ${String(url).replace(API_BASE_URL, "")}` === clave);
const cuerpo = (llamada: [string, RequestInit?]) => JSON.parse(String(llamada[1]!.body)) as Record<string, unknown>;

/** Espera la ficha y que /me haya respondido (las acciones dependen del permiso). */
async function cargar(fetchMock: ReturnType<typeof stubServidor>, conexion?: "sin-internet") {
  const ficha = <CanjeDetalle id="c4" />;
  render(conexion ? <ConexionContext.Provider value={conexion}>{ficha}</ConexionContext.Provider> : ficha);
  await screen.findByRole("heading", { name: "Canje CAN-000004" });
  await waitFor(() => expect(fetchMock.mock.calls.some(([url]) => String(url).endsWith("/api/v1/me"))).toBe(true));
  await new Promise((r) => setTimeout(r, 0));
}

const urlOriginal = { crear: URL.createObjectURL, revocar: URL.revokeObjectURL };

beforeEach(() => {
  // Solo el reloj: hoy es el 20 de diciembre de 2026 en Argentina (12:00).
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2026-12-20T15:00:00Z"));
  mocks.getIdToken.mockResolvedValue("token-1");
  let n = 0;
  URL.createObjectURL = vi.fn(() => `blob:imagen-${++n}`);
  URL.revokeObjectURL = vi.fn();
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.clearAllMocks();
  URL.createObjectURL = urlOriginal.crear;
  URL.revokeObjectURL = urlOriginal.revocar;
});

describe("CanjeDetalle: ficha", () => {
  it("muestra el cliente, el equipo con el IMEI completo, el interés y las ofertas, sin acciones para quien solo ve", async () => {
    const fetchMock = stubServidor(VER, { [DETALLE]: () => json(canje()) });

    await cargar(fetchMock);

    const chip = screen.getByText("Cotizada");
    expect(chip).toHaveClass("estado-chip", "canje-estado");
    expect(chip).toHaveAttribute("data-estado", "cotizada");

    const cliente = screen.getByRole("region", { name: "Cliente" });
    expect(cliente).toHaveTextContent("Ana Pérez");
    expect(cliente).toHaveTextContent("3498 123456");

    const equipo = screen.getByRole("region", { name: "Equipo ofrecido" });
    expect(equipo).toHaveTextContent("iPhone 13");
    expect(equipo).toHaveTextContent("128 GB");
    expect(equipo).toHaveTextContent("87 %");
    expect(within(equipo).getByText("356938035643809")).toBeInTheDocument();
    expect(equipo).toHaveTextContent("Tiene un rayón en la tapa");
    expect(equipo).not.toHaveTextContent("no le aparece el historial");

    expect(screen.getByRole("region", { name: "iPhone que le interesa" })).toHaveTextContent("iPhone 15 Pro 256 GB");

    const ofertas = within(screen.getByRole("region", { name: "Ofertas" })).getAllByRole("listitem");
    expect(ofertas).toHaveLength(2);
    expect(ofertas[0]).toHaveTextContent("Oferta 2");
    expect(ofertas[0]).toHaveTextContent(pesos(450000));
    expect(ofertas[0]).toHaveTextContent("hasta el 22 dic 2026");
    expect(ofertas[0]).toHaveTextContent("Sin respuesta");
    expect(ofertas[0]).toHaveTextContent("Con la pantalla original");
    expect(ofertas[1]).toHaveTextContent("Oferta 1");
    expect(ofertas[1]).toHaveTextContent(pesos(400000));
    expect(ofertas[1]).toHaveTextContent("Rechazada");

    expect(screen.queryByLabelText("Monto (en pesos)")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Enviar oferta" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cerrar solicitud" })).not.toBeInTheDocument();
  });

  it("muestra la captura del historial y las fotos, que se abren en grande", async () => {
    const fetchMock = stubServidor(VER, { [DETALLE]: () => json(canje()) });

    await cargar(fetchMock);

    const imagenes = screen.getByRole("region", { name: "Imágenes" });
    expect(within(imagenes).getByRole("heading", { name: "Historial de piezas y servicios" })).toBeInTheDocument();
    const captura = await within(imagenes).findByRole("img", { name: "Captura del historial de piezas y servicios" });
    expect(captura).toHaveAttribute("src", expect.stringMatching(/^blob:/));
    expect(captura.closest("a")).toHaveAttribute("target", "_blank");
    expect(await within(imagenes).findByRole("img", { name: "Foto 1 del equipo" })).toBeInTheDocument();
    expect(await within(imagenes).findByRole("img", { name: "Foto 2 del equipo" })).toBeInTheDocument();

    const pedidos = fetchMock.mock.calls.filter(([url]) => String(url).includes("/imagenes/"));
    expect(pedidos.map(([url]) => String(url).replace(API_BASE_URL, ""))).toEqual([
      "/api/v1/canjes/c4/imagenes/i1",
      "/api/v1/canjes/c4/imagenes/i2",
      "/api/v1/canjes/c4/imagenes/i3",
    ]);
    expect(pedidos[0][1]?.headers).toMatchObject({ Authorization: "Bearer token-1" });
  });

  it("sin captura explica que al cliente no le aparece el historial", async () => {
    const fetchMock = stubServidor(VER, {
      [DETALLE]: () => json(canje({ sinHistorialDePiezas: true, imagenes: [], comentario: null, celularInteresId: null, celularInteresNombre: null })),
    });

    await cargar(fetchMock);

    expect(screen.getByRole("region", { name: "Equipo ofrecido" })).toHaveTextContent(
      "El cliente indicó que no le aparece el historial de piezas y servicios.",
    );
    expect(screen.getByRole("region", { name: "iPhone que le interesa" })).toHaveTextContent("No eligió");
    expect(screen.queryByRole("img")).not.toBeInTheDocument();
  });

  it("en una solicitud que canceló el cliente dice que sus fotos se borraron, no que faltan", async () => {
    const fetchMock = stubServidor(VER, {
      [DETALLE]: () => json(canje({ estado: "cancelada", canceladaEn: "2026-12-20T16:00:00Z", imagenes: [] })),
    });

    await cargar(fetchMock);

    const imagenes = within(screen.getByRole("region", { name: "Imágenes" }));
    expect(imagenes.getByText("El cliente canceló la solicitud y sus fotos se borraron.")).toBeInTheDocument();
    expect(imagenes.queryByText(/no subió fotos|Sin captura/)).not.toBeInTheDocument();
  });

  it("copia el IMEI completo con el botón", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
    const fetchMock = stubServidor(VER, { [DETALLE]: () => json(canje()) });

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Copiar IMEI" }));

    expect(await screen.findByText("IMEI copiado.")).toBeInTheDocument();
    expect(writeText).toHaveBeenCalledWith("356938035643809");
  });

  it("avisa por WhatsApp con la oferta vigente y el enlace a Mi cuenta", async () => {
    const fetchMock = stubServidor(VER, { [DETALLE]: () => json(canje()) });

    await cargar(fetchMock);

    const enlace = within(screen.getByRole("region", { name: "Cliente" })).getByRole("link", { name: /Avisar por WhatsApp/ });
    const href = enlace.getAttribute("href")!;
    expect(href).toMatch(/^https:\/\/wa\.me\/5493498123456\?text=/);
    const mensaje = decodeURIComponent(href.split("?text=")[1]).replace(/\s/g, " ");
    expect(mensaje).toBe(
      `Hola Ana, te escribimos de Punto iOS por tu solicitud de canje CAN-000004. Por tu iPhone 13 128 GB te ofrecemos ${pesos(450000)}, válido hasta el 22 dic 2026. Podés aceptarla o rechazarla desde Mi cuenta, en Canjes: ${window.location.origin}/mi-cuenta?pestana=canjes`,
    );
  });

  it("sin oferta vigente el WhatsApp solo saluda por la solicitud", async () => {
    const fetchMock = stubServidor(VER, { [DETALLE]: () => json(nueva()) });

    await cargar(fetchMock);

    const href = screen.getByRole("link", { name: /Avisar por WhatsApp/ }).getAttribute("href")!;
    expect(decodeURIComponent(href.split("?text=")[1])).toBe(
      "Hola Ana Pérez, te escribimos de Punto iOS por tu solicitud de canje CAN-000004.",
    );
  });

  it("con el plazo finalizado lo marca y el WhatsApp no repite la oferta vencida", async () => {
    const fetchMock = stubServidor(VER, {
      [DETALLE]: () => json(canje({ plazoFinalizado: true, ofertaVigente: oferta({ plazoHasta: "2026-12-18" }), ofertas: [oferta({ plazoHasta: "2026-12-18" })] })),
    });

    await cargar(fetchMock);

    const etiqueta = within(screen.getByRole("region", { name: "Ofertas" })).getByText("Plazo finalizado");
    expect(etiqueta).toHaveClass("pedido-vence");
    expect(etiqueta).toHaveAttribute("data-vencido", "true");
    const href = screen.getByRole("link", { name: /Avisar por WhatsApp/ }).getAttribute("href")!;
    expect(decodeURIComponent(href)).not.toContain("te ofrecemos");
  });

  it("con un teléfono que no sirve para WhatsApp lo avisa", async () => {
    const fetchMock = stubServidor(VER, {
      [DETALLE]: () => json(canje({ cliente: { cuentaClienteId: "cc1", clienteId: null, nombre: "Ana Pérez", telefono: "123" } })),
    });

    await cargar(fetchMock);

    expect(screen.queryByRole("link", { name: /Avisar por WhatsApp/ })).not.toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Cliente" })).toHaveTextContent("El teléfono del cliente no sirve para WhatsApp.");
  });

  it("muestra el cierre con su motivo y nota", async () => {
    const fetchMock = stubServidor(VER, {
      [DETALLE]: () =>
        json(canje({ estado: "cerrada", motivoCierre: "concretada", cerradaEn: "2026-12-20T18:00:00Z", notaCierre: "Se llevó el 15 Pro" })),
    });

    await cargar(fetchMock);

    const fechas = screen.getByRole("region", { name: "Fechas" });
    expect(fechas).toHaveTextContent("Canje concretado");
    expect(fechas).toHaveTextContent("Se llevó el 15 Pro");
  });

  it("si la solicitud no existe lo dice", async () => {
    stubServidor(VER, { [DETALLE]: () => json({ codigo: "canje_inexistente" }, 404) });

    render(<CanjeDetalle id="c4" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No se encontró la solicitud de canje.");
  });

  it("con 403 explica que el rol no permite ver los canjes", async () => {
    stubServidor(VER, { [DETALLE]: () => json({ status: 403 }, 403) });

    render(<CanjeDetalle id="c4" />);

    expect(await screen.findByRole("alert")).toHaveTextContent("Tu rol no permite ver los canjes.");
  });
});

describe("CanjeDetalle: oferta", () => {
  it("manda la oferta con el plazo elegido y ofrece avisar por WhatsApp", async () => {
    const cotizada = canje({ ofertas: [oferta({ numero: 1, nota: null })], ofertaVigente: oferta({ numero: 1, nota: null }) });
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(nueva()), [OFERTAS]: () => json(cotizada) });

    await cargar(fetchMock);
    const formulario = screen.getByRole("form", { name: "Cargar oferta" });

    fireEvent.change(within(formulario).getByLabelText("Monto (en pesos)"), { target: { value: "450.000" } });
    fireEvent.change(within(formulario).getByLabelText("Plazo"), { target: { value: "2026-12-22" } });
    fireEvent.click(within(formulario).getByRole("button", { name: "Enviar oferta" }));

    await screen.findByText("Oferta enviada. Avisale al cliente por WhatsApp.");
    expect(cuerpo(llamadas(fetchMock, OFERTAS)[0] as [string, RequestInit])).toEqual({ monto: 450000, nota: null, plazoHasta: "2026-12-22" });
    expect(screen.getByText("Cotizada")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /Avisar por WhatsApp/ }).getAttribute("href")).toContain(encodeURIComponent("te ofrecemos"));
    expect(screen.getByRole("form", { name: "Mandar oferta nueva" })).toBeInTheDocument();
  });

  it("el plazo arranca en 3 días y va de hoy a 30 días; la nota viaja recortada", async () => {
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(nueva()), [OFERTAS]: () => json(canje()) });

    await cargar(fetchMock);
    const plazo = screen.getByLabelText("Plazo");

    expect(plazo).toHaveValue("2026-12-23");
    expect(plazo).toHaveAttribute("min", "2026-12-20");
    expect(plazo).toHaveAttribute("max", "2027-01-19");
    expect(screen.getByLabelText("Nota para el cliente (opcional)")).toHaveAttribute("maxLength", "500");

    fireEvent.change(screen.getByLabelText("Monto (en pesos)"), { target: { value: "1.500,50" } });
    fireEvent.change(screen.getByLabelText("Nota para el cliente (opcional)"), { target: { value: "  Con la caja  " } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar oferta" }));

    await screen.findByText("Oferta enviada. Avisale al cliente por WhatsApp.");
    expect(cuerpo(llamadas(fetchMock, OFERTAS)[0] as [string, RequestInit])).toEqual({
      monto: 1500.5,
      nota: "Con la caja",
      plazoHasta: "2026-12-23",
    });
  });

  it("no manda una oferta sin monto o con el plazo fuera de rango", async () => {
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(nueva()) });

    await cargar(fetchMock);
    const formulario = screen.getByRole("form", { name: "Cargar oferta" });

    fireEvent.click(within(formulario).getByRole("button", { name: "Enviar oferta" }));
    expect(within(formulario).getByRole("alert")).toHaveTextContent("Escribí el monto de la oferta");

    fireEvent.change(within(formulario).getByLabelText("Monto (en pesos)"), { target: { value: "450.000" } });
    fireEvent.change(within(formulario).getByLabelText("Plazo"), { target: { value: "2027-01-20" } });
    fireEvent.click(within(formulario).getByRole("button", { name: "Enviar oferta" }));
    expect(within(formulario).getByRole("alert")).toHaveTextContent("Elegí un plazo desde hoy hasta dentro de 30 días.");

    expect(llamadas(fetchMock, OFERTAS)).toEqual([]);
  });

  it("plazo_invalido queda en el formulario sin perder lo escrito", async () => {
    const fetchMock = stubServidor(GESTION, {
      [DETALLE]: () => json(nueva()),
      [OFERTAS]: () => json({ codigo: "plazo_invalido", title: "Elegí un plazo desde hoy hasta dentro de 30 días." }, 400),
    });

    await cargar(fetchMock);
    const formulario = screen.getByRole("form", { name: "Cargar oferta" });
    fireEvent.change(within(formulario).getByLabelText("Monto (en pesos)"), { target: { value: "450.000" } });
    fireEvent.click(within(formulario).getByRole("button", { name: "Enviar oferta" }));

    expect(await within(formulario).findByRole("alert")).toHaveTextContent("Elegí un plazo desde hoy hasta dentro de 30 días.");
    expect(within(formulario).getByLabelText("Monto (en pesos)")).toHaveValue("450.000");
    expect(screen.queryByText("Oferta enviada. Avisale al cliente por WhatsApp.")).not.toBeInTheDocument();
  });

  it("transicion_invalida lo explica y vuelve a leer la ficha", async () => {
    let lecturas = 0;
    const fetchMock = stubServidor(GESTION, {
      [DETALLE]: () => json(++lecturas === 1 ? nueva() : canje({ estado: "aceptada" })),
      [OFERTAS]: () => json({ codigo: "transicion_invalida" }, 409),
    });

    await cargar(fetchMock);
    fireEvent.change(screen.getByLabelText("Monto (en pesos)"), { target: { value: "450.000" } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar oferta" }));

    expect(await screen.findByText("Ese cambio ya no es posible: la solicitud cambió mientras tanto. Actualizamos la ficha.")).toBeInTheDocument();
    await screen.findByText("Aceptada");
    expect(llamadas(fetchMock, DETALLE)).toHaveLength(2);
    expect(screen.queryByLabelText("Monto (en pesos)")).not.toBeInTheDocument();
  });

  it("sin permiso de precios no ofrece cargar la oferta y dice quién la pone; cerrar sigue igual", async () => {
    const fetchMock = stubServidor(["canjes.ver", "canjes.gestionar"], { [DETALLE]: () => json(nueva()) });

    await cargar(fetchMock);
    expect(await screen.findByText("Las ofertas las pone Gestión.")).toBeInTheDocument();
    expect(screen.queryByRole("form", { name: "Cargar oferta" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Cerrar solicitud" })).toBeEnabled();
  });

  it("con 403 al ofertar dice que el rol no permite gestionar canjes", async () => {
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(nueva()), [OFERTAS]: () => json({ status: 403 }, 403) });

    await cargar(fetchMock);
    fireEvent.change(screen.getByLabelText("Monto (en pesos)"), { target: { value: "450.000" } });
    fireEvent.click(screen.getByRole("button", { name: "Enviar oferta" }));

    expect(await screen.findByText("Tu rol no permite gestionar canjes.")).toBeInTheDocument();
  });

  it("en cotizada y rechazada se manda una oferta nueva; en aceptada no", async () => {
    let estado: CanjePanel["estado"] = "rechazada";
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(canje({ estado })) });

    await cargar(fetchMock);
    expect(screen.getByRole("form", { name: "Mandar oferta nueva" })).toBeInTheDocument();
    cleanup();

    estado = "aceptada";
    await cargar(fetchMock);
    expect(screen.queryByRole("form", { name: /oferta/ })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Cerrar solicitud" })).toBeInTheDocument();
  });

  it("sin conexión Enviar oferta y Cerrar solicitud están desactivados", async () => {
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(nueva()) });

    await cargar(fetchMock, "sin-internet");

    const enviar = screen.getByRole("button", { name: "Enviar oferta" });
    expect(enviar).toBeDisabled();
    expect(enviar).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    fireEvent.submit(enviar.closest("form")!);
    expect(llamadas(fetchMock, OFERTAS)).toEqual([]);
    const cerrar = screen.getByRole("button", { name: "Cerrar solicitud" });
    expect(cerrar).toBeDisabled();
    expect(cerrar).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
  });
});

describe("CanjeDetalle: cierre", () => {
  it("cerrar pide el motivo y manda { motivo: sin_acuerdo, nota: null }", async () => {
    const cerrada = canje({ estado: "cerrada", motivoCierre: "sin_acuerdo", cerradaEn: "2026-12-20T16:00:00Z" });
    const fetchMock = stubServidor(GESTION, { [DETALLE]: () => json(canje()), [CERRAR]: () => json(cerrada) });

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Cerrar solicitud" }));

    const dialogo = screen.getByRole("dialog", { name: "¿Cerrar la solicitud CAN-000004?" });
    expect(within(dialogo).getByRole("radio", { name: "Canje concretado" })).not.toBeChecked();
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar solicitud" }));
    expect(within(dialogo).getByRole("alert")).toHaveTextContent("Elegí si el canje se concretó o se cayó la negociación.");
    expect(llamadas(fetchMock, CERRAR)).toEqual([]);

    fireEvent.click(within(dialogo).getByRole("radio", { name: "Se cayó la negociación" }));
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar solicitud" }));

    await screen.findByText("Solicitud cerrada.");
    expect(cuerpo(llamadas(fetchMock, CERRAR)[0] as [string, RequestInit])).toEqual({ motivo: "sin_acuerdo", nota: null });
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByText("Cerrada", { selector: ".canje-estado" })).toHaveAttribute("data-estado", "cerrada");
    expect(screen.getByRole("region", { name: "Fechas" })).toHaveTextContent("Se cayó la negociación");
    expect(screen.queryByRole("button", { name: "Cerrar solicitud" })).not.toBeInTheDocument();
    expect(screen.queryByRole("form", { name: /oferta/ })).not.toBeInTheDocument();
  });

  it("manda la nota del cierre y un error de la nota queda en el diálogo", async () => {
    const fetchMock = stubServidor(GESTION, {
      [DETALLE]: () => json(canje({ estado: "aceptada" })),
      [CERRAR]: () => json({ codigo: "nota_invalida", title: "La nota admite hasta 500 caracteres." }, 400),
    });

    await cargar(fetchMock);
    fireEvent.click(screen.getByRole("button", { name: "Cerrar solicitud" }));
    const dialogo = screen.getByRole("dialog");
    fireEvent.click(within(dialogo).getByRole("radio", { name: "Canje concretado" }));
    fireEvent.change(within(dialogo).getByLabelText("Nota (opcional)"), { target: { value: " Se llevó el 15 Pro " } });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Cerrar solicitud" }));

    expect(await within(dialogo).findByRole("alert")).toHaveTextContent("La nota admite hasta 500 caracteres.");
    expect(cuerpo(llamadas(fetchMock, CERRAR)[0] as [string, RequestInit])).toEqual({ motivo: "concretada", nota: "Se llevó el 15 Pro" });
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("en una solicitud cancelada no hay acciones", async () => {
    const fetchMock = stubServidor(GESTION, {
      [DETALLE]: () => json(canje({ estado: "cancelada", canceladaEn: "2026-12-20T16:00:00Z" })),
    });

    await cargar(fetchMock);

    expect(screen.queryByRole("button", { name: "Cerrar solicitud" })).not.toBeInTheDocument();
    expect(screen.queryByRole("form", { name: /oferta/ })).not.toBeInTheDocument();
    expect(screen.getByRole("region", { name: "Fechas" })).toHaveTextContent("Cancelada");
  });
});
