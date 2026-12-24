import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import { misComentariosDeEjemplo } from "@/features/comentarios/ejemplos.test-utils";
import type { CelularDePedidoDto, PedidoDto, PedidoResumenDto } from "@/features/tienda/carrito/api";
import { comprobanteDeEjemplo, datosDeEjemplo } from "@/features/tienda/carrito/ejemplos-carrito.test-utils";
import { descripcionDeEstado, PestanaCompras, textoDeEstadoDePago } from "./pestana-compras";

const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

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

const resumen = (cambios: Partial<PedidoResumenDto> = {}): PedidoResumenDto => ({
  id: "p12",
  numero: "PED-000012",
  estado: "pendiente",
  entrega: "retiro",
  total: 50000,
  cantidadDeUnidades: 2,
  creadoEn: "2026-12-05T15:00:00Z",
  venceEn: "2026-12-07T15:00:00Z",
  formaDePago: "whatsapp",
  estadoDePago: "sin_pagar",
  ...cambios,
});

const pedido = (cambios: Partial<PedidoDto> = {}): PedidoDto => ({
  ...resumen(),
  direccion: null,
  nota: "Lo paso a buscar el viernes",
  items: [
    {
      varianteId: "v2",
      productoId: "a1",
      productoNombre: "Funda de silicona MagSafe",
      varianteNombre: "iPhone 15 · Lila",
      precioUnitario: 25000,
      cantidad: 2,
      subtotal: 50000,
    },
  ],
  preparadoEn: null,
  entregadoEn: null,
  canceladoEn: null,
  canceladoPor: null,
  motivoCancelacion: null,
  medioDePago: null,
  pagadoEn: null,
  devueltoEn: null,
  comprobantes: [],
  datosParaTransferir: null,
  ...cambios,
});

const pagina = (items: PedidoResumenDto[], page = 1, totalPages = 1) =>
  json({ items, page, pageSize: 20, totalCount: items.length, totalPages });

