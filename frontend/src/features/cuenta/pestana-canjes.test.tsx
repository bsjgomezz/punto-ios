import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import type { Canje, CanjeResumen, OfertaDeCanje } from "@/features/canjes/api";
import { descripcionDeCanje, PestanaCanjes } from "./pestana-canjes";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
// Sin Blob de jsdom en el cuerpo: el Response de Node no lo sabe leer.
const imagen = () => new Response("jpg", { headers: { "Content-Type": "image/jpeg" } });

type Manejador = (init?: RequestInit) => Response | Promise<Response>;

function stubServidor(rutas: Record<string, Manejador>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const clave = `${init?.method ?? "GET"} ${url.replace(API_BASE_URL, "")}`;
    const manejador = rutas[clave];
    return manejador ? manejador(init) : json({ title: "sin stub" }, 500);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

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

const resumen = (cambios: Partial<CanjeResumen> = {}): CanjeResumen => ({
  id: "c4",
  numero: "CAN-000004",
  estado: "cotizada",
  modelo: "iphone_13",
  modeloNombre: "iPhone 13",
  almacenamiento: "128 GB",
  creadaEn: "2026-12-19T15:00:00Z",
  ofertaVigente: oferta(),
  plazoFinalizado: false,
  ...cambios,
});

const anterior = oferta({
  numero: 1,
  monto: 400000,
  nota: null,
  plazoHasta: "2026-12-20",
  respuesta: "rechazada",
  respondidaEn: "2026-12-19T20:00:00Z",
});

const canje = (cambios: Partial<Canje> = {}): Canje => ({
  ...resumen(),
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
  ...cambios,
});

const pagina = (items: CanjeResumen[], page = 1, totalPages = 1) =>
  json({ items, page, pageSize: 20, totalCount: items.length, totalPages });

const LISTA = "GET /api/v1/mi-cuenta/canjes?page=1";
const DETALLE = "GET /api/v1/mi-cuenta/canjes/c4";

const obtenerToken = () => Promise.resolve("token-ana");

const urlOriginal = {
  crear: URL.createObjectURL,
  revocar: URL.revokeObjectURL,
};

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
  let n = 0;
  URL.createObjectURL = vi.fn(() => `blob:imagen-${++n}`);
  URL.revokeObjectURL = vi.fn();
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  URL.createObjectURL = urlOriginal.crear;
  URL.revokeObjectURL = urlOriginal.revocar;
});

async function abrirDetalle() {
  render(<PestanaCanjes obtenerToken={obtenerToken} />);
  fireEvent.click(await screen.findByRole("button", { name: /CAN-000004/ }));
  return screen.findByRole("heading", { name: "Solicitud CAN-000004" });
}

describe("PestanaCanjes: lista", () => {
  it("lista los canjes con número, estado, modelo y monto de la oferta", async () => {
    const fetchMock = stubServidor({
      [LISTA]: () =>
        pagina([
          resumen(),
          resumen({
            id: "c2",
            numero: "CAN-000002",
            estado: "nueva",
            modeloNombre: "iPhone 12",
            almacenamiento: "64 GB",
            ofertaVigente: null,
          }),
        ]),
    });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);

    const fila = await screen.findByRole("button", { name: /CAN-000004/ });
    expect(fila).toHaveTextContent("Cotizada");
    expect(fila).toHaveTextContent("iPhone 13 128 GB");
    expect(fila).toHaveTextContent(/\$\s450\.000/);
    expect(fila).not.toHaveTextContent("Plazo finalizado");
    expect(within(fila).getByText("Cotizada")).toHaveAttribute("data-estado", "cotizada");
    expect(within(fila).getByText("Cotizada")).toHaveClass("estado-chip", "canje-estado");
    const otra = screen.getByRole("button", { name: /CAN-000002/ });
    expect(otra).toHaveTextContent("Nueva");
    expect(otra).toHaveTextContent("iPhone 12 64 GB");
    expect(fetchMock.mock.calls[0][1]?.headers).toMatchObject({
      Authorization: "Bearer token-ana",
    });
  });

  it("marca la fila con «Plazo finalizado»", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen({ plazoFinalizado: true })]),
    });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);

    expect(await screen.findByRole("button", { name: /CAN-000004/ })).toHaveTextContent("Plazo finalizado");
  });

  it("muestra «Cargando tus canjes…» mientras carga", async () => {
    stubServidor({ [LISTA]: () => new Promise<Response>(() => undefined) });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);

    expect(screen.getByRole("status")).toHaveTextContent("Cargando tus canjes…");
  });

  it("lista vacía ofrece «Ver el Plan canje»", async () => {
    stubServidor({ [LISTA]: () => pagina([], 1, 0) });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);

    expect(await screen.findByText("Todavía no pediste canjes.")).toBeInTheDocument();
    expect(screen.getByText("Entregá tu iPhone usado como parte de pago de uno de la tienda.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver el Plan canje" })).toHaveAttribute("href", "/plan-canje");
  });

  it("si la lista falla, avisa y permite reintentar", async () => {
    const respuestas = [json({}, 500), pagina([resumen()])];
    stubServidor({ [LISTA]: () => respuestas.shift()! });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);

    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos cargar tus canjes. Verificá tu conexión e intentá de nuevo.",
    );
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("button", { name: /CAN-000004/ })).toBeInTheDocument();
  });

  it("Ver más trae la página siguiente", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen()], 1, 2),
      "GET /api/v1/mi-cuenta/canjes?page=2": () => pagina([resumen({ id: "c1", numero: "CAN-000001" })], 2, 2),
    });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver más" }));
    expect(await screen.findByRole("button", { name: /CAN-000001/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /CAN-000004/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ver más" })).not.toBeInTheDocument();
  });
});

