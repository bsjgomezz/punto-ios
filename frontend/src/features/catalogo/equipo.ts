import type { EquipoPublico } from "./api";
import {
  linkDeWhatsApp as linkDeMensajeWhatsApp,
  numeroDeWhatsAppDelLocal as numeroDeWhatsAppDelLocalImportado,
} from "@/lib/whatsapp";

export { numeroDeWhatsAppDelLocal } from "@/lib/whatsapp";

type DatosDeNombre = Pick<EquipoPublico, "marca" | "modelo" | "almacenamiento" | "color">;

/** La marca es Apple (sin importar mayúsculas ni espacios): el equipo es un iPhone de la tienda. */
export function esDeApple(marca: string): boolean {
  return marca.trim().toLowerCase() === "apple";
}

/**
 * Nombre comercial del equipo: "iPhone 13". La marca se omite si es Apple (nadie dice "Apple iPhone") o si el modelo ya
 * la incluye; si no, va adelante ("Samsung Galaxy S23").
 */
export function nombreDelEquipo({ marca, modelo }: Pick<DatosDeNombre, "marca" | "modelo">): string {
  const m = modelo.trim();
  if (esDeApple(marca) || m.toLowerCase().startsWith(marca.trim().toLowerCase())) return m;
  return `${marca.trim()} ${m}`;
}

/** "iPhone 13 128 GB Azul": título de la ficha, texto de WhatsApp y textos alternativos. */
export function nombreCompleto(equipo: DatosDeNombre): string {
  return [nombreDelEquipo(equipo), equipo.almacenamiento.trim(), equipo.color?.trim()].filter(Boolean).join(" ");
}

/** "128 GB · Azul" (sin color: solo "128 GB"). */
export function detalleCorto(equipo: Pick<DatosDeNombre, "almacenamiento" | "color">): string {
  return [equipo.almacenamiento.trim(), equipo.color?.trim()].filter(Boolean).join(" · ");
}

const enPesos = { style: "currency", currency: "ARS" } as const;
const formatoSinCentavos = new Intl.NumberFormat("es-AR", { ...enPesos, maximumFractionDigits: 0 });
const formatoConCentavos = new Intl.NumberFormat("es-AR", enPesos);

/** "$ 850.000"; con centavos ("$ 9.999,50") solo si los hay, para que coincida con lo que se cobra. */
export function formatearPrecio(monto: number): string {
  return (Number.isInteger(monto) ? formatoSinCentavos : formatoConCentavos).format(monto);
}

/** "1 equipo" / "6 equipos". */
export function textoDeCantidad(cantidad: number): string {
  return `${cantidad} ${cantidad === 1 ? "equipo" : "equipos"}`;
}

/** "iPhone 13 128 GB Azul, foto 1 de 4". */
export function textoAlternativoDeFoto(equipo: DatosDeNombre, indice: number, total: number): string {
  return `${nombreCompleto(equipo)}, foto ${indice + 1} de ${total}`;
}

// ---------- Batería ----------

export type NivelDeBateria = "buena" | "media" | "baja";

/** Color del glifo: violeta desde 80 %, ámbar de 60 a 79 %, rojo por debajo de 60 %. */
export function nivelDeBateria(porcentaje: number): NivelDeBateria {
  if (porcentaje >= 80) return "buena";
  if (porcentaje >= 60) return "media";
  return "baja";
}

/** Frase al estilo de Ajustes › Batería › Condición de la batería, según la capacidad máxima. */
export function mensajeDeBateria(porcentaje: number): string {
  switch (nivelDeBateria(porcentaje)) {
    case "buena":
      return "Rinde como se espera para su uso diario.";
    case "media":
      return "Autonomía algo menor que la original.";
    case "baja":
      return "Recomendamos cambio de batería.";
  }
}

/** "92 %". */
export function textoDeBateria(porcentaje: number): string {
  return `${Math.round(porcentaje)} %`;
}

/** Porcentaje acotado a 0–100 para dibujar el relleno. */
export function rellenoDeBateria(porcentaje: number): number {
  return Math.min(100, Math.max(0, porcentaje));
}

// ---------- Estado físico ----------

/** Escala fija del estado físico (backend: `EstadosFisicos`), de mejor a peor. */
export const ESCALA_DE_ESTADO = [
  { codigo: "sellado", nombre: "Sellado" },
  { codigo: "excelente", nombre: "Excelente" },
  { codigo: "muy_bueno", nombre: "Muy bueno" },
  { codigo: "bueno", nombre: "Bueno" },
  { codigo: "con_detalles", nombre: "Con detalles" },
] as const;

export const PASOS_DE_ESTADO = ESCALA_DE_ESTADO.length;

/** Segmentos llenos de la escala: sellado = 5 … con_detalles = 1; un código desconocido = 0. */
export function nivelDeEstadoFisico(codigo: string): number {
  const posicion = ESCALA_DE_ESTADO.findIndex((e) => e.codigo === codigo);
  return posicion === -1 ? 0 : PASOS_DE_ESTADO - posicion;
}

// ---------- Titular ----------

export type Titular = {
  /** Cantidad destacada en violeta; null cuando no hay equipos disponibles. */
  numero: string | null;
  texto: string;
};

const esIphone = (e: Pick<EquipoPublico, "marca" | "modelo">) =>
  esDeApple(e.marca) || e.modelo.trim().toLowerCase().startsWith("iphone");

/**
 * Titular del catálogo con la cantidad de equipos disponibles (los reservados no están "listos para llevar"):
 * "6 iPhones revisados, listos para llevar." / "1 iPhone revisado, listo para llevar." / sin disponibles: "Pronto entran
 * equipos nuevos.". Si alguno no es un iPhone, dice "equipos" para no prometer lo que no hay.
 */
export function titularDelCatalogo(equipos: Pick<EquipoPublico, "marca" | "modelo" | "estado">[]): Titular {
  const disponibles = equipos.filter((e) => e.estado === "disponible");
  const cantidad = disponibles.length;
  if (cantidad === 0) return { numero: null, texto: "Pronto entran equipos nuevos." };

  const todosIphone = disponibles.every(esIphone);
  const uno = cantidad === 1;
  const sustantivo = todosIphone ? (uno ? "iPhone" : "iPhones") : uno ? "equipo" : "equipos";
  return {
    numero: String(cantidad),
    texto: uno ? ` ${sustantivo} revisado, listo para llevar.` : ` ${sustantivo} revisados, listos para llevar.`,
  };
}

// ---------- WhatsApp ----------

export function mensajeDeInteres(equipo: DatosDeNombre): string {
  return `Hola, me interesa el ${nombreCompleto(equipo)} que vi en el catálogo`;
}

/** Link para consultar por un equipo, o null si no hay número configurado (entonces no se muestra el botón). */
export function linkDeWhatsApp(equipo: DatosDeNombre, numero: string | null = numeroDeWhatsAppDelLocalImportado()): string | null {
  return linkDeMensajeWhatsApp(mensajeDeInteres(equipo), numero);
}

/** Link general (pie y catálogo vacío), o null si no hay número configurado. */
export function linkDeWhatsAppGeneral(
  mensaje = "Hola, quería consultar por los equipos del catálogo",
  numero: string | null = numeroDeWhatsAppDelLocalImportado(),
): string | null {
  return linkDeMensajeWhatsApp(mensaje, numero);
}
