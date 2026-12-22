import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { useState } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ConexionContext } from "@/features/pwa/use-conexion";
import { MOTIVO_SIN_CONEXION } from "@/features/pwa/use-puede-guardar";
import type { PedidoDto } from "./api";
import {
  comprobanteDeEjemplo,
  json,
  llamadasA,
  pedidoPorTransferencia,
  problema,
  stubServidor,
} from "./ejemplos-carrito.test-utils";
import { TAMANO_MAXIMO_COMPROBANTE } from "./pago";
import { PagoPorTransferencia } from "./pago-por-transferencia";

const RUTA_PEDIDO = "/api/v1/mi-cuenta/pedidos/p12";
const RUTA_COMPROBANTE = `${RUTA_PEDIDO}/comprobante`;
const NO_SE_PUDO_COPIAR = "No se pudo copiar: mantené apretado el texto para copiarlo.";
const RECIBIMOS = "Recibimos tu comprobante. Lo revisamos y te confirmamos el pago.";

const plano = (texto: string | null | undefined) => (texto ?? "").replace(/\s/g, " ");
const obtenerToken = () => Promise.resolve("token-ana");
const portapapeles = (valor: unknown) =>
  Object.defineProperty(navigator, "clipboard", { value: valor, configurable: true });

const informado = () =>
  pedidoPorTransferencia({ estadoDePago: "informado", datosParaTransferir: null, comprobantes: [comprobanteDeEjemplo()] });

/** Como la usa una página: guarda el pedido que le devuelve la pantalla. */
function Pagina({ inicial, onPedido }: { inicial: PedidoDto; onPedido: (pedido: PedidoDto) => void }) {
  const [pedido, setPedido] = useState(inicial);
  return (
    <PagoPorTransferencia
      pedido={pedido}
      obtenerToken={obtenerToken}
      onPedido={(nuevo) => {
        onPedido(nuevo);
        setPedido(nuevo);
      }}
    />
  );
}

function renderPago(inicial: PedidoDto = pedidoPorTransferencia()) {
  const onPedido = vi.fn();
  return { ...render(<Pagina inicial={inicial} onPedido={onPedido} />), onPedido };
}

const imagen = (nombre = "comprobante.png", type = "image/png") => new File(["img"], nombre, { type });
const campo = () => screen.getByLabelText("Comprobante de la transferencia");
const elegir = (archivo: File) => fireEvent.change(campo(), { target: { files: [archivo] } });
const botonSubir = () => screen.getByRole("button", { name: "Subir comprobante" });
const volverALaPestana = () => fireEvent(document, new Event("visibilitychange"));

beforeEach(() => {
  vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "5493498522613");
});

afterEach(() => {
  cleanup();
  portapapeles(undefined);
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
});