describe("PestanaCanjes: detalle", () => {
  it("muestra los datos, el IMEI completo, las imágenes y las ofertas; Volver regresa a la lista", async () => {
    const fetchMock = stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje()),
      "GET /api/v1/mi-cuenta/canjes/c4/imagenes/i1": imagen,
      "GET /api/v1/mi-cuenta/canjes/c4/imagenes/i2": imagen,
      "GET /api/v1/mi-cuenta/canjes/c4/imagenes/i3": imagen,
    });
    const titulo = await abrirDetalle();
    await waitFor(() => expect(titulo).toHaveFocus());

    expect(
      screen.getByText(/^Te ofrecemos \$\s450\.000,00 por tu iPhone\. La oferta vale hasta el 22 dic 2026\.$/),
    ).toBeInTheDocument();
    expect(screen.getByText("iPhone 15 Pro 256 GB")).toBeInTheDocument();
    expect(screen.getByText("iPhone 13")).toBeInTheDocument();
    expect(screen.getByText("128 GB")).toBeInTheDocument();
    expect(screen.getByText("87 %")).toBeInTheDocument();
    expect(screen.getByText("356938035643809")).toBeInTheDocument();
    expect(screen.getByText("Tiene un rayón en la tapa")).toBeInTheDocument();

    expect(
      await screen.findByRole("img", {
        name: "Captura del historial de piezas",
      }),
    ).toHaveAttribute("src", expect.stringMatching(/^blob:/));
    expect(await screen.findByRole("img", { name: "Foto 1 del equipo" })).toBeInTheDocument();
    expect(await screen.findByRole("img", { name: "Foto 2 del equipo" })).toBeInTheDocument();
    const imagenes = fetchMock.mock.calls.filter(([url]) => String(url).includes("/imagenes/"));
    expect(imagenes).toHaveLength(3);
    expect(imagenes[0][1]?.headers).toMatchObject({
      Authorization: "Bearer token-ana",
    });
    expect(
      screen.getByText(
        'Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente',
      ),
    ).toBeInTheDocument();

    const ofertas = screen.getByRole("list", { name: "Ofertas" });
    const [vigente, previa] = within(ofertas).getAllByRole("listitem");
    expect(vigente).toHaveTextContent(/\$\s450\.000/);
    expect(vigente).toHaveTextContent("Con la pantalla original");
    expect(vigente).toHaveTextContent("Válida hasta el 22 dic 2026");
    expect(previa).toHaveTextContent(/\$\s400\.000/);
    expect(previa).toHaveTextContent("Rechazada");

    const whatsapp = screen.getByRole("link", {
      name: "Escribinos por WhatsApp por la solicitud CAN-000004",
    });
    expect(new URL(whatsapp.getAttribute("href")!).searchParams.get("text")).toBe(
      "Hola, te escribo por la solicitud de canje CAN-000004.",
    );

    fireEvent.click(screen.getByRole("button", { name: "Volver a mis canjes" }));
    const fila = await screen.findByRole("button", { name: /CAN-000004/ });
    await waitFor(() => expect(fila).toHaveFocus());
  });

  it("sin historial de piezas lo aclara", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ sinHistorialDePiezas: true, imagenes: [] })),
    });
    await abrirDetalle();

    expect(screen.getByText("Historial de piezas")).toBeInTheDocument();
    expect(screen.getByText("No te aparecía la sección")).toBeInTheDocument();
  });

  it("acepta la oferta vigente mandando su número", async () => {
    const fetchMock = stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ imagenes: [] })),
      "POST /api/v1/mi-cuenta/canjes/c4/aceptar": () =>
        json(
          canje({
            imagenes: [],
            estado: "aceptada",
            ofertaVigente: oferta({
              respuesta: "aceptada",
              respondidaEn: "2026-12-20T18:00:00Z",
            }),
            ofertas: [
              anterior,
              oferta({
                respuesta: "aceptada",
                respondidaEn: "2026-12-20T18:00:00Z",
              }),
            ],
          }),
        ),
    });
    await abrirDetalle();

    fireEvent.click(screen.getByRole("button", { name: "Aceptar oferta" }));
    const dialogo = screen.getByRole("dialog", {
      name: /¿Aceptás la oferta de \$\s450\.000,00\?/,
    });
    expect(dialogo).toHaveTextContent("Después escribinos por WhatsApp para coordinar la entrega de tu iPhone y la compra.");
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, acepto la oferta" }));

    await screen.findByText("Aceptaste la oferta. Escribinos por WhatsApp para coordinar el canje.");
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(JSON.parse(String(init?.body))).toEqual({ ofertaNumero: 2 });
    expect(screen.queryByRole("button", { name: "Aceptar oferta" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar solicitud" })).not.toBeInTheDocument();

    // La lista ya muestra el estado nuevo, sin volver a pedirla.
    fireEvent.click(screen.getByRole("button", { name: "Volver a mis canjes" }));
    expect(await screen.findByRole("button", { name: /CAN-000004/ })).toHaveTextContent("Aceptada");
  });

  it("rechaza la oferta con confirmación", async () => {
    const fetchMock = stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ imagenes: [] })),
      "POST /api/v1/mi-cuenta/canjes/c4/rechazar": () =>
        json(
          canje({
            imagenes: [],
            estado: "rechazada",
            ofertaVigente: oferta({ respuesta: "rechazada" }),
          }),
        ),
    });
    await abrirDetalle();

    fireEvent.click(screen.getByRole("button", { name: "Rechazar oferta" }));
    const dialogo = screen.getByRole("dialog", {
      name: "¿Rechazás la oferta?",
    });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, rechazar" }));

    expect(await screen.findByText("Rechazaste la oferta.")).toBeInTheDocument();
    const [url, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(url).toBe(`${API_BASE_URL}/api/v1/mi-cuenta/canjes/c4/rechazar`);
    expect(JSON.parse(String(init?.body))).toEqual({ ofertaNumero: 2 });
  });

  it("con el plazo finalizado muestra «Plazo finalizado» y no ofrece aceptar", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen({ plazoFinalizado: true })]),
      [DETALLE]: () => json(canje({ imagenes: [], plazoFinalizado: true })),
    });
    await abrirDetalle();

    expect(
      screen.getByText("El plazo de la oferta terminó. Escribinos por WhatsApp si te sigue interesando."),
    ).toBeInTheDocument();
    expect(within(screen.getByRole("list", { name: "Ofertas" })).getAllByRole("listitem")[0]).toHaveTextContent(
      "Plazo finalizado",
    );
    expect(screen.queryByRole("button", { name: "Aceptar oferta" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Rechazar oferta" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Cancelar solicitud" })).toBeInTheDocument();
  });

  it("oferta_desactualizada recarga y avisa «La oferta cambió. Te mostramos la nueva.»", async () => {
    const detalles = [
      canje({ imagenes: [] }),
      canje({
        imagenes: [],
        ofertaVigente: oferta({ numero: 3, monto: 480000 }),
        ofertas: [anterior, oferta(), oferta({ numero: 3, monto: 480000 })],
      }),
    ];
    stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(detalles.length > 1 ? detalles.shift()! : detalles[0]),
      "POST /api/v1/mi-cuenta/canjes/c4/aceptar": () => json({ codigo: "oferta_desactualizada", title: "x" }, 409),
    });
    await abrirDetalle();

    fireEvent.click(screen.getByRole("button", { name: "Aceptar oferta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, acepto la oferta" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("La oferta cambió. Te mostramos la nueva.");
    expect(await screen.findByText(/Te ofrecemos \$\s480\.000,00 por tu iPhone/)).toBeInTheDocument();
  });

  it("plazo_finalizado y transicion_invalida explican y recargan", async () => {
    const cuerpos = [
      json({ codigo: "plazo_finalizado", title: "x" }, 409),
      json({ codigo: "transicion_invalida", title: "x" }, 409),
    ];
    const fetchMock = stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ imagenes: [] })),
      "POST /api/v1/mi-cuenta/canjes/c4/aceptar": () => cuerpos.shift()!,
    });
    await abrirDetalle();

    fireEvent.click(screen.getByRole("button", { name: "Aceptar oferta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, acepto la oferta" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(
      "El plazo de esta oferta terminó. Escribinos por WhatsApp si te sigue interesando.",
    );
    await waitFor(() =>
      expect(
        fetchMock.mock.calls.filter(([u, i]) => (i?.method ?? "GET") === "GET" && String(u).endsWith("/canjes/c4")),
      ).toHaveLength(2),
    );

    fireEvent.click(await screen.findByRole("button", { name: "Aceptar oferta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, acepto la oferta" }));
    await waitFor(() =>
      expect(screen.getByRole("alert")).toHaveTextContent(
        "Esta solicitud cambió mientras tanto. Actualizala y probá de nuevo.",
      ),
    );
  });

  it("otro error no recarga y pide verificar la conexión", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ imagenes: [] })),
      "POST /api/v1/mi-cuenta/canjes/c4/rechazar": () => json({}, 500),
    });
    await abrirDetalle();

    fireEvent.click(screen.getByRole("button", { name: "Rechazar oferta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, rechazar" }));
    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos guardar tu respuesta. Verificá tu conexión e intentá de nuevo.",
    );
  });

  it("cancela una solicitud nueva con confirmación", async () => {
    const nueva = {
      estado: "nueva" as const,
      ofertaVigente: null,
      ofertas: [],
      imagenes: [],
    };
    const fetchMock = stubServidor({
      [LISTA]: () => pagina([resumen({ estado: "nueva", ofertaVigente: null })]),
      [DETALLE]: () => json(canje(nueva)),
      "POST /api/v1/mi-cuenta/canjes/c4/cancelar": () =>
        json(
          canje({
            ...nueva,
            estado: "cancelada",
            canceladaEn: "2026-12-20T18:00:00Z",
          }),
        ),
    });
    await abrirDetalle();

    expect(
      screen.getByText("Recibimos tu solicitud. Estamos revisando los datos para mandarte una oferta."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Aceptar oferta" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Rechazar oferta" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Cancelar solicitud" }));
    const dialogo = screen.getByRole("dialog", {
      name: "¿Cancelar la solicitud CAN-000004?",
    });
    fireEvent.click(
      within(dialogo).getByRole("button", {
        name: "Sí, cancelar la solicitud",
      }),
    );

    expect(await screen.findByText("Cancelaste la solicitud.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar solicitud" })).not.toBeInTheDocument();
    expect(fetchMock.mock.calls.some(([u, i]) => i?.method === "POST" && String(u).endsWith("/c4/cancelar"))).toBe(
      true,
    );
  });

  it("cancelar solo aparece en nueva o cotizada", async () => {
    for (const estado of ["aceptada", "rechazada", "cerrada", "cancelada"] as const) {
      stubServidor({
        [LISTA]: () => pagina([resumen({ estado })]),
        [DETALLE]: () => json(canje({ estado, imagenes: [] })),
      });
      await abrirDetalle();
      expect(screen.queryByRole("button", { name: "Cancelar solicitud" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Aceptar oferta" })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Rechazar oferta" })).not.toBeInTheDocument();
      cleanup();
      vi.unstubAllGlobals();
    }
  });

  it("si la solicitud no existe lo dice sin ofrecer reintentar", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json({ codigo: "canje_inexistente", title: "x" }, 404),
    });
    render(<PestanaCanjes obtenerToken={obtenerToken} />);
    fireEvent.click(await screen.findByRole("button", { name: /CAN-000004/ }));

    expect(await screen.findByRole("alert")).toHaveTextContent("No encontramos esa solicitud.");
    expect(screen.queryByRole("button", { name: "Reintentar" })).not.toBeInTheDocument();
  });
});

