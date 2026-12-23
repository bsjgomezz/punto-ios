import type { NombreModulo } from "@/components/icono-modulo";

export type Pestana = {
  nombre: string;
  ruta: string;
  /** Permiso que la muestra; null = la ve todo el personal. */
  permiso: string | null;
  /**
   * Pestaña desde la que se abre esta pantalla ("Ver también"). A quien ve esa pestaña no se le suma otra: a esta
   * llega desde ahí. Quien no la ve conserva esta como pestaña propia.
   */
  desde?: string;
};

export type Seccion = {
  nombre: string;
  icono: NombreModulo;
  pestanas: readonly Pestana[];
  /** Pista de la tarjeta; sin ella nombra las pestañas que el usuario puede ver. */
  pista?: string;
};

/**
 * Las secciones del panel, en orden, con sus pantallas. Es la única lista: de acá salen las tarjetas del panel, las
 * pestañas de cada pantalla y Ajustes. El permiso solo muestra u oculta; quien decide es el backend.
 */
export const SECCIONES = [
  {
    nombre: "Reparaciones",
    icono: "reparaciones",
    pestanas: [
      { nombre: "Órdenes", ruta: "/reparaciones", permiso: null },
      { nombre: "Tablero", ruta: "/control", permiso: "control.ver" },
    ],
  },
  {
    nombre: "Vender",
    icono: "mostrador",
    pestanas: [
      { nombre: "Vender", ruta: "/mostrador", permiso: "ventas_mostrador.registrar" },
      { nombre: "Celulares", ruta: "/celulares", permiso: "celulares.ver", desde: "/mostrador" },
      { nombre: "Accesorios", ruta: "/accesorios", permiso: "accesorios.ver", desde: "/mostrador" },
      { nombre: "Reservas", ruta: "/celulares/reservas", permiso: "celulares.ver" },
      { nombre: "Ventas de hoy", ruta: "/mostrador/ventas", permiso: "ventas_mostrador.registrar" },
    ],
  },
  {
    nombre: "Tienda web",
    icono: "pedidos",
    pestanas: [
      { nombre: "Pedidos", ruta: "/pedidos", permiso: "pedidos.ver" },
      { nombre: "Canjes", ruta: "/canjes", permiso: "canjes.ver" },
    ],
  },
  {
    nombre: "Repuestos y compras",
    icono: "repuestos",
    pestanas: [
      { nombre: "Repuestos", ruta: "/repuestos", permiso: "repuestos.ver" },
      { nombre: "Compras", ruta: "/compras", permiso: "compras.ver" },
      { nombre: "Proveedores", ruta: "/proveedores", permiso: "compras.ver" },
      { nombre: "Uso", ruta: "/control/uso", permiso: "control.ver" },
      { nombre: "Movimientos", ruta: "/control/movimientos", permiso: "control.ver" },
    ],
  },
  {
    nombre: "Plata",
    icono: "caja",
    pestanas: [
      { nombre: "Caja", ruta: "/caja", permiso: "caja.operar" },
      { nombre: "Cuánto quedó", ruta: "/finanzas", permiso: "finanzas.ver" },
      { nombre: "Gastos", ruta: "/finanzas/gastos", permiso: "finanzas.ver" },
    ],
  },
  {
    nombre: "Clientes",
    icono: "clientes",
    pista: "Buscar y registrar clientes",
    pestanas: [{ nombre: "Clientes", ruta: "/clientes", permiso: null }],
  },
] as const satisfies readonly Seccion[];

/** Se comporta como una sección, pero se entra por la ruedita de la barra de arriba. */
export const AJUSTES = {
  nombre: "Ajustes",
  icono: "ajustes",
  pestanas: [
    { nombre: "Tienda", ruta: "/configuracion-tienda", permiso: "tienda.configurar" },
    { nombre: "Comentarios", ruta: "/comentarios", permiso: "comentarios.gestionar" },
    { nombre: "Usuarios", ruta: "/usuarios", permiso: "usuarios.ver" },
    { nombre: "Roles", ruta: "/roles", permiso: "roles.ver" },
  ],
} as const satisfies Seccion;

/** Dirección de una pantalla que es pestaña de alguna sección. */
export type RutaDePestana = (typeof SECCIONES)[number]["pestanas"][number]["ruta"] | (typeof AJUSTES)["pestanas"][number]["ruta"];

const TODAS: readonly Seccion[] = [...SECCIONES, AJUSTES];

export function seccionDe(ruta: RutaDePestana): Seccion {
  return TODAS.find((s) => s.pestanas.some((p) => p.ruta === ruta))!;
}

const permitida = (p: Pestana, permisos: readonly string[]) => p.permiso === null || permisos.includes(p.permiso);

/** Si la pantalla se abre desde otra pestaña que el usuario también ve: no hace falta que sea pestaña. */
const seAbreDesdeOtra = (p: Pestana, seccion: Seccion, permisos: readonly string[]) =>
  seccion.pestanas.some((otra) => otra.ruta === p.desde && permitida(otra, permisos));

/** Las pantallas de la sección que el usuario ve como pestaña. */
export function pestanasPermitidas(seccion: Seccion, permisos: readonly string[]): Pestana[] {
  return seccion.pestanas.filter((p) => permitida(p, permisos) && !seAbreDesdeOtra(p, seccion, permisos));
}

/** Las pantallas que el usuario ve y que se abren desde la pestaña `ruta`, no desde una propia. */
export function pantallasDeAdentro(ruta: string, permisos: readonly string[]): Pestana[] {
  return TODAS.flatMap((seccion) =>
    seccion.pestanas.filter(
      (p) => p.desde === ruta && permitida(p, permisos) && seAbreDesdeOtra(p, seccion, permisos),
    ),
  );
}

/** La pestaña que se marca al estar en `ruta`: la suya o, si se abrió desde otra, la de esa otra. */
export function pestanaMarcada(ruta: RutaDePestana, permisos: readonly string[]): string {
  const seccion = seccionDe(ruta);
  const { desde } = seccion.pestanas.find((p) => p.ruta === ruta)!;
  return desde !== undefined && pestanasPermitidas(seccion, permisos).some((p) => p.ruta === desde) ? desde : ruta;
}

/** Las secciones en las que el usuario puede ver algo, con lo que puede ver en cada una. */
export function seccionesPermitidas(permisos: readonly string[]): { seccion: Seccion; pestanas: Pestana[] }[] {
  return SECCIONES.map((seccion) => ({ seccion, pestanas: pestanasPermitidas(seccion, permisos) })).filter(
    ({ pestanas }) => pestanas.length > 0,
  );
}

const enLista = new Intl.ListFormat("es", { type: "conjunction" });

/** "Vender, reservas y ventas de hoy". */
export function pistaDeSeccion(seccion: Seccion, pestanas: readonly Pestana[]): string {
  return seccion.pista ?? enLista.format(pestanas.map((p, i) => (i === 0 ? p.nombre : p.nombre.toLowerCase())));
}
