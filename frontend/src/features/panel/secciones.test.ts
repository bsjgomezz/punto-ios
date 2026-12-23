import { describe, expect, it } from "vitest";
import nextConfig from "../../../next.config";
import {
  AJUSTES,
  SECCIONES,
  pantallasDeAdentro,
  pestanaMarcada,
  pestanasPermitidas,
  pistaDeSeccion,
  seccionDe,
  seccionesPermitidas,
  type Pestana,
} from "./secciones";

/** Los 19 accesos que tenía el panel antes de agruparlos, con el permiso que mostraba cada uno (null = siempre). */
const ACCESOS_DE_ANTES: [ruta: string, permiso: string | null][] = [
  ["/clientes", null],
  ["/reparaciones", null],
  ["/mostrador", "ventas_mostrador.registrar"],
  ["/caja", "caja.operar"],
  ["/celulares", "celulares.ver"],
  ["/accesorios", "accesorios.ver"],
  ["/repuestos", "repuestos.ver"],
  ["/compras", "compras.ver"],
  ["/proveedores", "compras.ver"],
  ["/ventas", "finanzas.ver"],
  ["/finanzas", "finanzas.ver"],
  ["/finanzas/gastos", "finanzas.ver"],
  ["/control", "control.ver"],
  ["/pedidos", "pedidos.ver"],
  ["/canjes", "canjes.ver"],
  ["/notificaciones", null],
  ["/configuracion-tienda", "tienda.configurar"],
  ["/usuarios", "usuarios.ver"],
  ["/roles", "roles.ver"],
];

/** La campanita de la barra lleva a Notificaciones en todas las pantallas: no tiene tarjeta. */
const EN_LA_BARRA = ["/notificaciones"];

/** Ventas y Finanzas son una sola pantalla: la dirección de antes lleva a la nueva (next.config.ts). */
const REUNIDAS = ["/ventas"];

/** Direcciones que antes se abrían desde adentro de otra pantalla, con el permiso de esa pantalla. */
const DE_ADENTRO: [ruta: string, permiso: string | null][] = [
  ["/celulares/reservas", "celulares.ver"],
  // Las ventas del día estaban abajo del Mostrador.
  ["/mostrador/ventas", "ventas_mostrador.registrar"],
  ["/control/uso", "control.ver"],
  ["/control/movimientos", "control.ver"],
];

/** Pantallas que se sumaron después de agrupar. */
const NUEVAS: [ruta: string, permiso: string | null][] = [["/comentarios", "comentarios.gestionar"]];

const ESPERADAS = [
  ...ACCESOS_DE_ANTES.filter(([ruta]) => ![...EN_LA_BARRA, ...REUNIDAS].includes(ruta)),
  ...DE_ADENTRO,
  ...NUEVAS,
];
const todas = [...SECCIONES, AJUSTES];
/** Lo que se abre desde las pestañas y desde los enlaces "Ver también" de una pantalla que sí es pestaña. */
const alcanzables = (permisos: string[]) =>
  todas
    .flatMap((s) => pestanasPermitidas(s, permisos).flatMap((p) => [p, ...pantallasDeAdentro(p.ruta, permisos)]))
    .map((p) => p.ruta)
    .sort();
const VENDER = SECCIONES[1];
const nombres = (permisos: string[]) => pestanasPermitidas(VENDER, permisos).map((p) => p.nombre);

