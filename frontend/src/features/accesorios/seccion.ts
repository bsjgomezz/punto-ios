/**
 * Sección del panel que muestra productos: Accesorios o Repuestos (S29b). Las dos comparten pantallas; cambian los
 * textos, los permisos y de dónde se leen los datos. Los repuestos se leen por `/api/v1/repuestos` (el Técnico tiene
 * `repuestos.ver` pero no `accesorios.ver`) y se cambian por los endpoints de `/api/v1/accesorios`, que aceptan los
 * permisos `repuestos.*` cuando el producto es un repuesto.
 */
import { nombreDeEstadoAccesorio } from "./api";

export type SeccionDeProductos = {
  clave: "accesorios" | "repuestos";
  /** Ruta del panel: `/accesorios` o `/repuestos`. */
  ruta: string;
  /** Base de las lecturas (listado, ficha y movimientos). */
  lecturas: string;
  titulo: string;
  /** Texto bajo el título (opcional). */
  lead?: string;
  singular: string;
  plural: string;
  /** Tipo fijo del producto (sin selector de tipo); sin él se elige y se filtra por tipo. */
  tipoFijo?: string;
  permisos: { gestionar: string; stock: string; verCostos: string };
  /** Qué pasa al archivar, en el diálogo de confirmación. */
  textoArchivar: string;
  /** Nombres propios de los estados (Repuestos no habla de la tienda); sin ellos, los de Accesorios. */
  estados?: Record<string, string>;
  /** Botones de cambio de estado; sin ellos, Publicar / Volver a publicar / Ocultar. */
  acciones?: { publicar: string; volverAPublicar: string; ocultar: string; publicalo: string; paraPublicarlo: string };
};

/** Nombre del estado en la sección. */
export function nombreDeEstadoEnSeccion(seccion: SeccionDeProductos, codigo: string): string {
  return seccion.estados?.[codigo] ?? nombreDeEstadoAccesorio(codigo);
}

const ACCIONES_DE_LA_TIENDA = {
  publicar: "Publicar",
  volverAPublicar: "Volver a publicar",
  ocultar: "Ocultar",
  publicalo: "publicalo",
  paraPublicarlo: "Para publicarlo",
};

/** Textos de las acciones de estado de la sección. */
export const accionesDe = (seccion: SeccionDeProductos) => seccion.acciones ?? ACCIONES_DE_LA_TIENDA;

/** Texto del botón de cada transición manual permitida. */
export function etiquetaDeTransicion(seccion: SeccionDeProductos, desde: string, hacia: string): string {
  const acciones = accionesDe(seccion);
  if (hacia === "publicado") return desde === "oculto" ? acciones.volverAPublicar : acciones.publicar;
  if (hacia === "oculto") return acciones.ocultar;
  if (hacia === "archivado") return "Archivar";
  return nombreDeEstadoEnSeccion(seccion, hacia);
}

export const SECCION_ACCESORIOS: SeccionDeProductos = {
  clave: "accesorios",
  ruta: "/accesorios",
  lecturas: "/api/v1/accesorios",
  titulo: "Accesorios",
  singular: "accesorio",
  plural: "accesorios",
  permisos: { gestionar: "accesorios.gestionar", stock: "accesorios.stock", verCostos: "accesorios.ver_costos" },
  textoArchivar: "Deja de verse en la tienda y no se puede deshacer: después no se puede publicar ni editar.",
};

export const SECCION_REPUESTOS: SeccionDeProductos = {
  clave: "repuestos",
  ruta: "/repuestos",
  lecturas: "/api/v1/repuestos",
  titulo: "Repuestos",
  lead: "El stock del taller: lo que hay, lo reservado para reparaciones y lo que hay que reponer.",
  singular: "repuesto",
  plural: "repuestos",
  tipoFijo: "repuesto",
  // Todo cambio sobre un repuesto (datos, estado, variantes y stock) pide repuestos.gestionar.
  permisos: { gestionar: "repuestos.gestionar", stock: "repuestos.gestionar", verCostos: "repuestos.ver_costos" },
  textoArchivar: "No se puede deshacer: después no se puede editar ni mover su stock.",
  estados: { borrador: "Borrador", publicado: "En uso", oculto: "Pausado", archivado: "Archivado" },
  acciones: {
    publicar: "Poner en uso",
    volverAPublicar: "Volver a usar",
    ocultar: "Pausar",
    publicalo: "ponelo en uso",
    paraPublicarlo: "Para ponerlo en uso",
  },
};