describe("PagoPorTransferencia: datos para transferir", () => {
  it("se lee en orden: monto exacto, alias, CBU, titular, plazo y comprobante", () => {
    renderPago(pedidoPorTransferencia({ total: 50000.5 }));

    const seccion = screen.getByRole("region", { name: "Pagá por transferencia" });
    const texto = plano(seccion.textContent);
    expect(texto).toContain("Transferí exactamente $ 50.000,50 a esta cuenta:");
    expect(within(seccion).getAllByRole("term").map((t) => t.textContent)).toEqual([
      "Monto",
      "Alias",
      "CBU",
      "Titular",
      "Banco",
      "CUIT",
    ]);
    expect(screen.getByText("tienda.de.prueba")).toBeInTheDocument();
    expect(screen.getByText("2850590940090418135201")).toBeInTheDocument();
    expect(screen.getByText("Local de Prueba SRL")).toBeInTheDocument();
    expect(
      screen.getByText(
        "Subí el comprobante antes del 6 de dic de 2026, 00:00, si no el pedido se cancela y los productos se liberan.",
      ),
    ).toBeInTheDocument();

    const posiciones = ["Transferí exactamente", "Alias", "CBU", "Titular", "Subí el comprobante antes de", "Comprobante de la transferencia"];
    const orden = posiciones.map((parte) => texto.indexOf(parte));
    expect(orden).not.toContain(-1);
    expect(orden).toEqual([...orden].sort((a, b) => a - b));
  });

  it("sin CUIT no muestra la fila, y un pedido ya preparado no tiene plazo", () => {
    const datos = pedidoPorTransferencia().datosParaTransferir!;
    renderPago(pedidoPorTransferencia({ estado: "preparado", datosParaTransferir: { ...datos, cuit: null } }));

    expect(screen.queryByText("CUIT")).not.toBeInTheDocument();
    expect(screen.queryByText(/^Subí el comprobante antes de/)).not.toBeInTheDocument();
    expect(botonSubir()).toBeInTheDocument();
  });

  it('copia el CBU y avisa "Copiado"', async () => {
    vi.useFakeTimers();
    const writeText = vi.fn(() => Promise.resolve());
    portapapeles({ writeText });
    renderPago();

    await act(async () => fireEvent.click(screen.getByRole("button", { name: "Copiar CBU" })));

    expect(writeText).toHaveBeenCalledWith("2850590940090418135201");
    expect(screen.getByText("Copiado")).toBeInTheDocument();
    expect(screen.getByRole("status")).toHaveTextContent("CBU copiado");

    act(() => vi.advanceTimersByTime(2000));
    expect(screen.queryByText("Copiado")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Copiar CBU" })).toHaveTextContent("Copiar");
  });

  it("copia el monto sin puntos, el alias y el titular", async () => {
    const writeText = vi.fn(() => Promise.resolve());
    portapapeles({ writeText });
    renderPago(pedidoPorTransferencia({ total: 25000.5 }));

    for (const nombre of ["Copiar monto", "Copiar alias", "Copiar titular"]) {
      fireEvent.click(screen.getByRole("button", { name: nombre }));
      await screen.findByText("Copiado");
    }
    expect(writeText.mock.calls).toEqual([["25000,50"], ["tienda.de.prueba"], ["Local de Prueba SRL"]]);
  });

  it(`sin clipboard muestra "${NO_SE_PUDO_COPIAR}"`, async () => {
    portapapeles(undefined);
    renderPago();

    fireEvent.click(screen.getByRole("button", { name: "Copiar CBU" }));

    expect(await screen.findByText(NO_SE_PUDO_COPIAR)).toBeInTheDocument();
    expect(screen.queryByText("Copiado")).not.toBeInTheDocument();
  });
});

describe("PagoPorTransferencia: subir el comprobante", () => {
  it("sube el comprobante una sola vez aunque se toque dos veces", async () => {
    let responder: (respuesta: Response) => void = () => undefined;
    const fetchMock = stubServidor({
      [`POST ${RUTA_COMPROBANTE}`]: () => new Promise<Response>((resolver) => (responder = resolver)),
    });
    const { onPedido } = renderPago();
    expect(botonSubir()).toBeDisabled();

    elegir(imagen());
    expect(screen.getByText("comprobante.png")).toBeInTheDocument();
    const boton = botonSubir();
    fireEvent.click(boton);
    fireEvent.click(boton);

    expect(await screen.findByRole("button", { name: "Subiendo…" })).toBeDisabled();
    await waitFor(() => expect(llamadasA(fetchMock, "POST", RUTA_COMPROBANTE)).toHaveLength(1));
    await act(async () => responder(json(informado())));

    expect(await screen.findByText(RECIBIMOS)).toBeInTheDocument();
    expect(llamadasA(fetchMock, "POST", RUTA_COMPROBANTE)).toHaveLength(1);
    const init = llamadasA(fetchMock, "POST", RUTA_COMPROBANTE)[0][1] as RequestInit;
    expect(init.headers).toMatchObject({ Authorization: "Bearer token-ana" });
    expect(((init.body as FormData).get("archivo") as File).name).toBe("comprobante.png");
    expect(onPedido).toHaveBeenCalledWith(expect.objectContaining({ estadoDePago: "informado" }));

    // Ya no hay datos ni subida, y el foco queda en el título para que se anuncie el cambio.
    expect(screen.queryByText("2850590940090418135201")).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Comprobante de la transferencia")).not.toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Pago por transferencia" })).toHaveFocus();
  });

  it("una HEIC o un archivo de más de 10 MB no se suben", () => {
    const fetchMock = stubServidor({});
    renderPago();

    elegir(imagen("foto.heic", "image/heic"));
    expect(screen.getByRole("alert")).toHaveTextContent(
      "El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF.",
    );
    expect(campo()).toHaveAttribute("aria-invalid", "true");
    expect(botonSubir()).toBeDisabled();

    const pesado = imagen();
    Object.defineProperty(pesado, "size", { value: TAMANO_MAXIMO_COMPROBANTE + 1 });
    elegir(pesado);
    expect(screen.getByRole("alert")).toHaveTextContent("El comprobante puede pesar hasta 10 MB.");
    expect(botonSubir()).toBeDisabled();

    elegir(imagen("bien.pdf", "application/pdf"));
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
    expect(botonSubir()).toBeEnabled();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("si el servidor rechaza el archivo lo dice en el campo", async () => {
    const title = "El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF.";
    stubServidor({ [`POST ${RUTA_COMPROBANTE}`]: () => problema(400, "comprobante_invalido", { title }) });
    renderPago();

    elegir(imagen());
    fireEvent.click(botonSubir());

    expect(await screen.findByRole("alert")).toHaveTextContent(title);
    expect(campo()).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByText("2850590940090418135201")).toBeInTheDocument();
  });

  it("si falla la red lo explica, conserva el archivo y deja reintentar", async () => {
    const respuestas = [() => Promise.reject(new TypeError("Failed to fetch")), () => Promise.resolve(json(informado()))];
    stubServidor({ [`POST ${RUTA_COMPROBANTE}`]: () => respuestas.shift()!() });
    renderPago();

    elegir(imagen());
    fireEvent.click(botonSubir());
    expect(await screen.findByRole("alert")).toHaveTextContent(
      "No pudimos subir el comprobante. Verificá tu conexión e intentá de nuevo.",
    );
    expect(screen.getByText("comprobante.png")).toBeInTheDocument();

    fireEvent.click(botonSubir());
    expect(await screen.findByText(RECIBIMOS)).toBeInTheDocument();
  });

  it("un 429 dice cuánto esperar", async () => {
    stubServidor({
      [`POST ${RUTA_COMPROBANTE}`]: () => problema(429, "demasiadas_consultas", { reintentarEnSegundos: 60 }),
    });
    renderPago();

    elegir(imagen());
    fireEvent.click(botonSubir());
    expect(await screen.findByRole("alert")).toHaveTextContent("Probá de nuevo en 1 minuto.");
  });

  it("si el pago ya estaba informado, vuelve a leer el pedido y lo muestra", async () => {
    stubServidor({
      [`POST ${RUTA_COMPROBANTE}`]: () =>
        problema(409, "pago_no_admite_comprobante", { title: "Este pedido ya no admite comprobantes." }),
      [`GET ${RUTA_PEDIDO}`]: () => json(informado()),
    });
    renderPago();

    elegir(imagen());
    fireEvent.click(botonSubir());

    expect(await screen.findByText(RECIBIMOS)).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("demasiados_comprobantes muestra el mensaje y ofrece WhatsApp", async () => {
    const title = "Ya subiste 10 comprobantes para este pedido. Escribinos por WhatsApp.";
    stubServidor({
      [`POST ${RUTA_COMPROBANTE}`]: () => problema(409, "demasiados_comprobantes", { title }),
      [`GET ${RUTA_PEDIDO}`]: () => json(pedidoPorTransferencia({ datosParaTransferir: null, venceEn: "2100-01-01T00:00:00Z" })),
    });
    renderPago();

    elegir(imagen());
    fireEvent.click(botonSubir());

    expect(await screen.findByText("Escribinos por WhatsApp para coordinar el pago.")).toBeInTheDocument();
    expect(screen.getByRole("alert")).toHaveTextContent(title);
  });

  it('sin conexión "Subir comprobante" está desactivado y los datos siguen a la vista', () => {
    render(
      <ConexionContext.Provider value="sin-internet">
        <Pagina inicial={pedidoPorTransferencia()} onPedido={vi.fn()} />
      </ConexionContext.Provider>,
    );

    elegir(imagen());
    expect(botonSubir()).toBeDisabled();
    expect(botonSubir()).toHaveAttribute("title", MOTIVO_SIN_CONEXION);
    expect(screen.getByText("Sin conexión: cuando vuelva vas a poder subir el comprobante.")).toBeInTheDocument();
    expect(screen.getByText("2850590940090418135201")).toBeInTheDocument();
  });
});

describe("PagoPorTransferencia: estados", () => {
  it("con rechazado muestra el motivo y deja subir otro", () => {
    renderPago(
      pedidoPorTransferencia({
        estadoDePago: "rechazado",
        comprobantes: [comprobanteDeEjemplo({ estado: "rechazado", motivoRechazo: "No se ve el monto" })],
      }),
    );

    expect(screen.getByText("Rechazamos el comprobante anterior: No se ve el monto. Subí otro.")).toBeInTheDocument();
    elegir(imagen());
    expect(botonSubir()).toBeEnabled();
  });

  it("informado y pagado solo muestran cómo va el pago", () => {
    const { unmount } = renderPago(informado());
    expect(screen.getByText(RECIBIMOS)).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    unmount();

    renderPago(pedidoPorTransferencia({ estadoDePago: "pagado", datosParaTransferir: null }));
    expect(screen.getByText("Pago confirmado.")).toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  it("sin datos del local ofrece WhatsApp", () => {
    renderPago(pedidoPorTransferencia({ datosParaTransferir: null, venceEn: "2100-01-01T00:00:00Z" }));

    expect(screen.getByText("Escribinos por WhatsApp para coordinar el pago.")).toBeInTheDocument();
    const whatsapp = screen.getByRole("link", { name: "Escribinos por WhatsApp por el pago del pedido PED-000012" });
    expect(new URL(whatsapp.getAttribute("href")!).searchParams.get("text")).toBe(
      "Hola, te escribo por el pago del pedido PED-000012.",
    );
    expect(screen.queryByLabelText("Comprobante de la transferencia")).not.toBeInTheDocument();
  });

  it("vencido avisa que no transfiera de nuevo y ofrece WhatsApp y la tienda", () => {
    renderPago(pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "vencimiento", datosParaTransferir: null }));

    expect(screen.getByRole("heading", { name: "La reserva venció" })).toBeInTheDocument();
    expect(screen.getByText("La reserva de este pedido venció. Hacé el pedido de nuevo.")).toBeInTheDocument();
    expect(
      screen.getByText("Si ya hiciste la transferencia, no la repitas: escribinos por WhatsApp."),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /^Escribinos por WhatsApp/ })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Ver accesorios" })).toHaveAttribute("href", "/tienda");
  });

  it("si vence justo al subir, deja de mostrar la cuenta aunque no pueda volver a leer el pedido", async () => {
    stubServidor({ [`POST ${RUTA_COMPROBANTE}`]: () => problema(409, "pedido_vencido") });
    renderPago();

    elegir(imagen());
    fireEvent.click(botonSubir());

    expect(await screen.findByRole("heading", { name: "La reserva venció" })).toBeInTheDocument();
    expect(screen.queryByText("2850590940090418135201")).not.toBeInTheDocument();
  });

  it("un pedido cancelado pide no transferir, y uno a devolver explica la devolución", () => {
    const { unmount } = renderPago(
      pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "local", datosParaTransferir: null }),
    );
    expect(screen.getByText("Este pedido está cancelado: no hagas la transferencia.")).toBeInTheDocument();
    unmount();

    renderPago(
      pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "local", estadoDePago: "a_devolver", datosParaTransferir: null }),
    );
    expect(
      screen.getByText("Cancelamos el pedido: te devolvemos lo que pagaste por transferencia."),
    ).toBeInTheDocument();
  });
});