const obtenerToken = () => Promise.resolve("token-ana");

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe("PestanaCompras", () => {
  it("lista los pedidos con número, fecha, estado, entrega y total", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
        pagina([
          resumen(),
          resumen({ id: "p9", numero: "PED-000009", estado: "entregado", entrega: "envio", total: 8000, cantidadDeUnidades: 1 }),
        ]),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    expect(fila).toHaveTextContent("Pendiente");
    expect(fila).toHaveTextContent("Retiro en el local · 2 unidades");
    expect(fila).toHaveTextContent(/\$\s50\.000/);
    const otra = screen.getByRole("button", { name: /PED-000009/ });
    expect(otra).toHaveTextContent("Entregado");
    expect(otra).toHaveTextContent("Envío · 1 unidad");
    expect(within(fila).getByText("Pendiente")).toHaveAttribute("data-estado", "pendiente");
    expect(fetchMock.mock.calls[0][1]?.headers).toMatchObject({ Authorization: "Bearer token-ana" });
  });

  it("Ver más trae la página siguiente", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()], 1, 2),
      "GET /api/v1/mi-cuenta/pedidos?page=2": () => pagina([resumen({ id: "p3", numero: "PED-000003" })], 2, 2),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    fireEvent.click(await screen.findByRole("button", { name: "Ver más" }));
    expect(await screen.findByRole("button", { name: /PED-000003/ })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /PED-000012/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ver más" })).not.toBeInTheDocument();
  });

  it("si la lista falla, avisa y permite reintentar", async () => {
    const respuestas = [json({}, 500), pagina([resumen()])];
    stubServidor({ "GET /api/v1/mi-cuenta/pedidos?page=1": () => respuestas.shift()! });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    expect(await screen.findByRole("alert")).toHaveTextContent("No pudimos cargar tus compras.");
    fireEvent.click(screen.getByRole("button", { name: "Reintentar" }));
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toBeInTheDocument();
  });

  it("al abrir un pedido muestra ítems, entrega, nota, fechas y WhatsApp; Volver regresa a la lista", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(pedido()),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));

    const titulo = await screen.findByRole("heading", { name: "Pedido PED-000012" });
    await waitFor(() => expect(titulo).toHaveFocus());
    expect(screen.getByText("Recibimos tu pedido")).toBeInTheDocument();
    const items = screen.getByRole("list", { name: "Productos" });
    expect(items).toHaveTextContent("Funda de silicona MagSafe");
    expect(items).toHaveTextContent("iPhone 15 · Lila");
    expect(items).toHaveTextContent(/2 × \$\s25\.000/);
    expect(screen.getByText("Retiro en el local")).toBeInTheDocument();
    expect(screen.getByText("Lo paso a buscar el viernes")).toBeInTheDocument();
    expect(screen.getByText("Reserva hasta")).toBeInTheDocument();
    const whatsapp = screen.getByRole("link", { name: "Escribinos por WhatsApp por el pedido PED-000012" });
    expect(new URL(whatsapp.getAttribute("href")!).searchParams.get("text")).toBe(
      "Hola, te escribo por el pedido PED-000012.",
    );

    fireEvent.click(screen.getByRole("button", { name: "Volver a mis compras" }));
    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    await waitFor(() => expect(fila).toHaveFocus());
  });

  it("cancela un pedido pendiente con confirmación y motivo opcional", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(pedido()),
      "POST /api/v1/mi-cuenta/pedidos/p12/cancelar": () =>
        json(
          pedido({
            estado: "cancelado",
            canceladoPor: "cliente",
            canceladoEn: "2026-12-05T16:00:00Z",
            motivoCancelacion: "Me equivoqué de modelo",
          }),
        ),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));

    fireEvent.click(await screen.findByRole("button", { name: "Cancelar pedido" }));
    const dialogo = screen.getByRole("dialog", { name: "¿Cancelar el pedido PED-000012?" });
    fireEvent.change(within(dialogo).getByLabelText("Motivo (opcional)"), {
      target: { value: "  Me equivoqué de modelo " },
    });
    fireEvent.click(within(dialogo).getByRole("button", { name: "Sí, cancelar el pedido" }));

    expect(await screen.findByText("Motivo: Me equivoqué de modelo")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
    const [, init] = fetchMock.mock.calls.find(([, i]) => i?.method === "POST")!;
    expect(JSON.parse(String(init?.body))).toEqual({ motivo: "Me equivoqué de modelo" });

    // La lista ya muestra el estado nuevo, sin volver a pedirla.
    fireEvent.click(screen.getByRole("button", { name: "Volver a mis compras" }));
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toHaveTextContent("Cancelado");
  });

  it("si el local ya lo preparó (transicion_invalida) lo explica y recarga el pedido", async () => {
    const detalles = [pedido(), pedido({ estado: "preparado", preparadoEn: "2026-12-05T16:00:00Z" })];
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(detalles.shift() ?? pedido({ estado: "preparado" })),
      "POST /api/v1/mi-cuenta/pedidos/p12/cancelar": () => json({ codigo: "transicion_invalida", title: "x" }, 409),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));
    fireEvent.click(await screen.findByRole("button", { name: "Cancelar pedido" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, cancelar el pedido" }));

    expect(await screen.findByRole("alert")).toHaveTextContent("Este pedido ya no se puede cancelar desde acá.");
    expect(await screen.findByText("Listo para retirar")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
  });
});

/** Abre el detalle de `detalle`; el servidor responde el mismo pedido salvo que se pasen otras rutas. */
async function abrir(detalle: PedidoDto, rutas: Record<string, Manejador> = {}) {
  const fetchMock = stubServidor({
    "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
      pagina([resumen({ estado: detalle.estado, formaDePago: detalle.formaDePago, estadoDePago: detalle.estadoDePago })]),
    "GET /api/v1/mi-cuenta/pedidos/p12": () => json(detalle),
    ...rutas,
  });
  render(<PestanaCompras obtenerToken={obtenerToken} />);
  fireEvent.click(await screen.findByRole("button", { name: /PED-000012/ }));
  await screen.findByRole("heading", { name: "Pedido PED-000012" });
  return fetchMock;
}

