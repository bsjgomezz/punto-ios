import { apiGetConReintentos } from "@/lib/api/client";

/** Cómo se dice cada pendiente (`uno`/`varios` van después de la cantidad) y qué pantalla lo muestra ya filtrado. */
type Texto = { uno: string; varios: string; href: string } | { frase: string; href: string };

/** Los `codigo` de `GET /api/v1/panel/pendientes`. Un Map: un código raro del servidor nunca encuentra nada heredado. */
const TEXTOS = new Map<string, Texto>([
  ["comprobantes_por_revisar", { uno: "comprobante para revisar", varios: "comprobantes para revisar", href: "/pedidos?pago=informado" }],
  ["devoluciones_por_hacer", { uno: "pago para devolver", varios: "pagos para devolver", href: "/pedidos?pago=a_devolver" }],
  ["pedidos_por_entregar", { uno: "pedido pagado para entregar", varios: "pedidos pagados para entregar", href: "/pedidos?pendiente=entregar" }],
  ["canjes_por_cotizar", { uno: "canje para cotizar", varios: "canjes para cotizar", href: "/canjes?estado=nueva" }],
  ["reparaciones_para_entregar", { uno: "equipo listo para entregar", varios: "equipos listos para entregar", href: "/reparaciones?pendiente=entregar" }],
  ["celulares_para_publicar", { uno: "celular para volver a publicar", varios: "celulares para volver a publicar", href: "/celulares?pendiente=publicar" }],
  ["celulares_sin_costo", { uno: "celular vendido sin costo cargado", varios: "celulares vendidos sin costo cargado", href: "/celulares?pendiente=costo" }],
  ["repuestos_por_reponer", { uno: "repuesto por reponer", varios: "repuestos por reponer", href: "/repuestos?stockBajo=true" }],
  ["accesorios_por_reponer", { uno: "accesorio por reponer", varios: "accesorios por reponer", href: "/accesorios?stockBajo=true" }],
  ["caja_sin_cerrar", { frase: "La caja de un día anterior sigue abierta", href: "/caja" }],
]);

/** Todas las direcciones que puede abrir "Para hacer hoy". */
export const HREFS_DE_PENDIENTES = [...TEXTOS.values()].map((t) => t.href);

export type Renglon = {
  codigo: string;
  /** null si el texto se entiende sin cantidad. */
  cantidad: number | null;
  texto: string;
  href: string;
};

export type Pendientes = {
  renglones: Renglon[];
  /** El servidor (más nuevo) avisa algo que esta versión no sabe mostrar: no se puede decir "Todo al día". */
  hayDesconocidos: boolean;
};

/** Valida la respuesta y arma los renglones en el orden del servidor. Con otra forma, lanza. */
export function leerPendientes(respuesta: unknown): Pendientes {
  const lista = (respuesta as { pendientes?: unknown } | null | undefined)?.pendientes;
  if (!Array.isArray(lista)) throw new Error("La respuesta de los pendientes no es válida.");

  const renglones: Renglon[] = [];
  let hayDesconocidos = false;
  for (const { codigo, cantidad } of lista as { codigo: string; cantidad: number }[]) {
    if (!(cantidad > 0)) continue;
    const texto = TEXTOS.get(codigo);
    if (!texto) hayDesconocidos = true;
    else if ("frase" in texto) renglones.push({ codigo, cantidad: null, texto: texto.frase, href: texto.href });
    else renglones.push({ codigo, cantidad, texto: cantidad === 1 ? texto.uno : texto.varios, href: texto.href });
  }
  return { renglones, hayDesconocidos };
}

/** Lo que el usuario puede resolver hoy. 404 en un servidor anterior a esta consulta. */
export async function obtenerPendientes(token: string, signal?: AbortSignal): Promise<Pendientes> {
  return leerPendientes(await apiGetConReintentos<unknown>("/api/v1/panel/pendientes", token, signal));
}