describe("PagoPorTransferencia: volver de la app del banco", () => {
  it("vuelve a leer el pedido sin perder el archivo elegido", async () => {
    const fetchMock = stubServidor({ [`GET ${RUTA_PEDIDO}`]: () => json(pedidoPorTransferencia()) });
    const { onPedido } = renderPago();
    elegir(imagen());

    volverALaPestana();

    await waitFor(() => expect(onPedido).toHaveBeenCalledTimes(1));
    expect(llamadasA(fetchMock, "GET", RUTA_PEDIDO)).toHaveLength(1);
    expect(screen.getByText("comprobante.png")).toBeInTheDocument();
    expect(screen.getByText("2850590940090418135201")).toBeInTheDocument();
  });

  it("si no puede leerlo deja la pantalla como estaba", async () => {
    const fetchMock = stubServidor({});
    const { onPedido } = renderPago();

    volverALaPestana();

    await waitFor(() => expect(llamadasA(fetchMock, "GET", RUTA_PEDIDO)).toHaveLength(1));
    await act(async () => undefined);
    expect(onPedido).not.toHaveBeenCalled();
    expect(screen.getByText("2850590940090418135201")).toBeInTheDocument();
  });

  it("una lectura vieja no pisa el comprobante recién subido", async () => {
    let responderLectura: (respuesta: Response) => void = () => undefined;
    const fetchMock = stubServidor({
      [`GET ${RUTA_PEDIDO}`]: () => new Promise<Response>((resolver) => (responderLectura = resolver)),
      [`POST ${RUTA_COMPROBANTE}`]: () => json(informado()),
    });
    renderPago();
    elegir(imagen());
    volverALaPestana();
    await waitFor(() => expect(llamadasA(fetchMock, "GET", RUTA_PEDIDO)).toHaveLength(1));

    fireEvent.click(botonSubir());
    expect(await screen.findByText(RECIBIMOS)).toBeInTheDocument();
    await act(async () => responderLectura(json(pedidoPorTransferencia())));

    expect(screen.getByText(RECIBIMOS)).toBeInTheDocument();
  });
});
