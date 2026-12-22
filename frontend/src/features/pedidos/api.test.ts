import { afterEach, describe, expect, it, vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import {
  FILTROS_DE_PAGO,
  confirmarPago,
  listarPedidos,
  metodoDeCobroSugerido,
  nombreDeEstadoPedido,
  obtenerComprobanteDePedido,
  rechazarComprobante,
  registrarDevolucion,
  registrarPago,
  textoDeVencimiento,
  transicionesDePedido,
} from "./api";

const AHORA = new Date("2026-12-06T12:00:00Z").getTime();
const en = (h: number) => new Date(AHORA + h * 3_600_000).toISOString();

describe("textoDeVencimiento", () => {
  it("redondea las horas hacia abajo", () => {
    expect(textoDeVencimiento(en(47.9), AHORA)).toBe("vence en 47 h");
    expect(textoDeVencimiento(en(1), AHORA)).toBe("vence en 1 h");
  });

  it("con menos de una hora lo aclara", () => {
    expect(textoDeVencimiento(en(0.5), AHORA)).toBe("vence en menos de 1 h");
  });

  it("vencido dice venció", () => {
    expect(textoDeVencimiento(en(0), AHORA)).toBe("venció");
    expect(textoDeVencimiento(en(-3), AHORA)).toBe("venció");
  });

  it("con una fecha inválida no dice nada", () => {
    expect(textoDeVencimiento("no-es-fecha", AHORA)).toBeNull();
  });
});

describe("transicionesDePedido", () => {
  it("sigue las reglas del backend", () => {
    expect(transicionesDePedido("pendiente")).toEqual(["preparado", "entregado", "cancelado"]);
    expect(transicionesDePedido("preparado")).toEqual(["entregado", "cancelado"]);
    expect(transicionesDePedido("entregado")).toEqual([]);
    expect(transicionesDePedido("cancelado")).toEqual([]);
  });
});

describe("nombreDeEstadoPedido", () => {
  it("traduce los estados y deja tal cual uno desconocido", () => {
    expect(nombreDeEstadoPedido("preparado")).toBe("Preparado");
    expect(nombreDeEstadoPedido("otro")).toBe("otro");
  });
});

describe("pagos", () => {
  function stubFetch() {
    const fetchMock = vi.fn((url: string, init?: RequestInit) => {
      void url;
      void init;
      return Promise.resolve(new Response("{}"));
    });
    vi.stubGlobal("fetch", fetchMock);
    return fetchMock;
  }

  /** Método, ruta y cuerpo del único pedido que se hizo. */
  function unica(fetchMock: ReturnType<typeof stubFetch>) {
    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0];
    const cuerpo: unknown = init?.body === undefined ? undefined : JSON.parse(String(init.body));
    return [init?.method ?? "GET", url.replace(API_BASE_URL, ""), cuerpo];
  }

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("listarPedidos manda pago solo si se eligió uno", async () => {
    const sinPago = stubFetch();
    await listarPedidos("t", { estado: "activos", pago: "", q: "", page: 1 });
    expect(unica(sinPago)).toEqual(["GET", "/api/v1/pedidos?estado=activos&page=1", undefined]);

    const conPago = stubFetch();
    await listarPedidos("t", { estado: "", pago: "informado", q: "", page: 2 });
    expect(unica(conPago)).toEqual(["GET", "/api/v1/pedidos?pago=informado&page=2", undefined]);
  });

  it("ofrece los filtros de pago en orden", () => {
    expect(FILTROS_DE_PAGO.map((f) => [f.valor, f.nombre])).toEqual([
      ["", "Todos"],
      ["informado", "Pagos para revisar"],
      ["sin_pagar", "Sin pagar"],
      ["pagado", "Pagados"],
      ["a_devolver", "A devolver"],
    ]);
  });

  it("confirmar y rechazar mandan el comprobante que se revisó", async () => {
    const confirmar = stubFetch();
    await confirmarPago("t", "o1", "c2");
    expect(unica(confirmar)).toEqual(["POST", "/api/v1/pedidos/o1/pago/confirmar", { comprobanteId: "c2" }]);

    const rechazar = stubFetch();
    await rechazarComprobante("t", "o1", "c2", "No se ve el monto");
    expect(unica(rechazar)).toEqual([
      "POST",
      "/api/v1/pedidos/o1/pago/rechazar",
      { comprobanteId: "c2", motivo: "No se ve el monto" },
    ]);
  });

  it("registra un pago a mano y una devolución", async () => {
    const pago = stubFetch();
    await registrarPago("t", "o1", "efectivo");
    expect(unica(pago)).toEqual(["POST", "/api/v1/pedidos/o1/pago/registrar", { medio: "efectivo" }]);

    const devolucion = stubFetch();
    await registrarDevolucion("t", "o1");
    expect(unica(devolucion)).toEqual(["POST", "/api/v1/pedidos/o1/pago/devolucion", {}]);
  });

  it("descarga un comprobante del pedido", async () => {
    const fetchMock = stubFetch();
    await obtenerComprobanteDePedido("t", "o1", "c2");
    expect(unica(fetchMock)).toEqual(["GET", "/api/v1/pedidos/o1/comprobantes/c2", undefined]);
  });

  it("sugiere el método del cobro según el medio del pago", () => {
    expect(metodoDeCobroSugerido("transferencia")).toBe("transferencia_bancaria");
    expect(metodoDeCobroSugerido("efectivo")).toBe("efectivo");
    expect(metodoDeCobroSugerido("otro")).toBe("");
    expect(metodoDeCobroSugerido(null)).toBe("");
  });
});