describe("secciones del panel", () => {
  it("son seis, en el orden y con las pestañas acordadas, más Ajustes", () => {
    expect(SECCIONES.map((s) => [s.nombre, s.pestanas.map((p) => `${p.nombre} ${p.ruta}`)])).toEqual([
      ["Reparaciones", ["Órdenes /reparaciones", "Tablero /control"]],
      [
        "Vender",
        [
          "Vender /mostrador",
          "Celulares /celulares",
          "Accesorios /accesorios",
          "Reservas /celulares/reservas",
          "Ventas de hoy /mostrador/ventas",
        ],
      ],
      ["Tienda web", ["Pedidos /pedidos", "Canjes /canjes"]],
      [
        "Repuestos y compras",
        ["Repuestos /repuestos", "Compras /compras", "Proveedores /proveedores", "Uso /control/uso", "Movimientos /control/movimientos"],
      ],
      ["Plata", ["Caja /caja", "Cuánto quedó /finanzas", "Gastos /finanzas/gastos"]],
      ["Clientes", ["Clientes /clientes"]],
    ]);
    expect(AJUSTES.nombre).toBe("Ajustes");
    expect(AJUSTES.pestanas.map((p) => `${p.nombre} ${p.ruta}`)).toEqual([
      "Tienda /configuracion-tienda",
      "Comentarios /comentarios",
      "Usuarios /usuarios",
      "Roles /roles",
    ]);
  });

  it("los 19 accesos de antes siguen estando, una sola vez y con el mismo permiso", () => {
    expect(ACCESOS_DE_ANTES).toHaveLength(19);
    const ahora = todas.flatMap((s) => s.pestanas.map((p): [string, string | null] => [p.ruta, p.permiso]));
    const porRuta = (a: [string, unknown], b: [string, unknown]) => a[0].localeCompare(b[0]);
    expect([...ahora].sort(porRuta)).toEqual([...ESPERADAS].sort(porRuta));
  });

  it("las direcciones que se reunieron llevan a una pestaña con el mismo permiso", async () => {
    const redirecciones = await nextConfig.redirects!();
    const permisoDe = (ruta: string) => ACCESOS_DE_ANTES.find(([r]) => r === ruta)![1];
    expect(redirecciones.map((r) => r.source)).toEqual(REUNIDAS);
    for (const { source, destination } of redirecciones) {
      expect(todas.flatMap((s): Pestana[] => [...s.pestanas]).find((p) => p.ruta === destination)?.permiso).toBe(permisoDe(source));
    }
  });

  it.each([...new Set(ESPERADAS.map(([, permiso]) => permiso ?? "sin permisos"))])(
    "con %s se llega a lo mismo que antes: ni más ni menos",
    (permiso) => {
      const esperadas = ESPERADAS.filter(([, p]) => p === null || p === permiso).map(([ruta]) => ruta);
      expect(alcanzables([permiso])).toEqual(esperadas.sort());
    },
  );

  it("ninguna combinación de permisos de Vender pierde ni gana pantallas", () => {
    const permisos = ["ventas_mostrador.registrar", "celulares.ver", "accesorios.ver"];
    for (let i = 0; i < 2 ** permisos.length; i++) {
      const tiene = permisos.filter((_, n) => i & (2 ** n));
      const esperadas = ESPERADAS.filter(([, p]) => p === null || tiene.includes(p)).map(([ruta]) => ruta);
      expect(alcanzables(tiene), tiene.join(" + ")).toEqual(esperadas.sort());
    }
  });

  it("Celulares y Accesorios son pestaña solo para quien no vende en el mostrador; si vende, se abren desde Vender", () => {
    const listados = ["celulares.ver", "accesorios.ver"];
    expect(nombres(listados)).toEqual(["Celulares", "Accesorios", "Reservas"]);
    expect(pantallasDeAdentro("/mostrador", listados)).toEqual([]);

    const vende = ["ventas_mostrador.registrar", ...listados];
    expect(nombres(vende)).toEqual(["Vender", "Reservas", "Ventas de hoy"]);
    expect(pantallasDeAdentro("/mostrador", vende).map((p) => p.ruta)).toEqual(["/celulares", "/accesorios"]);
    expect(pantallasDeAdentro("/mostrador", ["ventas_mostrador.registrar", "accesorios.ver"]).map((p) => p.ruta)).toEqual(["/accesorios"]);

    expect(nombres(["ventas_mostrador.registrar"])).toEqual(["Vender", "Ventas de hoy"]);
  });

  it("marca la pestaña de la pantalla o, si se abre desde otra, la de esa otra", () => {
    const vende = ["ventas_mostrador.registrar", "celulares.ver", "accesorios.ver"];
    expect(pestanaMarcada("/mostrador/ventas", vende)).toBe("/mostrador/ventas");
    expect(pestanaMarcada("/celulares", vende)).toBe("/mostrador");
    expect(pestanaMarcada("/accesorios", vende)).toBe("/mostrador");
    expect(pestanaMarcada("/celulares", ["celulares.ver", "accesorios.ver"])).toBe("/celulares");
    expect(pestanaMarcada("/finanzas", ["caja.operar"])).toBe("/finanzas");
  });

  it("una sección sin pestañas permitidas no aparece", () => {
    expect(seccionesPermitidas([]).map((s) => s.seccion.nombre)).toEqual(["Reparaciones", "Clientes"]);
    expect(seccionesPermitidas(["repuestos.ver"]).map((s) => s.seccion.nombre)).toEqual(["Reparaciones", "Repuestos y compras", "Clientes"]);
    expect(pestanasPermitidas(AJUSTES, ["roles.gestionar", "usuarios.gestionar"])).toEqual([]);
  });

  it("ningún rol pierde Ajustes por la pestaña Comentarios: a cada uno se le suma o queda igual", () => {
    const deAntes = [
      ["tienda.configurar", "/configuracion-tienda"],
      ["usuarios.ver", "/usuarios"],
      ["roles.ver", "/roles"],
    ];
    const rutas = (permisos: string[]) => pestanasPermitidas(AJUSTES, permisos).map((p) => p.ruta);
    for (let i = 0; i < 2 ** deAntes.length; i++) {
      const tiene = deAntes.filter((_, n) => i & (2 ** n));
      const permisos = tiene.map(([permiso]) => permiso);
      expect(rutas(permisos), permisos.join(" + ")).toEqual(tiene.map(([, ruta]) => ruta));
      const conComentarios = rutas([...permisos, "comentarios.gestionar"]);
      expect(conComentarios, `${permisos.join(" + ")} + comentarios`).toEqual(expect.arrayContaining(rutas(permisos)));
      expect(conComentarios).toHaveLength(permisos.length + 1);
      expect(conComentarios).toContain("/comentarios");
    }
  });

  it("la pista nombra solo lo que el usuario puede ver adentro", () => {
    const pista = (nombre: string, permisos: string[]) => {
      const { seccion, pestanas } = seccionesPermitidas(permisos).find((s) => s.seccion.nombre === nombre)!;
      return pistaDeSeccion(seccion, pestanas);
    };
    expect(pista("Reparaciones", ["control.ver"])).toBe("Órdenes y tablero");
    expect(pista("Reparaciones", [])).toBe("Órdenes");
    expect(pista("Vender", ["ventas_mostrador.registrar", "celulares.ver", "accesorios.ver"])).toBe("Vender, reservas y ventas de hoy");
    expect(pista("Vender", ["celulares.ver", "accesorios.ver"])).toBe("Celulares, accesorios y reservas");
    expect(pista("Repuestos y compras", ["repuestos.ver"])).toBe("Repuestos");
    expect(pista("Plata", ["caja.operar", "finanzas.ver"])).toBe("Caja, cuánto quedó y gastos");
    expect(pista("Clientes", [])).toBe("Buscar y registrar clientes");
  });

  it("cada dirección sabe a qué sección pertenece", () => {
    expect(seccionDe("/control").nombre).toBe("Reparaciones");
    expect(seccionDe("/control/uso").nombre).toBe("Repuestos y compras");
    expect(seccionDe("/roles").nombre).toBe("Ajustes");
  });
});
