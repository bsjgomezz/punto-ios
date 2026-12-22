import { afterEach, describe, expect, it, vi } from "vitest";
import { comprobanteDeEjemplo, pedidoDeEjemplo, pedidoPorTransferencia } from "./ejemplos-carrito.test-utils";
import {
  copiarTexto,
  fechaHoraDeArgentina,
  horasDeReserva,
  montoParaCopiar,
  motivoDelRechazo,
  necesitaWhatsApp,
  reservaVencida,
  TAMANO_MAXIMO_COMPROBANTE,
  textoDeHoras,
  textoDelPlazoDePago,
  validarComprobante,
} from "./pago";

const portapapeles = (valor: unknown) =>
  Object.defineProperty(navigator, "clipboard", { value: valor, configurable: true });

afterEach(() => portapapeles(undefined));

describe("plazo y monto", () => {
  it("escribe la fecha y la hora de Argentina, no las del equipo", () => {
    expect(fechaHoraDeArgentina("2026-12-20T18:30:00Z")).toBe("20 de dic de 2026, 15:30");
    expect(fechaHoraDeArgentina("2026-12-21T02:05:00Z")).toBe("20 de dic de 2026, 23:05");
  });

  it("explica hasta cuándo hay tiempo y qué pasa después", () => {
    expect(textoDelPlazoDePago("2026-12-20T18:30:00Z")).toBe(
      "Subí el comprobante antes del 20 de dic de 2026, 15:30, si no el pedido se cancela y los productos se liberan.",
    );
  });

  it("copia el monto como lo pide un banco: sin puntos y con coma si hay centavos", () => {
    expect(montoParaCopiar(25000)).toBe("25000");
    expect(montoParaCopiar(25000.5)).toBe("25000,50");
    expect(montoParaCopiar(1234567.89)).toBe("1234567,89");
  });

  it("las horas de reserva salen de las fechas del pedido", () => {
    expect(horasDeReserva({ creadoEn: "2026-12-20T03:00:00Z", venceEn: "2026-12-20T15:00:00Z" })).toBe(12);
    expect(horasDeReserva({ creadoEn: "2026-12-05T15:00:00Z", venceEn: "2026-12-07T15:00:20Z" })).toBe(48);
    expect(textoDeHoras(1)).toBe("1 hora");
    expect(textoDeHoras(12)).toBe("12 horas");
  });
});

describe("copiarTexto", () => {
  it("devuelve si se pudo copiar, sin romper cuando el navegador no deja", async () => {
    portapapeles(undefined);
    expect(await copiarTexto("x")).toBe(false);

    portapapeles({ writeText: vi.fn(() => Promise.reject(new DOMException("no", "NotAllowedError"))) });
    expect(await copiarTexto("x")).toBe(false);

    const writeText = vi.fn(() => Promise.resolve());
    portapapeles({ writeText });
    expect(await copiarTexto("2850590940090418135201")).toBe(true);
    expect(writeText).toHaveBeenCalledWith("2850590940090418135201");
  });
});

describe("validarComprobante", () => {
  const FORMATO = "El comprobante tiene que ser una imagen (JPG, PNG o WebP) o un PDF.";
  const archivo = (nombre: string, type: string, size = 1000) => {
    const f = new File(["x"], nombre, { type });
    Object.defineProperty(f, "size", { value: size });
    return f;
  };

  it("acepta imágenes y PDF de hasta 10 MB", () => {
    expect(validarComprobante(archivo("a.jpg", "image/jpeg"))).toBeNull();
    expect(validarComprobante(archivo("a.png", "image/png"))).toBeNull();
    expect(validarComprobante(archivo("a.webp", "image/webp"))).toBeNull();
    expect(validarComprobante(archivo("a.pdf", "application/pdf", TAMANO_MAXIMO_COMPROBANTE))).toBeNull();
    // Algunos navegadores no informan el tipo: vale la extensión.
    expect(validarComprobante(archivo("Comprobante.PDF", ""))).toBeNull();
  });

  it("rechaza otros formatos, un archivo vacío y uno de más de 10 MB", () => {
    expect(validarComprobante(archivo("a.heic", "image/heic"))).toBe(FORMATO);
    expect(validarComprobante(archivo("a.heic", ""))).toBe(FORMATO);
    expect(validarComprobante(archivo("a.pdf", "application/pdf", 0))).toBe(FORMATO);
    expect(validarComprobante(archivo("a.pdf", "application/pdf", TAMANO_MAXIMO_COMPROBANTE + 1))).toBe(
      "El comprobante puede pesar hasta 10 MB.",
    );
  });
});

describe("estado del pago", () => {
  const vence = Date.parse("2026-12-06T03:00:00Z");

  it("sabe si la reserva venció", () => {
    expect(reservaVencida(pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "vencimiento" }), 0)).toBe(true);
    // El plazo pasó, pero el pedido todavía no se canceló: el servidor ya no manda los datos.
    expect(reservaVencida(pedidoPorTransferencia({ datosParaTransferir: null }), vence)).toBe(true);
    expect(reservaVencida(pedidoPorTransferencia({ datosParaTransferir: null }), vence - 1)).toBe(false);
    // Con datos manda el servidor, aunque el reloj del teléfono esté adelantado.
    expect(reservaVencida(pedidoPorTransferencia(), vence + 1)).toBe(false);
    expect(reservaVencida(pedidoPorTransferencia({ estadoDePago: "informado", datosParaTransferir: null }), vence)).toBe(false);
    expect(reservaVencida(pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "local" }), vence)).toBe(false);
  });

  it("ofrece WhatsApp solo si falta pagar y no hay datos", () => {
    expect(necesitaWhatsApp(pedidoPorTransferencia({ datosParaTransferir: null }))).toBe(true);
    expect(necesitaWhatsApp(pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "vencimiento", datosParaTransferir: null }))).toBe(true);
    expect(necesitaWhatsApp(pedidoPorTransferencia())).toBe(false);
    expect(necesitaWhatsApp(pedidoPorTransferencia({ estadoDePago: "informado", datosParaTransferir: null }))).toBe(false);
    expect(necesitaWhatsApp(pedidoPorTransferencia({ estado: "cancelado", canceladoPor: "cliente", datosParaTransferir: null }))).toBe(false);
  });

  it("el motivo del rechazo es el del último comprobante rechazado, sin punto final", () => {
    expect(motivoDelRechazo(pedidoDeEjemplo())).toBeNull();
    expect(
      motivoDelRechazo(
        pedidoPorTransferencia({
          estadoDePago: "rechazado",
          comprobantes: [
            comprobanteDeEjemplo({ id: "c1", estado: "rechazado", motivoRechazo: "Está cortado" }),
            comprobanteDeEjemplo({ id: "c2", estado: "rechazado", motivoRechazo: " No se ve el monto. " }),
          ],
        }),
      ),
    ).toBe("No se ve el monto");
  });
});
