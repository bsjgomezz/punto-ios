import { listarAccesorios, type ProductoResumen } from "@/features/accesorios/api";

/**
 * Copia local del stock para verlo sin internet (F12, S35d). Se guarda en `localStorage`, por usuario y por sección:
 * `puntoios.stock.<uid>.<seccion>` = `{ guardadoEn, filas }`. Es el stock ENTERO (todas las páginas de la lista sin
 * filtros), descargado en segundo plano con conexión, como mucho cada 5 minutos por sección. `guardadoEn` es la hora de
 * esa descarga completa.
 *
 * Solo se guardan los campos que muestra la lista sin conexión: nunca las fotos, que se piden con el token y sin
 * conexión se ven como un recuadro vacío. Si el navegador no deja usar `localStorage` (modo privado, cuota llena), no
 * hay copia y listo.
 */

export type SeccionDeStock = "accesorios" | "repuestos";

/** Lo que muestra la fila sin conexión (sin portada: se ve el recuadro vacío). */
export type FilaDeCopia = Pick<
  ProductoResumen,
  "id" | "tipoNombre" | "nombre" | "marca" | "estado" | "stockTotal" | "precioDesde" | "precioHasta" | "stockBajo"
>;

export type CopiaStock = { guardadoEn: string; filas: FilaDeCopia[] };

export const PREFIJO_STOCK = "puntoios.stock.";
/** Prefijo de la copia de identidad (ver `copia-identidad.ts`). Se borra junto con el stock al cerrar sesión. */
export const PREFIJO_ME = "puntoios.me.";

/** Máximo que acepta el backend (`PageRequest.MaxPageSize`): menos pedidos para bajar todo el stock. */
export const TAMANO_PAGINA_COPIA = 100;
/** Tope de páginas por descarga (5.000 productos): si hay más, se guardan esos. */
export const MAXIMO_PAGINAS_COPIA = 50;
/** Con conexión, la copia completa se vuelve a bajar como mucho cada 5 minutos por sección. */
export const INTERVALO_COPIA_MS = 5 * 60 * 1000;

export const claveStock = (uid: string, seccion: SeccionDeStock) => `${PREFIJO_STOCK}${uid}.${seccion}`;

function almacen(): Storage | null {
  try {
    return typeof window === "undefined" ? null : window.localStorage;
  } catch {
    return null;
  }
}

function aFila(p: FilaDeCopia): FilaDeCopia {
  return {
    id: p.id,
    tipoNombre: p.tipoNombre,
    nombre: p.nombre,
    marca: p.marca,
    estado: p.estado,
    stockTotal: p.stockTotal,
    precioDesde: p.precioDesde,
    precioHasta: p.precioHasta,
    stockBajo: p.stockBajo,
  };
}

/** Para reusar la lista del panel: lo que la fila no muestra sin conexión queda vacío. */
export function aProductoResumen(fila: FilaDeCopia): ProductoResumen {
  return { ...fila, tipo: "", portadaFotoId: null, cantidadVariantes: 0 };
}

export function guardarCopiaStock(
  uid: string,
  seccion: SeccionDeStock,
  productos: readonly FilaDeCopia[],
  ahora: Date = new Date(),
): void {
  const ls = almacen();
  if (!ls || !uid) return;
  const copia: CopiaStock = { guardadoEn: ahora.toISOString(), filas: productos.map(aFila) };
  try {
    ls.setItem(claveStock(uid, seccion), JSON.stringify(copia));
  } catch {
    // Cuota llena: se queda la copia anterior.
  }
}

function esFila(valor: unknown): valor is FilaDeCopia {
  if (!valor || typeof valor !== "object") return false;
  const f = valor as Record<string, unknown>;
  return typeof f.id === "string" && typeof f.nombre === "string" && typeof f.stockTotal === "number";
}

function esCopia(valor: unknown): valor is CopiaStock {
  if (!valor || typeof valor !== "object") return false;
  const { guardadoEn, filas } = valor as Record<string, unknown>;
  if (typeof guardadoEn !== "string" || Number.isNaN(Date.parse(guardadoEn))) return false;
  return Array.isArray(filas) && filas.every(esFila);
}

export function leerCopiaStock(uid: string, seccion: SeccionDeStock): CopiaStock | null {
  const ls = almacen();
  if (!ls || !uid) return null;
  try {
    const crudo = ls.getItem(claveStock(uid, seccion));
    if (!crudo) return null;
    const valor: unknown = JSON.parse(crudo);
    return esCopia(valor) ? valor : null;
  } catch {
    return null;
  }
}

/** true si no hay copia completa o tiene 5 minutos o más. */
export function copiaVencida(uid: string, seccion: SeccionDeStock, ahora: number = Date.now()): boolean {
  const copia = leerCopiaStock(uid, seccion);
  return !copia || ahora - Date.parse(copia.guardadoEn) >= INTERVALO_COPIA_MS;
}

/**
 * Baja el stock entero de la sección (lista sin filtros), página por página de a 100, una después de otra, hasta la
 * última o hasta 50 páginas. Si se aborta o falla una página, rechaza y no se guarda nada a medias.
 */
export async function descargarStockCompleto(
  token: string,
  lecturas: string,
  signal: AbortSignal,
): Promise<ProductoResumen[]> {
  const productos: ProductoResumen[] = [];
  for (let page = 1; page <= MAXIMO_PAGINAS_COPIA; page++) {
    const pagina = await listarAccesorios(
      token,
      { buscar: "", tipo: "", estado: "", stockBajo: false, page },
      signal,
      lecturas,
      TAMANO_PAGINA_COPIA,
    );
    productos.push(...pagina.items);
    if (page >= pagina.totalPages || pagina.items.length === 0) break;
  }
  return productos;
}

/** Al salir: borra el stock y la identidad guardados de ese usuario (y de nadie más). */
export function borrarCopiasDelUsuario(uid: string): void {
  const ls = almacen();
  if (!ls || !uid) return;
  try {
    const claves: string[] = [];
    for (let i = 0; i < ls.length; i++) {
      const clave = ls.key(i);
      if (clave && (clave.startsWith(`${PREFIJO_STOCK}${uid}.`) || clave === `${PREFIJO_ME}${uid}`)) claves.push(clave);
    }
    for (const clave of claves) ls.removeItem(clave);
  } catch {
    // Sin acceso al almacén no hay nada guardado que borrar.
  }
}

const sinAcentos = (texto: string) =>
  texto
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase();

/** Búsqueda local sin conexión: todas las palabras tienen que aparecer en el nombre, la marca o el tipo. */
export function filtrarCopia(filas: readonly FilaDeCopia[], texto: string): FilaDeCopia[] {
  const palabras = sinAcentos(texto).split(/\s+/).filter(Boolean);
  if (palabras.length === 0) return [...filas];
  return filas.filter((f) => {
    const donde = sinAcentos(`${f.nombre} ${f.marca ?? ""} ${f.tipoNombre}`);
    return palabras.every((p) => donde.includes(p));
  });
}

/** "13:40 del 19/12" en la hora del equipo. */
export function horaDeLaCopia(guardadoEn: string): string {
  const fecha = new Date(guardadoEn);
  const dos = (n: number) => String(n).padStart(2, "0");
  return `${dos(fecha.getHours())}:${dos(fecha.getMinutes())} del ${dos(fecha.getDate())}/${dos(fecha.getMonth() + 1)}`;
}