const YA_INFORMADO = "Ya nos informaste el pago: para cancelar el pedido escribinos por WhatsApp.";
const porTransferencia = (cambios: Partial<PedidoDto> = {}) =>
  pedido({ formaDePago: "transferencia", datosParaTransferir: datosDeEjemplo, ...cambios });
const informado = () =>
  porTransferencia({ estadoDePago: "informado", datosParaTransferir: null, comprobantes: [comprobanteDeEjemplo()] });
const dato = (etiqueta: string) => screen.getByText(etiqueta, { selector: "dt" }).nextElementSibling;

describe("PestanaCompras: el pago", () => {
  beforeEach(() => {
    vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:comprobante");
    vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => undefined);
  });
  afterEach(() => vi.restoreAllMocks());

  it('la fila muestra el chip "Pago informado", y ninguno si está sin pagar', async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
        pagina([resumen({ estadoDePago: "informado" }), resumen({ id: "p9", numero: "PED-000009", estado: "entregado" })]),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    const chip = within(fila).getByText("Pago informado");
    expect(chip).toHaveClass("estado-chip", "pago-estado");
    expect(chip).toHaveAttribute("data-estado", "informado");
    const entregado = screen.getByRole("button", { name: /PED-000009/ });
    expect(entregado.querySelector(".pago-estado")).toBeNull();
    expect(entregado).not.toHaveTextContent("Sin pagar");
  });

  it("un pedido por transferencia sin pagar muestra los datos y el plazo", async () => {
    await abrir(porTransferencia());

    expect(dato("Forma de pago")).toHaveTextContent("Transferencia");
    expect(dato("Estado del pago")).toHaveTextContent("Sin pagar");
    expect(screen.getByRole("region", { name: "Pagá por transferencia" })).toHaveTextContent(datosDeEjemplo.cbu);
    expect(screen.getByRole("button", { name: "Cancelar pedido" })).toBeInTheDocument();
  });

  it("al subir el comprobante lo confirma, deja de ofrecer cancelar y actualiza la fila", async () => {
    await abrir(porTransferencia(), {
      "POST /api/v1/mi-cuenta/pedidos/p12/comprobante": () => json(informado()),
    });
    fireEvent.change(screen.getByLabelText("Comprobante de la transferencia"), {
      target: { files: [new File(["img"], "comprobante.png", { type: "image/png" })] },
    });
    fireEvent.click(screen.getByRole("button", { name: "Subir comprobante" }));

    expect(await screen.findByText(/^Recibimos tu comprobante/)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Pago por transferencia" })).toHaveFocus();
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Volver a mis compras" }));
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toHaveTextContent("Pago informado");
  });

  it('un pedido por WhatsApp con datos ofrece "Pagar por transferencia" y lo despliega', async () => {
    await abrir(pedido({ datosParaTransferir: datosDeEjemplo }));

    expect(dato("Forma de pago")).toHaveTextContent("A coordinar por WhatsApp");
    expect(screen.queryByText(datosDeEjemplo.cbu)).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Pagar por transferencia" }));

    expect(screen.getByText(datosDeEjemplo.cbu)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Pagá por transferencia" })).toHaveFocus();
    expect(screen.queryByRole("button", { name: "Pagar por transferencia" })).not.toBeInTheDocument();
  });

  it("un pedido por WhatsApp sin datos no ofrece transferir", async () => {
    await abrir(pedido());
    expect(screen.queryByRole("button", { name: "Pagar por transferencia" })).not.toBeInTheDocument();
  });

  it("por transferencia y sin datos del local ofrece WhatsApp una sola vez", async () => {
    await abrir(porTransferencia({ datosParaTransferir: null, venceEn: "2100-01-01T00:00:00Z" }));
    expect(screen.getByText("Escribinos por WhatsApp para coordinar el pago.")).toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: /^Escribinos por WhatsApp/ })).toHaveLength(1);
  });

  it("con pago informado no ofrece cancelar y lo explica", async () => {
    await abrir(informado());

    expect(dato("Estado del pago")).toHaveTextContent("Pago informado");
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();
    expect(screen.getByText(YA_INFORMADO)).toBeInTheDocument();
    // La reserva ya no vence: no se muestra una fecha límite.
    expect(screen.queryByText("Reserva hasta")).not.toBeInTheDocument();
  });

  it("si el pago se informó desde otro lado (pago_en_curso), lo explica una vez y recarga", async () => {
    const detalles = [pedido(), informado()];
    await abrir(pedido(), {
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(detalles.shift() ?? informado()),
      "POST /api/v1/mi-cuenta/pedidos/p12/cancelar": () => json({ codigo: "pago_en_curso", title: "x" }, 409),
    });
    fireEvent.click(screen.getByRole("button", { name: "Cancelar pedido" }));
    fireEvent.click(screen.getByRole("button", { name: "Sí, cancelar el pedido" }));

    // Al recargar, el aviso pasa a ser la explicación fija: es otro elemento, así que no se guarda la referencia.
    await screen.findByText(YA_INFORMADO);
    await waitFor(() => expect(dato("Estado del pago")).toHaveTextContent("Pago informado"));
    expect(screen.getAllByText(YA_INFORMADO)).toHaveLength(1);
    expect(screen.queryByRole("button", { name: "Cancelar pedido" })).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("button", { name: "Volver a mis compras" }));
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toHaveTextContent("Pago informado");
  });

  it("muestra los comprobantes con su estado y el motivo del rechazo", async () => {
    const archivo = () => new Response("x");
    await abrir(
      porTransferencia({
        estadoDePago: "informado",
        datosParaTransferir: null,
        comprobantes: [
          comprobanteDeEjemplo({ id: "c1", estado: "rechazado", motivoRechazo: "No se ve el monto" }),
          comprobanteDeEjemplo({ id: "c2", tipoContenido: "application/pdf" }),
        ],
      }),
      {
        "GET /api/v1/mi-cuenta/pedidos/p12/comprobantes/c1": archivo,
        "GET /api/v1/mi-cuenta/pedidos/p12/comprobantes/c2": archivo,
      },
    );

    const filas = within(screen.getByRole("list", { name: "Comprobantes" })).getAllByRole("listitem");
    expect(filas).toHaveLength(2);
    expect(filas[0]).toHaveTextContent("5 de dic de 2026, 13:00");
    expect(filas[0]).toHaveTextContent("Rechazado: No se ve el monto");
    expect(await within(filas[0]).findByRole("img")).toHaveAttribute("src", "blob:comprobante");
    expect(filas[1]).toHaveTextContent("En revisión");
    expect(await within(filas[1]).findByRole("link", { name: "Ver comprobante (PDF)" })).toBeInTheDocument();
  });

  it("a_devolver lo explica, y devuelto dice cuándo", async () => {
    await abrir(
      porTransferencia({
        estado: "cancelado",
        canceladoPor: "local",
        estadoDePago: "a_devolver",
        medioDePago: "transferencia",
        datosParaTransferir: null,
      }),
    );
    expect(dato("Estado del pago")).toHaveTextContent("Te lo devolvemos");
    expect(
      screen.getByText("Cancelamos el pedido: te devolvemos lo que pagaste por transferencia."),
    ).toBeInTheDocument();
    cleanup();

    await abrir(
      porTransferencia({
        estado: "cancelado",
        canceladoPor: "local",
        estadoDePago: "devuelto",
        medioDePago: "transferencia",
        devueltoEn: "2026-12-08T15:00:00Z",
        datosParaTransferir: null,
      }),
    );
    expect(screen.getByText("Te devolvimos el pago el 8 dic 2026.")).toBeInTheDocument();
  });

  it("si se había pagado en efectivo, la devolución no habla de una transferencia", async () => {
    await abrir(pedido({ estado: "cancelado", canceladoPor: "local", estadoDePago: "a_devolver", medioDePago: "efectivo" }));
    expect(screen.getByText("Cancelamos el pedido: te devolvemos lo que pagaste.")).toBeInTheDocument();
  });

  it('un pedido entregado antes de esta función nunca dice "Sin pagar"', async () => {
    await abrir(pedido({ estado: "entregado", entregadoEn: "2026-12-06T15:00:00Z" }));
    expect(dato("Estado del pago")).toHaveTextContent("Pagado");
    expect(screen.queryByText("Sin pagar")).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Pagar por transferencia" })).not.toBeInTheDocument();
  });

  it("textoDeEstadoDePago nombra cada estado, y sin pagar no lleva chip", () => {
    expect(
      ["informado", "pagado", "rechazado", "a_devolver", "devuelto", "sin_pagar"].map(textoDeEstadoDePago),
    ).toEqual(["Pago informado", "Pagado", "Comprobante rechazado", "Te lo devolvemos", "Devuelto", null]);
  });
});

