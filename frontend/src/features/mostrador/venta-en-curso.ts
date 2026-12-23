import { parsearMonto } from "@/features/accesorios/monto";
import { montoEnRango } from "@/features/celulares/api";
import type { ClienteDeReserva } from "@/features/celulares/reservas-api";
import { formatearMonto } from "@/features/reparaciones/api";
import {
  LIMITES_VENTA,
  type CelularParaVender,
  type MetodoDePago,
  type NuevaVenta,
  type VarianteParaVender,
  type VentaDeMostrador,
} from "./api";

/** `precioTexto`: el precio por unidad escrito a mano; vacío = el de lista. */
export type LineaDeAccesorio = {
  tipo: "accesorio";
  /** Id de la variante. */
  id: string;
  nombre: string;
  detalle: string;
  precio: number;
  disponible: number;
  cantidad: number;
  precioTexto: string;
};

export type LineaDeCelular = {
  tipo: "celular";
  id: string;
  /** "iPhone 13 128 GB". */
  nombre: string;
  detalle: string | null;
  precio: number;
  precioTexto: string;
  /** Código de la garantía; vacío = falta elegirla. */
  garantia: string;
  /** El servidor avisó que ya no se puede vender. */
  noDisponible: boolean;
};

export type Linea = LineaDeAccesorio | LineaDeCelular;

/** Por qué no se pudo cobrar. `linea` y `campo` dicen dónde se arregla. */
export type Problema = {
  mensaje: string;
  linea?: string;
  campo?: "precio" | "garantia" | "metodo";
  /** No se sabe si la venta quedó registrada: hay que mirar las ventas de hoy antes de cobrar otra vez. */
  dudosa?: boolean;
};

export type VentaEnCurso = {
  lineas: Linea[];
  /** Solo se manda si la venta lleva un celular. */
  cliente: ClienteDeReserva | null;
  metodo: MetodoDePago | null;
  nota: string;
  /** Hay un cobro en camino. Va acá para que un segundo toque no cobre otra vez, ni saliendo y volviendo a entrar. */
  cobrando: boolean;
  error: Problema | null;
  /** La última venta cobrada, hasta que empieza otra. */
  comprobante: VentaDeMostrador | null;
};

// ---------- Agregar y quitar ----------

/** `sin_mas`: ya están todas las unidades (o el celular). `llena`: no entra otro renglón. */
export type Resultado = "agregado" | "sin_mas" | "llena";

type AlAgregar = { venta: VentaEnCurso; resultado: Resultado };

const sumar = (venta: VentaEnCurso, linea: Linea): AlAgregar =>
  venta.lineas.length >= LIMITES_VENTA.itemsMax
    ? { venta, resultado: "llena" }
    : { venta: { ...venta, lineas: [...venta.lineas, linea], error: null, comprobante: null }, resultado: "agregado" };

export function agregarAccesorio(venta: VentaEnCurso, v: VarianteParaVender): AlAgregar {
  const existente = venta.lineas.find((l) => l.tipo === "accesorio" && l.id === v.varianteId) as LineaDeAccesorio | undefined;
  if ((existente?.cantidad ?? 0) >= Math.min(v.disponible, LIMITES_VENTA.cantidadMax)) return { venta, resultado: "sin_mas" };
  if (!existente) {
    return sumar(venta, {
      tipo: "accesorio",
      id: v.varianteId,
      nombre: v.productoNombre,
      detalle: v.varianteNombre,
      precio: v.precio,
      disponible: v.disponible,
      cantidad: 1,
      precioTexto: "",
    });
  }
  const lineas = venta.lineas.map((l) =>
    l === existente ? { ...existente, cantidad: existente.cantidad + 1, disponible: v.disponible } : l,
  );
  return { venta: { ...venta, lineas, error: null, comprobante: null }, resultado: "agregado" };
}

export const nombreDeCelular = (c: Pick<CelularParaVender, "nombre" | "almacenamiento">) => `${c.nombre} ${c.almacenamiento}`;

export function agregarCelular(venta: VentaEnCurso, c: CelularParaVender): AlAgregar {
  if (venta.lineas.some((l) => l.tipo === "celular" && l.id === c.celularId)) return { venta, resultado: "sin_mas" };
  return sumar(venta, {
    tipo: "celular",
    id: c.celularId,
    nombre: nombreDeCelular(c),
    detalle: c.color,
    precio: c.precio,
    precioTexto: "",
    garantia: "",
    noDisponible: false,
  });
}

export const quitarLinea = (venta: VentaEnCurso, id: string): VentaEnCurso => ({
  ...venta,
  lineas: venta.lineas.filter((l) => l.id !== id),
  error: null,
});

/** Suma o resta unidades de un accesorio; bajar de una lo quita. */
export function cambiarCantidad(venta: VentaEnCurso, id: string, delta: number): VentaEnCurso {
  const linea = venta.lineas.find((l) => l.id === id);
  if (linea?.tipo !== "accesorio") return venta;
  const cantidad = linea.cantidad + delta;
  if (cantidad < LIMITES_VENTA.cantidadMin) return quitarLinea(venta, id);
  if (delta > 0 && cantidad > Math.min(linea.disponible, LIMITES_VENTA.cantidadMax)) return venta;
  return { ...venta, lineas: venta.lineas.map((l) => (l === linea ? { ...linea, cantidad } : l)), error: null };
}