describe("PestanaCanjes: oferta aceptada", () => {
  const COORDINAR = "Coordinar por WhatsApp la solicitud CAN-000004";
  const ESCRIBINOS = "Escribinos por WhatsApp por la solicitud CAN-000004";
  const aceptada = oferta({ respuesta: "aceptada", respondidaEn: "2026-12-20T18:00:00Z" });
  const canjeAceptado = () =>
    canje({ estado: "aceptada", imagenes: [], ofertaVigente: aceptada, ofertas: [anterior, aceptada] });

  function stubAceptado() {
    stubServidor({
      [LISTA]: () => pagina([resumen({ estado: "aceptada", ofertaVigente: aceptada })]),
      [DETALLE]: () => json(canjeAceptado()),
    });
  }

  it("con la oferta aceptada muestra destacado «Coordinar por WhatsApp» con número, equipo y monto", async () => {
    stubAceptado();
    await abrirDetalle();

    const boton = screen.getByRole("link", { name: COORDINAR });
    expect(boton).toHaveTextContent("Coordinar por WhatsApp");
    expect(boton).toHaveAttribute("data-grande", "true");
    const destacado = boton.closest<HTMLElement>(".cj-destino")!;
    expect(within(destacado).getByText("Coordiná tu canje")).toBeInTheDocument();
    expect(
      within(destacado).getByText("Aceptaste $ 450.000,00 por tu iPhone 13 128 GB. Solicitud CAN-000004."),
    ).toBeInTheDocument();
    expect(new URL(boton.getAttribute("href")!).searchParams.get("text")!.replace(/\s/g, " ")).toBe(
      "Hola, acepté la oferta de $ 450.000,00 por mi iPhone 13 128 GB (solicitud CAN-000004). Quiero coordinar la entrega.",
    );
    expect(screen.queryByRole("link", { name: ESCRIBINOS })).not.toBeInTheDocument();
  });

  it("al aceptar la oferta el botón aparece sin recargar", async () => {
    const fetchMock = stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ imagenes: [] })),
      "POST /api/v1/mi-cuenta/canjes/c4/aceptar": () => json(canjeAceptado()),
    });
    await abrirDetalle();
    fireEvent.click(screen.getByRole("button", { name: "Aceptar oferta" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, acepto la oferta" }));

    expect(await screen.findByRole("link", { name: COORDINAR })).toBeInTheDocument();
    expect(
      fetchMock.mock.calls.filter(([u, i]) => (i?.method ?? "GET") === "GET" && String(u).endsWith("/canjes/c4")),
    ).toHaveLength(1);
  });

  it("una cotizada sigue con «Escribinos por WhatsApp» y sin el destacado", async () => {
    stubServidor({
      [LISTA]: () => pagina([resumen()]),
      [DETALLE]: () => json(canje({ imagenes: [] })),
    });
    await abrirDetalle();

    expect(screen.getByRole("link", { name: ESCRIBINOS })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: COORDINAR })).not.toBeInTheDocument();
    expect(screen.queryByText("Coordiná tu canje")).not.toBeInTheDocument();
  });

  it("sin número de WhatsApp no hay botón", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    stubAceptado();
    await abrirDetalle();

    expect(screen.getByText("Coordiná tu canje")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });
});