describe("PestanaCompras: iPhones", () => {
  const FOTO = "GET /api/v1/mi-cuenta/pedidos/p12/celulares/c1/foto";
  const iphone = (cambios: Partial<CelularDePedidoDto> = {}): CelularDePedidoDto => ({
    celularId: "c1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color: "Azul",
    tieneFoto: true,
    precio: 850000,
    ...cambios,
  });
  const fotosPedidas = (fetchMock: ReturnType<typeof stubServidor>) =>
    fetchMock.mock.calls.filter(([url]) => url.includes("/celulares/"));

  beforeEach(() => {
    vi.spyOn(URL, "createObjectURL").mockReturnValue("blob:foto");
    vi.spyOn(URL, "revokeObjectURL").mockImplementation(() => undefined);
  });
  afterEach(() => vi.restoreAllMocks());

  it("la fila y el detalle muestran el iPhone con almacenamiento, color y foto", async () => {
    const celulares = [iphone()];
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen({ celulares, total: 900000, cantidadDeUnidades: 3 })]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(pedido({ celulares, total: 900000, cantidadDeUnidades: 3 })),
      [FOTO]: () => new Response("x"),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    expect(fila).toHaveTextContent("iPhone 13");
    expect(fila).toHaveTextContent("128 GB · Azul");
    await waitFor(() => expect(fila.querySelector("img")).toHaveAttribute("src", "blob:foto"));
    // La fila es un botón: no puede llevar un enlace adentro.
    expect(fila.querySelector("a")).toBeNull();
    expect(fotosPedidas(fetchMock)[0][1]?.headers).toMatchObject({ Authorization: "Bearer token-ana" });

    fireEvent.click(fila);
    const items = within(await screen.findByRole("list", { name: "Productos" })).getAllByRole("listitem");
    expect(items).toHaveLength(3);
    expect(items[0]).toHaveTextContent("iPhone 13");
    expect(items[0]).toHaveTextContent("128 GB · Azul");
    expect(items[0]).toHaveTextContent(/1 × \$\s850\.000/);
    expect(items[0].querySelector(".cuenta-compra-item-subtotal")).toHaveTextContent(/^\$\s850\.000$/);
    expect(await within(items[0]).findByRole("link")).toHaveAttribute("href", "blob:foto");
    expect(within(items[0]).getByRole("img", { name: "Foto de iPhone 13 128 GB Azul" })).toBeInTheDocument();
    expect(items[1]).toHaveTextContent("Funda de silicona MagSafe");
  });

  it("un iPhone sin foto no la pide", async () => {
    const fetchMock = await abrir(pedido({ celulares: [iphone({ tieneFoto: false, color: null })], items: [] }));

    const [item] = within(screen.getByRole("list", { name: "Productos" })).getAllByRole("listitem");
    expect(item).toHaveTextContent("128 GB");
    expect(item).not.toHaveTextContent("·");
    expect(item.querySelector(".foto-miniatura")).toHaveAttribute("aria-hidden", "true");
    expect(fotosPedidas(fetchMock)).toHaveLength(0);
  });

  it("sin celulares en la respuesta (una API anterior) la fila y el detalle quedan como siempre", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([resumen()]),
      "GET /api/v1/mi-cuenta/pedidos/p12": () => json(pedido()),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);

    const fila = await screen.findByRole("button", { name: /PED-000012/ });
    expect(fila.querySelector(".foto-miniatura")).toBeNull();
    expect(fila.querySelectorAll(".cuenta-compra-entrega")).toHaveLength(1);
    fireEvent.click(fila);
    expect(within(await screen.findByRole("list", { name: "Productos" })).getAllByRole("listitem")).toHaveLength(2);
    expect(fotosPedidas(fetchMock)).toHaveLength(0);
  });
});

