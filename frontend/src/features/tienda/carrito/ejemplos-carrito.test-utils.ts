import { vi } from "vitest";
import { API_BASE_URL } from "@/lib/api/config";
import type {
  CarritoDto,
  CelularDeCarritoDto,
  ComprobanteDto,
  DatosParaTransferirDto,
  ItemCarritoDto,
  PedidoDto,
} from "./api";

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

export function celularDeEjemplo(cambios: Partial<CelularDeCarritoDto> = {}): CelularDeCarritoDto {
  return {
    celularId: "c1",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color: "Azul",
    fotoId: "fc1",
    precio: 850000,
    problema: null,
    ...cambios,
  };
}

/** Carrito con total calculado como el backend: sin lo que no tiene stock o ya no se vende. */
export function carritoDe(items: ItemCarritoDto[], celulares: CelularDeCarritoDto[] = []): CarritoDto {
  return {
    items,
    total:
      items
        .filter((i) => i.problema !== "sin_stock" && i.problema !== "no_disponible")
        .reduce((suma, i) => suma + i.subtotal, 0) +
      celulares.filter((c) => c.problema === null).reduce((suma, c) => suma + c.precio, 0),
    hayProblemas: items.some((i) => i.problema !== null) || celulares.some((c) => c.problema !== null),
    celulares,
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
    venceEn: "2026-12-06T03:00:00Z",
    direccion: null,
    nota: null,
    items: [],
    preparadoEn: null,
    entregadoEn: null,
    canceladoEn: null,
    canceladoPor: null,
    motivoCancelacion: null,
    formaDePago: "whatsapp",
    estadoDePago: "sin_pagar",
    medioDePago: null,
    pagadoEn: null,
    devueltoEn: null,
    comprobantes: [],
    datosParaTransferir: null,
    celulares: [],
    ...cambios,
  };
}

/** Datos inventados (el CBU solo cumple los dígitos verificadores). */
export const datosDeEjemplo: DatosParaTransferirDto = {
  alias: "tienda.de.prueba",
  cbu: "2850590940090418135201",
  titular: "Local de Prueba SRL",
  banco: "Banco de Prueba",
  cuit: "20123456786",
};

export function comprobanteDeEjemplo(cambios: Partial<ComprobanteDto> = {}): ComprobanteDto {
  return {
    id: "c1",
    tipoContenido: "image/png",
    subidoEn: "2026-12-05T16:00:00Z",
    estado: "pendiente",
    motivoRechazo: null,
    revisadoEn: null,
    ...cambios,
  };
}

/** Pedido por transferencia, sin pagar y con los datos del local. */
export function pedidoPorTransferencia(cambios: Partial<PedidoDto> = {}): PedidoDto {
  return pedidoDeEjemplo({ formaDePago: "transferencia", datosParaTransferir: datosDeEjemplo, ...cambios });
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
