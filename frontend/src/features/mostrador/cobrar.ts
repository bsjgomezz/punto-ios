import type { User } from "firebase/auth";
import { ApiError } from "@/lib/api/client";
import { registrarVenta, type ItemSinStock, type VentaDeMostrador } from "./api";
import { mensajeDeError } from "./mensajes";
import { armarPedido, nombreDeLinea, problemaDe, type Problema, type VentaEnCurso } from "./venta-en-curso";
import { VENTA_VACIA, cambiarVenta, leerVenta } from "./venta-guardada";

/** Anota en cada renglón lo que el servidor dice que falta, para que se pueda arreglar sin perder el resto. */
function marcarFaltantes(venta: VentaEnCurso, error: unknown): VentaEnCurso {
  if (!(error instanceof ApiError)) return venta;
  const { codigo, items, celulares } = error.problem ?? {};
  if (codigo === "sin_stock_suficiente" && Array.isArray(items)) {
    const quedan = new Map((items as ItemSinStock[]).map((i) => [i.varianteId, i.disponible]));
    return {
      ...venta,
      lineas: venta.lineas.map((l) => (l.tipo === "accesorio" ? { ...l, disponible: quedan.get(l.id) ?? l.disponible } : l)),
    };
  }
  if (codigo === "celulares_no_disponibles" && Array.isArray(celulares)) {
    const faltan = new Set((celulares as { celularId: string }[]).map((c) => c.celularId));
    return {
      ...venta,
      lineas: venta.lineas.map((l) => (l.tipo === "celular" && faltan.has(l.id) ? { ...l, noDisponible: true } : l)),
    };
  }
  return venta;
}

/** Qué decir cuando el servidor no registró la venta. `venta` ya tiene marcados los faltantes. */
function problemaDelServidor(venta: VentaEnCurso, error: unknown): Problema {
  if (!(error instanceof ApiError) || error.status >= 500) {
    return {
      mensaje: "Se cortó la conexión y no sabemos si la venta quedó registrada. Fijate en Ventas de hoy antes de cobrar otra vez.",
      dudosa: true,
    };
  }
  const { codigo, varianteId, celularId } = error.problem ?? {};
  const linea = venta.lineas.find((l) => l.id === (celularId ?? varianteId));
  if (linea && (codigo === "variante_no_disponible" || codigo === "variante_inexistente")) {
    return { mensaje: `${nombreDeLinea(linea)} ya no se vende. Quitalo para seguir.`, linea: linea.id };
  }
  return problemaDe(venta) ?? { mensaje: mensajeDeError(error), linea: linea?.id };
}

/**
 * Cobra la venta en curso de `user`, una sola vez aunque se llame dos. Devuelve el comprobante, o null si no se cobró: el
 * motivo queda en la venta, que no se pierde.
 */
export async function cobrar(user: User): Promise<VentaDeMostrador | null> {
  const { uid } = user;
  const venta = leerVenta(uid);
  if (venta.cobrando) return null;
  const falta = problemaDe(venta);
  if (falta) {
    cambiarVenta(uid, (v) => ({ ...v, error: falta }));
    return null;
  }

  cambiarVenta(uid, (v) => ({ ...v, cobrando: true, error: null }));
  /** Si mientras tanto se cerró la sesión, la venta ya se vació: no se escribe nada. */
  const terminar = (cambio: (v: VentaEnCurso) => VentaEnCurso) => {
    if (leerVenta(uid).cobrando) cambiarVenta(uid, cambio);
  };

  let token: string;
  try {
    token = await user.getIdToken();
  } catch (error) {
    terminar((v) => ({ ...v, cobrando: false, error: { mensaje: mensajeDeError(error) } }));
    return null;
  }
  try {
    const comprobante = await registrarVenta(token, armarPedido(venta));
    terminar(() => ({ ...VENTA_VACIA, comprobante }));
    return comprobante;
  } catch (error) {
    terminar((v) => {
      const marcada = marcarFaltantes(v, error);
      return { ...marcada, cobrando: false, error: problemaDelServidor(marcada, error) };
    });
    return null;
  }
}