describe("PestanaCompras: coordinar la entrega", () => {
  const COORDINAR = "Coordinar la entrega por WhatsApp del pedido PED-000012";

  it("un pedido pagado solo con accesorios también ofrece coordinar la entrega", async () => {
    await abrir(pedido({ estadoDePago: "pagado", entrega: "envio" }));

    const boton = screen.getByRole("link", { name: COORDINAR });
    expect(new URL(boton.getAttribute("href")!).searchParams.get("text")).toBe(
      "Hola, ya está confirmado el pago de mi pedido PED-000012. Quiero coordinar el envío.",
    );
    // Va debajo del estado, antes de los productos.
    const productos = screen.getByRole("list", { name: "Productos" });
    expect(boton.compareDocumentPosition(productos) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("no repite el botón de WhatsApp", async () => {
    await abrir(pedido({ estado: "preparado", estadoDePago: "pagado" }));

    expect(screen.getAllByRole("link", { name: /WhatsApp/ })).toHaveLength(1);
    expect(screen.queryByRole("link", { name: /^Escribinos por WhatsApp/ })).not.toBeInTheDocument();
  });

  it("sin número de WhatsApp lo explica sin botón", async () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    await abrir(pedido({ estadoDePago: "pagado" }));

    expect(screen.getByText("Te escribimos para coordinar la entrega.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /WhatsApp/ })).not.toBeInTheDocument();
  });

  it.each([
    ["sin confirmar el pago", { estadoDePago: "informado" }],
    ["entregado", { estado: "entregado", estadoDePago: "pagado" }],
    ["cancelado", { estado: "cancelado", canceladoPor: "local", estadoDePago: "a_devolver" }],
  ] as [string, Partial<PedidoDto>][])("%s: no aparece y queda el WhatsApp de siempre", async (_, cambios) => {
    await abrir(pedido(cambios));

    expect(screen.queryByText("Tu pago está confirmado")).not.toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: /WhatsApp/ })).toHaveLength(1);
    expect(screen.getByRole("link", { name: /^Escribinos por WhatsApp/ })).toBeInTheDocument();
  });
});

describe("descripcionDeEstado", () => {
  const base = pedido();

  it("usa las palabras del cliente para cada estado", () => {
    expect(descripcionDeEstado({ ...base, estado: "pendiente" })).toBe("Recibimos tu pedido");
    expect(descripcionDeEstado({ ...base, estado: "preparado" })).toBe("Listo para retirar");
    expect(descripcionDeEstado({ ...base, estado: "preparado", entrega: "envio" })).toBe("Listo para enviar");
    expect(descripcionDeEstado({ ...base, estado: "entregado" })).toBeNull();
  });

  it("cancelado: venció la reserva o el motivo", () => {
    expect(
      descripcionDeEstado({ ...base, estado: "cancelado", canceladoPor: "vencimiento", motivoCancelacion: "Venció la reserva" }),
    ).toBe("Venció la reserva");
    expect(
      descripcionDeEstado({ ...base, estado: "cancelado", canceladoPor: "local", motivoCancelacion: "Sin stock real" }),
    ).toBe("Motivo: Sin stock real");
  });
});

describe("comentar una compra", () => {
  const { paraComentar } = misComentariosDeEjemplo();
  const [, pedidoComentable, ventaComentable] = paraComentar;
  const entregado = resumen({ estado: "entregado" });
  const RUTA = "/api/v1/mi-cuenta/comentarios";
  const filaDelPedido = async () => (await screen.findByRole("button", { name: /PED-000012/ })).closest("li")!;

  it("el pedido entregado se comenta en su fila; los del local van en su propio bloque", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([entregado, resumen({ id: "p3", numero: "PED-000003" })]),
      [`GET ${RUTA}`]: () => json(misComentariosDeEjemplo()),
      [`POST ${RUTA}`]: () => json({ id: "c1", estrellas: 4 }, 201),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    const fila = within(await filaDelPedido());
    fireEvent.click(await fila.findByRole("button", { name: /^Contanos cómo te fue/ }));
    fireEvent.click(fila.getByRole("radio", { name: "4 de 5 estrellas" }));
    fireEvent.change(fila.getByRole("textbox"), { target: { value: "Llegó rápido y bien." } });
    fireEvent.click(fila.getByRole("button", { name: "Publicar" }));
    expect(await fila.findByText("¡Gracias! Ya se ve en la página.")).toBeInTheDocument();
    expect(fila.getByRole("button", { name: "Borrar tu comentario" })).toBeInTheDocument();
    expect(JSON.parse(String(fetchMock.mock.lastCall?.[1]?.body))).toEqual({
      tipo: "pedido",
      id: "p12",
      estrellas: 4,
      texto: "Llegó rápido y bien.",
    });

    const otra = screen.getByRole("button", { name: /PED-000003/ }).closest("li")!;
    expect(within(otra).queryByRole("button", { name: /Contanos/ })).not.toBeInTheDocument();
    const local = screen.getByRole("region", { name: "Compras en el local" });
    expect(within(local).getAllByRole("listitem")).toHaveLength(1);
    expect(within(local).getByText("Cargador 20 W")).toBeInTheDocument();
    // La reparación se comenta en Reparaciones.
    expect(screen.queryByText(/iPhone X/)).not.toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Otros pedidos" })).not.toBeInTheDocument();
  });

  it("sin pedidos en la web igual muestra las compras en el local", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([]),
      [`GET ${RUTA}`]: () => json(misComentariosDeEjemplo({ paraComentar: [ventaComentable] })),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    expect(await screen.findByRole("region", { name: "Compras en el local" })).toBeInTheDocument();
    expect(screen.getByText("Todavía no hiciste pedidos en la web.")).toBeInTheDocument();
  });

  it("un pedido que no está en la lista se comenta aparte, recién con todas las páginas a la vista", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([entregado], 1, 2),
      "GET /api/v1/mi-cuenta/pedidos?page=2": () => pagina([resumen({ id: "p3", numero: "PED-000003" })], 2, 2),
      [`GET ${RUTA}`]: () => json(misComentariosDeEjemplo({ paraComentar: [pedidoComentable, { ...pedidoComentable, id: "p99", titulo: "Vidrio templado" }] })),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    await within(await filaDelPedido()).findByRole("button", { name: /^Contanos cómo te fue/ });
    expect(screen.queryByText("Vidrio templado")).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Ver más" }));
    const otros = await screen.findByRole("region", { name: "Otros pedidos" });
    expect(within(otros).getByText("Vidrio templado")).toBeInTheDocument();
  });

  it("con el servidor anterior (404) la pestaña queda como estaba", async () => {
    const fetchMock = stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () => pagina([entregado]),
      [`GET ${RUTA}`]: () => json({ title: "Not Found" }, 404),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    const fila = await filaDelPedido();
    await waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(2));
    expect(within(fila).getAllByRole("button")).toHaveLength(1);
    expect(screen.queryByText("Compras en el local")).not.toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });
});

