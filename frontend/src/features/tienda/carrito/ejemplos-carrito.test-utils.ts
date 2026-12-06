import { vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import type { CarritoDto, ItemCarritoDto, PedidoDto } from "./api";

export const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
export const problema = (status: number, codigo: string, extra: Record<string, unknown> = {}) =>
  json({ status, codigo, title: "Error de negocio", ...extra }, status);

export function itemDeEjemplo(cambios: Partial<ItemCarritoDto> = {}): ItemCarritoDto {
  const precio = cambios.precio ?? 25000;
  const cantidad = cambios.cantidad ?? 2;
  return {
    varianteId: "v2",
    productoId: "a1",
    productoNombre: "Funda de silicona MagSafe",
    varianteNombre: "iPhone 15 · Lila",
    fotoId: "f1",
    precio,
    cantidad,
    subtotal: precio * cantidad,
    cantidadMaxima: 10,
    problema: null,
    ...cambios,
  };
}

/** Carrito con total calculado como el backend: sin los ítems sin stock o que ya no se venden. */
export function carritoDe(items: ItemCarritoDto[]): CarritoDto {
  return {
    items,
    total: items
      .filter((i) => i.problema !== "sin_stock" && i.problema !== "no_disponible")
      .reduce((suma, i) => suma + i.subtotal, 0),
    hayProblemas: items.some((i) => i.problema !== null),
  };
}

export function pedidoDeEjemplo(cambios: Partial<PedidoDto> = {}): PedidoDto {
  return {
    id: "p12",
    numero: "PED-000012",
    estado: "pendiente",
    entrega: "retiro",
    total: 50000,
    cantidadDeUnidades: 2,
    creadoEn: "2026-12-05T15:00:00Z",
    venceEn: "2026-12-07T15:00:00Z",
    direccion: null,
    nota: null,
    items: [],
    preparadoEn: null,
    entregadoEn: null,
    canceladoEn: null,
    canceladoPor: null,
    motivoCancelacion: null,
    ...cambios,
  };
}

export type Manejador = (init?: RequestInit) => Response | Promise<Response>;

/** fetch falso por método y ruta ("POST /api/v1/mi-cuenta/pedidos"); lo no previsto responde 500. */
export function stubServidor(rutas: Record<string, Manejador>) {
  const fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const clave = `${init?.method ?? "GET"} ${url.replace(API_BASE_URL, "")}`;
    const manejador = rutas[clave];
    return manejador ? manejador(init) : json({ title: "sin stub" }, 500);
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

export function llamadasA(fetchMock: ReturnType<typeof stubServidor>, metodo: string, ruta: string) {
  return fetchMock.mock.calls.filter(
    ([url, init]) => (init?.method ?? "GET") === metodo && url === `${API_BASE_URL}${ruta}`,
  );
}

export const cuerpoDe = (llamada: unknown[]) => JSON.parse(String((llamada[1] as RequestInit | undefined)?.body));
