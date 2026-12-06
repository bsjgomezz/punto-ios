import { formatearPrecio } from "@/features/catalogo/equipo";
import { linkDeWhatsApp, numeroDeWhatsAppDelLocal } from "@/lib/whatsapp";
import type { AccesorioPublico, Disponibilidad, VariantePublica } from "./api";

/** Textos públicos de la disponibilidad (el color lo pone el CSS con `data-disponibilidad`). */
export const TEXTO_DE_DISPONIBILIDAD: Record<Disponibilidad, string> = {
  disponible: "Disponible",
  ultimas_unidades: "Últimas unidades",
  sin_stock: "Sin stock",
};

/** Un valor desconocido se trata como "Sin stock": nunca se promete lo que no se sabe. */
export function textoDeDisponibilidad(disponibilidad: string): string {
  return TEXTO_DE_DISPONIBILIDAD[disponibilidad as Disponibilidad] ?? TEXTO_DE_DISPONIBILIDAD.sin_stock;
}

export function hayStock(disponibilidad: string): boolean {
  return disponibilidad === "disponible" || disponibilidad === "ultimas_unidades";
}

/** Precio de la tarjeta: "$ 8.000" si todas las variantes cuestan lo mismo; si no, "desde" + el más barato. */
export function precioDeTarjeta({ precioDesde, precioHasta }: Pick<AccesorioPublico, "precioDesde" | "precioHasta">): {
  desde: boolean;
  monto: string;
} {
  return { desde: precioHasta > precioDesde, monto: formatearPrecio(precioDesde) };
}

/** "1 accesorio" / "12 accesorios". */
export function textoDeCantidad(cantidad: number): string {
  return `${cantidad} ${cantidad === 1 ? "accesorio" : "accesorios"}`;
}

/** Orden fijo de los tipos (backend: `TiposDeAccesorio`); uno desconocido va al final. */
const ORDEN_DE_TIPOS = ["cargador", "cable", "bateria", "funda", "vidrio", "auricular", "soporte", "otro"];

export type OpcionDeTipo = { codigo: string; nombre: string };

/** Tipos presentes en la lista, sin repetir, en el orden del catálogo de tipos ("Otro" al final). */
export function tiposPresentes(accesorios: Pick<AccesorioPublico, "tipo" | "tipoNombre">[]): OpcionDeTipo[] {
  const vistos = new Map<string, OpcionDeTipo>();
  for (const { tipo, tipoNombre } of accesorios) {
    if (!vistos.has(tipo)) vistos.set(tipo, { codigo: tipo, nombre: tipoNombre });
  }
  const posicion = (codigo: string) => {
    const i = ORDEN_DE_TIPOS.indexOf(codigo);
    return i === -1 ? ORDEN_DE_TIPOS.length - 1 : i;
  };
  return [...vistos.values()].sort(
    (a, b) => posicion(a.codigo) - posicion(b.codigo) || a.nombre.localeCompare(b.nombre, "es"),
  );
}

/** Compara modelos como los escribe la gente: sin distinguir mayúsculas ni espacios de más. */
export function mismoModelo(a: string | null | undefined, b: string | null | undefined): boolean {
  const normalizar = (texto: string | null | undefined) =>
    (texto ?? "").trim().replace(/\s+/g, " ").toLocaleLowerCase("es");
  return normalizar(a) !== "" && normalizar(a) === normalizar(b);
}

/**
 * Hasta cuántas unidades se pueden elegir de una variante: `cantidadMaxima` (1 a 10) o 0 sin stock. Si el backend
 * todavía no manda el dato, 10 con stock (el carrito igual avisa si después no alcanza).
 */
export function topeDeCantidad(variante: Pick<VariantePublica, "disponibilidad" | "cantidadMaxima">): number {
  if (!hayStock(variante.disponibilidad)) return 0;
  const maxima = variante.cantidadMaxima;
  if (typeof maxima !== "number" || !Number.isFinite(maxima)) return 10;
  return Math.max(0, Math.min(10, Math.trunc(maxima)));
}

/** Primera variante con stock (la que se muestra elegida al abrir la ficha), o null si no hay ninguna. */
export function varianteInicial(variantes: VariantePublica[]): VariantePublica | null {
  return variantes.find((v) => hayStock(v.disponibilidad)) ?? null;
}

/** "Hola, quiero consultar por Funda de silicona MagSafe (iPhone 15 · Negro)." Sin variante elegida, sin paréntesis. */
export function mensajeDeConsulta(producto: string, variante: string | null): string {
  return variante ? `Hola, quiero consultar por ${producto} (${variante}).` : `Hola, quiero consultar por ${producto}.`;
}

/** Link de WhatsApp de la ficha, o null si no hay número configurado (entonces no se muestra el botón). */
export function linkDeConsulta(
  producto: string,
  variante: string | null,
  numero: string | null = numeroDeWhatsAppDelLocal(),
): string | null {
  return linkDeWhatsApp(mensajeDeConsulta(producto, variante), numero);
}

/** "Funda de silicona MagSafe, foto 1 de 3". */
export function textoAlternativoDeFoto(nombre: string, indice: number, total: number): string {
  return `${nombre}, foto ${indice + 1} de ${total}`;
}