describe("PestanaCompras: el iPhone dejó de estar apartado", () => {
  const equipo = (situacion?: CelularDePedidoDto["situacion"]): CelularDePedidoDto => ({
    celularId: "i1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color: "Azul",
    tieneFoto: false,
    precio: 850000,
    situacion,
  });
  const con = (situacion: CelularDePedidoDto["situacion"], cambios: Partial<PedidoDto>) =>
    pedido({ items: [], formaDePago: "transferencia", celulares: [equipo(situacion)], ...cambios });
  const aviso = (titulo: string) => screen.getByText(titulo).closest<HTMLElement>(".cj-destino")!;
  const EN_VENTA = "El iPhone dejó de estar apartado";
  const NO_ESTA = "Ese iPhone ya no está disponible";

  it("sin revisar: dice que demoran y ofrece un solo WhatsApp", async () => {
    await abrir(con("en_venta", { estadoDePago: "informado", comprobantes: [comprobanteDeEjemplo()] }));
    expect(aviso(EN_VENTA)).toHaveTextContent("Estamos demorando en revisar tu comprobante. Escribinos por WhatsApp y lo resolvemos.");
    expect(screen.getAllByRole("link", { name: /WhatsApp/ })).toHaveLength(1);
    expect(screen.getByRole("list", { name: "Comprobantes" })).toBeInTheDocument();
  });

  it("pagado y ya no está: el local lo contacta por otro equipo o la devolución, y no coordina la entrega", async () => {
    await abrir(con("no_disponible", { estadoDePago: "pagado", medioDePago: "transferencia" }));
    expect(aviso(NO_ESTA)).toHaveTextContent("te vamos a escribir para ofrecerte otro equipo o devolverte la plata");
    expect(screen.queryByText("Tu pago está confirmado")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Coordinar la entrega/ })).not.toBeInTheDocument();
  });

  it("rechazado y ya no está: no le pide otra transferencia ni le muestra un plazo", async () => {
    await abrir(con("no_disponible", { estadoDePago: "rechazado", venceEn: "2100-01-01T00:00:00Z" }));
    expect(aviso(NO_ESTA)).toHaveTextContent("No hagas otra transferencia por este pedido.");
    expect(screen.queryByText("Reserva hasta")).not.toBeInTheDocument();
    expect(screen.queryByText(/coordinar el pago/)).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Comprobante de la transferencia")).not.toBeInTheDocument();
  });

  it("la fila de la lista también lo dice", async () => {
    stubServidor({
      "GET /api/v1/mi-cuenta/pedidos?page=1": () =>
        pagina([
          resumen({ estadoDePago: "informado", celulares: [equipo("en_venta")] }),
          resumen({ id: "p9", numero: "PED-000009", estadoDePago: "pagado", celulares: [equipo("no_disponible")] }),
          resumen({ id: "p8", numero: "PED-000008", estadoDePago: "pagado", celulares: [equipo()] }),
        ]),
    });
    render(<PestanaCompras obtenerToken={obtenerToken} />);
    expect(await screen.findByRole("button", { name: /PED-000012/ })).toHaveTextContent(EN_VENTA);
    expect(screen.getByRole("button", { name: /PED-000009/ })).toHaveTextContent(NO_ESTA);
    expect(screen.getByRole("button", { name: /PED-000008/ })).not.toHaveTextContent(/apartado|disponible/);
  });
});