/** Cambia el precio o la garantía de una línea. */
export const cambiarLinea = (
  venta: VentaEnCurso,
  id: string,
  cambios: { precioTexto?: string; garantia?: string },
): VentaEnCurso => ({
  ...venta,
  lineas: venta.lineas.map((l) => (l.id === id ? ({ ...l, ...cambios } as Linea) : l)),
  error: null,
});

// ---------- Cuentas y controles ----------

const redondear = (monto: number) => Math.round(monto * 100) / 100;

/** Precio por unidad: el escrito si vale, el de lista si está vacío; NaN si no vale. Un accesorio no puede pasar el de lista. */
export function precioDe(linea: Linea): number {
  if (linea.precioTexto.trim() === "") return linea.precio;
  const monto = parsearMonto(linea.precioTexto);
  if (monto === undefined || !(monto > 0) || !montoEnRango(monto)) return Number.NaN;
  return linea.tipo === "accesorio" && monto > linea.precio ? Number.NaN : monto;
}

export const cantidadDe = (linea: Linea) => (linea.tipo === "accesorio" ? linea.cantidad : 1);

export const subtotalDe = (linea: Linea) => redondear(precioDe(linea) * cantidadDe(linea));

/** Los precios que no valen no suman (el renglón lo dice). */
export const totalDe = (venta: VentaEnCurso) =>
  redondear(venta.lineas.reduce((suma, l) => suma + (subtotalDe(l) || 0), 0));

/** Unidades en la venta. */
export const productosDe = (venta: VentaEnCurso) => venta.lineas.reduce((suma, l) => suma + cantidadDe(l), 0);

export const celularesDe = (venta: VentaEnCurso) => venta.lineas.filter((l) => l.tipo === "celular");

/** "Funda MagSafe · Negra" o "iPhone 13 128 GB". */
export const nombreDeLinea = (l: Linea) => (l.tipo === "accesorio" ? `${l.nombre} · ${l.detalle}` : l.nombre);

/** Lo que impide cobrar un renglón tal como está; null si se puede. */
export function faltanteDe(l: Linea): string | null {
  if (l.tipo === "celular") return l.noDisponible ? "Ya no está disponible." : null;
  if (l.cantidad <= l.disponible) return null;
  if (l.disponible <= 0) return "Ya no hay stock.";
  return l.disponible === 1 ? "Queda 1." : `Quedan ${l.disponible}.`;
}

/** Lo primero que falta para poder cobrar; null si está todo. */
export function problemaDe(venta: VentaEnCurso): Problema | null {
  if (venta.lineas.length === 0) return { mensaje: "Agregá al menos un producto." };
  for (const l of venta.lineas) {
    const nombre = nombreDeLinea(l);
    const faltante = faltanteDe(l);
    if (l.tipo === "celular" && faltante) {
      return { mensaje: `El ${nombre} ya no está disponible. Quitalo para seguir.`, linea: l.id };
    }
    if (l.tipo === "accesorio" && faltante) {
      return {
        mensaje:
          l.disponible <= 0
            ? `Ya no hay stock de ${nombre}. Quitalo para seguir.`
            : `${faltante.slice(0, -1)} de ${nombre}. Bajá la cantidad para seguir.`,
        linea: l.id,
      };
    }
    if (Number.isNaN(precioDe(l))) {
      const tope = l.tipo === "accesorio" ? `no superar ${formatearMonto(l.precio)}` : "no superar $ 99.999.999,99";
      return { mensaje: `El precio de ${nombre} tiene que ser mayor a cero y ${tope}.`, linea: l.id, campo: "precio" };
    }
  }
  const sinGarantia = celularesDe(venta).find((l) => l.garantia === "");
  if (sinGarantia) {
    const deCual = celularesDe(venta).length === 1 ? "del celular" : `del ${sinGarantia.nombre}`;
    return { mensaje: `Elegí la garantía ${deCual}.`, linea: sinGarantia.id, campo: "garantia" };
  }
  return venta.metodo ? null : { mensaje: "Elegí el método de pago.", campo: "metodo" };
}

/**
 * Lo que se manda a cobrar. El accesorio lleva precio solo si se le hizo un descuento (otro precio pide permiso); el
 * celular, siempre el que se ve en pantalla, que es el que se acordó con el cliente.
 */
export function armarPedido(venta: VentaEnCurso): NuevaVenta {
  const accesorios = venta.lineas.filter((l) => l.tipo === "accesorio");
  const celulares = celularesDe(venta);
  return {
    ...(accesorios.length > 0 && {
      items: accesorios.map((l) => ({
        varianteId: l.id,
        cantidad: l.cantidad,
        ...(precioDe(l) < l.precio && { precioUnitario: precioDe(l) }),
      })),
    }),
    ...(celulares.length > 0 && {
      celulares: celulares.map((l) => ({ celularId: l.id, precio: precioDe(l), garantia: l.garantia })),
    }),
    metodoPago: venta.metodo!,
    ...(celulares.length > 0 && venta.cliente && { clienteId: venta.cliente.id }),
    ...(venta.nota.trim() && { nota: venta.nota.trim() }),
  };
}
