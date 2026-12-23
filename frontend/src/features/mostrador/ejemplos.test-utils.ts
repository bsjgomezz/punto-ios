import { formatearMonto } from "@/features/reparaciones/api";
import type { CelularDeVenta, CelularParaVender, VarianteParaVender, VentaDeMostrador } from "./api";

/** Datos de ejemplo de las pruebas de Vender. */

export const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });

/** Monto como lo normaliza Testing Library: el espacio duro de Intl queda como espacio común. */
export const pesos = (monto: number) => formatearMonto(monto).replace(/\s/g, " ");

export const funda: VarianteParaVender = {
  varianteId: "v1",
  productoId: "p1",
  productoNombre: "Funda MagSafe",
  varianteNombre: "Negra",
  sku: "ACC-000001",
  tipoProducto: "funda",
  precio: 10000,
  disponible: 2,
  portadaFotoId: null,
};

export const cable: VarianteParaVender = {
  ...funda,
  varianteId: "v2",
  productoId: "p2",
  productoNombre: "Cable USB-C",
  varianteNombre: "1 m",
  sku: "ACC-000002",
  tipoProducto: "cable",
  precio: 8000,
  disponible: 0,
};

export const iphone: CelularParaVender = {
  celularId: "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c13",
  nombre: "iPhone 13",
  almacenamiento: "128 GB",
  color: "Azul",
  estadoFisico: "excelente",
  saludBateria: 91,
  precio: 900000,
  portadaFotoId: null,
};

export const iphone12: CelularParaVender = {
  ...iphone,
  celularId: "0b6f6a52-6f0e-4c57-9d6c-2f1a3f0b7c12",
  nombre: "iPhone 12",
  almacenamiento: "64 GB",
  color: null,
  estadoFisico: "bueno",
  saludBateria: null,
  precio: 600000,
};

export const celularDeVenta: CelularDeVenta = {
  celularId: iphone.celularId,
  nombre: "iPhone 13 128 GB",
  precio: 900000,
  garantia: "30_dias",
  garantiaVenceEn: "2027-01-21T15:30:00Z",
};

export const venta = (cambios: Partial<VentaDeMostrador> = {}): VentaDeMostrador => ({
  id: "venta1",
  numero: "V-000045",
  estado: "registrada",
  items: [
    {
      varianteId: "v1",
      productoId: "p1",
      productoNombre: "Funda MagSafe",
      varianteNombre: "Negra",
      sku: "ACC-000001",
      tipoProducto: "funda",
      cantidad: 2,
      precioLista: 10000,
      precioUnitario: 10000,
      subtotal: 20000,
    },
  ],
  unidades: 2,
  total: 20000,
  tieneDescuento: false,
  metodoPago: "efectivo",
  clienteId: null,
  cliente: null,
  nota: null,
  usuario: "Ana",
  registradaEn: "2026-12-22T15:30:00Z",
  anuladaEn: null,
  anuladaPor: null,
  motivoAnulacion: null,
  ...cambios,
});

/** Como el servidor: el resumen es de todo el día y las ventas, las de esa página. */
export const listado = (ventas: VentaDeMostrador[], page = 1) => {
  const registradas = ventas.filter((v) => v.estado === "registrada");
  const total = registradas.reduce((suma, v) => suma + v.total, 0);
  return {
    ventas: {
      items: ventas.slice((page - 1) * 50, page * 50),
      page,
      pageSize: 50,
      totalCount: ventas.length,
      totalPages: Math.max(1, Math.ceil(ventas.length / 50)),
    },
    resumen: {
      ventas: registradas.length,
      total,
      anuladas: ventas.length - registradas.length,
      porMetodo: registradas.length ? [{ metodo: "efectivo", nombre: "Efectivo", ventas: registradas.length, total }] : [],
    },
  };
};
