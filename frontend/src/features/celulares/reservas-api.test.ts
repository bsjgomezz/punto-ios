import { afterEach, describe, expect, it, vi } from "vitest";
import { nombreDePermiso } from "@/features/auth/permisos";
import { ApiError } from "@/lib/api/client";
import {
  calcularSaldo,
  deCampoFechaHora,
  errorDeReserva,
  listarReservas,
  listarVentas,
  nombreDeDestinoSena,
  nombreDeEstadoReserva,
  paraCampoFechaHora,
  senaSugerida,
  textoDeVencimientoDeReserva,
  vencimientoMaximo,
} from "./reservas-api";

const HORA = 3_600_000;

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("cuentas de seña y saldo", () => {
  it("la seña sugerida es el porcentaje del precio, al centavo", () => {
    expect(senaSugerida(900000, 20)).toBe(180000);
    expect(senaSugerida(999999.99, 15)).toBe(150000);
    expect(senaSugerida(1234.5, 33)).toBe(407.39);
    expect(senaSugerida(500000, 0)).toBe(0);
    expect(senaSugerida(500000, 100)).toBe(500000);
  });

  it("el saldo es el precio final menos la seña, sin errores de coma flotante", () => {
    expect(calcularSaldo(900000, 180000)).toBe(720000);
    expect(calcularSaldo(0.3, 0.1)).toBe(0.2);
    expect(calcularSaldo(880000.5, 180000)).toBe(700000.5);
    expect(calcularSaldo(180000, 180000)).toBe(0);
    expect(calcularSaldo(150000, 180000)).toBe(-30000);
    expect(calcularSaldo(850000, 0)).toBe(850000);
  });
});

describe("vencimientos", () => {
  it('"vence en X h", "vence en menos de 1 h" o "vencida"', () => {
    const ahora = Date.parse("2026-12-06T12:00:00Z");
    expect(textoDeVencimientoDeReserva("2026-12-09T12:00:00Z", ahora)).toBe("vence en 72 h");
    expect(textoDeVencimientoDeReserva("2026-12-06T17:59:00Z", ahora)).toBe("vence en 5 h");
    expect(textoDeVencimientoDeReserva("2026-12-06T12:30:00Z", ahora)).toBe("vence en menos de 1 h");
    expect(textoDeVencimientoDeReserva("2026-12-06T11:00:00Z", ahora)).toBe("vencida");
    expect(textoDeVencimientoDeReserva("no es fecha", ahora)).toBeNull();
  });

  it("el campo de fecha y hora va y vuelve en la hora local", () => {
    const fecha = new Date(2026, 11, 9, 8, 5);
    expect(paraCampoFechaHora(fecha)).toBe("2026-12-09T08:05");
    expect(deCampoFechaHora("2026-12-09T08:05")?.getTime()).toBe(fecha.getTime());
    expect(deCampoFechaHora("")).toBeNull();
    expect(deCampoFechaHora("9/12/2026")).toBeNull();
  });

  it("una reserva puede vencer hasta 30 días después de creada", () => {
    expect(vencimientoMaximo(0)).toBe(30 * 24 * HORA);
  });
});

describe("errores de reserva y venta", () => {
  const problema = (codigo: string, status = 409) => new ApiError(status, { title: "Título del backend", codigo });

  it.each([
    ["celular_no_disponible", "El celular ya no está disponible: se reservó, se vendió o venció su reserva mientras tanto. Actualizamos la ficha.", true],
    ["sin_precio", 'El celular no tiene precio de venta: tocá "Editar datos" y cargalo antes de reservarlo o venderlo.', false],
    ["sena_invalida", "La seña tiene que ser mayor a cero y no puede superar el precio del celular.", false],
    ["vencimiento_invalido", "El vencimiento tiene que ser posterior a ahora y dentro de los 30 días desde que se hizo la reserva.", false],
    ["reserva_inexistente", "La reserva ya no existe. Actualizamos la ficha.", true],
    ["reserva_no_activa", "La reserva ya no está activa: venció, se canceló o se vendió el celular. Actualizamos la ficha.", true],
    ["sena_ya_decidida", "Ya se había marcado qué pasó con esa seña. Actualizamos la ficha.", true],
    ["ficha_anulada", "La ficha de ese cliente está anulada por duplicada: buscá y elegí la ficha vigente.", false],
    ["precio_menor_que_sena", "El precio final no puede ser menor que la seña ya cobrada.", false],
    ["metodo_pago_requerido", "Elegí el método de pago.", false],
    ["garantia_invalida", "Elegí una garantía de la lista.", false],
    [
      "reservado_por_pedido",
      "Un cliente lo compró desde la tienda: está reservado por un pedido. Actualizamos la ficha.",
      true,
    ],
    ["usar_reserva", 'Para reservar el celular usá "Reservar" en la sección Reserva y venta.', false],
    ["usar_venta", 'Para vender el celular usá "Vender" en la sección Reserva y venta.', false],
  ])("%s tiene su mensaje", (codigo, mensaje, recargar) => {
    expect(errorDeReserva(problema(codigo), "Por defecto")).toEqual({ mensaje, recargar, codigo });
  });

  it("403 dice que el rol no permite reservar ni vender", () => {
    expect(errorDeReserva(new ApiError(403), "x").mensaje).toBe("Tu rol no permite reservar ni vender celulares.");
  });

  it("un código desconocido usa el título del backend y, sin él, el mensaje por defecto", () => {
    expect(errorDeReserva(problema("otro"), "Por defecto").mensaje).toBe("Título del backend");
    expect(errorDeReserva(new ApiError(500), "Por defecto").mensaje).toBe("Por defecto");
    expect(errorDeReserva(new Error("red"), "Por defecto")).toEqual({ mensaje: "Por defecto", recargar: false });
  });
});

describe("nombres", () => {
  it("estados de reserva, destinos de seña y el permiso nuevo", () => {
    expect(nombreDeEstadoReserva("convertida")).toBe("Vendida");
    expect(nombreDeDestinoSena("por_decidir")).toBe("Por decidir");
    expect(nombreDeDestinoSena("aplicada")).toBe("Aplicada a la venta");
    expect(nombreDePermiso("celulares.vender")).toBe("Reservar y vender celulares (cobrar seña y saldo)");
  });
});

describe("listados", () => {
  it("piden reservas por estado y ventas por fecha", async () => {
    const fetchMock = vi.fn(() =>
      Promise.resolve(new Response(JSON.stringify({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }))),
    );
    vi.stubGlobal("fetch", fetchMock);

    await listarReservas("t", { estado: "por_decidir", page: 2 });
    await listarVentas("t", { desde: "2026-12-01", hasta: "", page: 1 });

    const urls = fetchMock.mock.calls.map((c) => String((c as unknown[])[0]));
    expect(urls[0]).toMatch(/\/api\/v1\/celulares\/reservas\?estado=por_decidir&page=2$/);
    expect(urls[1]).toMatch(/\/api\/v1\/celulares\/ventas\?desde=2026-12-01&page=1$/);
  });
});