describe("descripcionDeCanje", () => {
  const sinEspacios = (texto: string) => texto.replace(/\s/g, " ");

  it("explica cada estado con las palabras del cliente", () => {
    expect(descripcionDeCanje(canje({ estado: "nueva", ofertaVigente: null }))).toBe(
      "Recibimos tu solicitud. Estamos revisando los datos para mandarte una oferta.",
    );
    expect(sinEspacios(descripcionDeCanje(canje()))).toBe(
      "Te ofrecemos $ 450.000,00 por tu iPhone. La oferta vale hasta el 22 dic 2026.",
    );
    expect(descripcionDeCanje(canje({ plazoFinalizado: true }))).toBe(
      "El plazo de la oferta terminó. Escribinos por WhatsApp si te sigue interesando.",
    );
    expect(descripcionDeCanje(canje({ estado: "aceptada" }))).toBe(
      "Aceptaste la oferta. Escribinos por WhatsApp para coordinar el canje.",
    );
    expect(descripcionDeCanje(canje({ estado: "rechazada" }))).toBe("Rechazaste la oferta.");
    expect(descripcionDeCanje(canje({ estado: "cerrada", motivoCierre: "concretada" }))).toBe("Canje concretado.");
    expect(descripcionDeCanje(canje({ estado: "cerrada", motivoCierre: "sin_acuerdo" }))).toBe(
      "Cerramos la solicitud.",
    );
    expect(descripcionDeCanje(canje({ estado: "cancelada" }))).toBe("Cancelaste la solicitud.");
  });
});
