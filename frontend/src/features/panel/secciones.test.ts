import { describe, expect, it } from "vitest";
import { AJUSTES, SECCIONES, pestanasPermitidas, pistaDeSeccion, seccionDe, seccionesPermitidas } from "./secciones";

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

/** Direcciones que antes se abrían desde adentro de otra pantalla, con el permiso de esa pantalla. */
const DE_ADENTRO: [ruta: string, permiso: string | null][] = [
  ["/celulares/reservas", "celulares.ver"],
  ["/control/uso", "control.ver"],
  ["/control/movimientos", "control.ver"],
];

const ESPERADAS = [...ACCESOS_DE_ANTES.filter(([ruta]) => !EN_LA_BARRA.includes(ruta)), ...DE_ADENTRO];
const todas = [...SECCIONES, AJUSTES];
const alcanzables = (permisos: string[]) => todas.flatMap((s) => pestanasPermitidas(s, permisos).map((p) => p.ruta)).sort();

describe("secciones del panel", () => {
  it("son seis, en el orden y con las pestañas acordadas, más Ajustes", () => {
    expect(SECCIONES.map((s) => [s.nombre, s.pestanas.map((p) => `${p.nombre} ${p.ruta}`)])).toEqual([
      ["Reparaciones", ["Órdenes /reparaciones", "Tablero /control"]],
      ["Vender", ["Mostrador /mostrador", "Celulares /celulares", "Accesorios /accesorios", "Reservas /celulares/reservas"]],
      ["Tienda web", ["Pedidos /pedidos", "Canjes /canjes"]],
      [
        "Repuestos y compras",
        ["Repuestos /repuestos", "Compras /compras", "Proveedores /proveedores", "Uso /control/uso", "Movimientos /control/movimientos"],
      ],
      ["Plata", ["Caja /caja", "Ventas /ventas", "Finanzas /finanzas", "Gastos /finanzas/gastos"]],
      ["Clientes", ["Clientes /clientes"]],
    ]);
    expect(AJUSTES.nombre).toBe("Ajustes");
    expect(AJUSTES.pestanas.map((p) => `${p.nombre} ${p.ruta}`)).toEqual(["Tienda /configuracion-tienda", "Usuarios /usuarios", "Roles /roles"]);
  });

  it("los 19 accesos de antes siguen estando, una sola vez y con el mismo permiso", () => {
    expect(ACCESOS_DE_ANTES).toHaveLength(19);
    const ahora = todas.flatMap((s) => s.pestanas.map((p): [string, string | null] => [p.ruta, p.permiso]));
    const porRuta = (a: [string, unknown], b: [string, unknown]) => a[0].localeCompare(b[0]);
    expect([...ahora].sort(porRuta)).toEqual([...ESPERADAS].sort(porRuta));
  });

  it.each([...new Set(ESPERADAS.map(([, permiso]) => permiso ?? "sin permisos"))])(
    "con %s se llega a lo mismo que antes: ni más ni menos",
    (permiso) => {
      const esperadas = ESPERADAS.filter(([, p]) => p === null || p === permiso).map(([ruta]) => ruta);
      expect(alcanzables([permiso])).toEqual(esperadas.sort());
    },
  );

  it("una sección sin pestañas permitidas no aparece", () => {
    expect(seccionesPermitidas([]).map((s) => s.seccion.nombre)).toEqual(["Reparaciones", "Clientes"]);
    expect(seccionesPermitidas(["repuestos.ver"]).map((s) => s.seccion.nombre)).toEqual(["Reparaciones", "Repuestos y compras", "Clientes"]);
    expect(pestanasPermitidas(AJUSTES, ["roles.gestionar", "usuarios.gestionar"])).toEqual([]);
  });

  it("la pista nombra solo lo que el usuario puede ver adentro", () => {
    const pista = (nombre: string, permisos: string[]) => {
      const { seccion, pestanas } = seccionesPermitidas(permisos).find((s) => s.seccion.nombre === nombre)!;
      return pistaDeSeccion(seccion, pestanas);
    };
    expect(pista("Reparaciones", ["control.ver"])).toBe("Órdenes y tablero");
    expect(pista("Reparaciones", [])).toBe("Órdenes");
    expect(pista("Vender", ["ventas_mostrador.registrar", "celulares.ver", "accesorios.ver"])).toBe("Mostrador, celulares, accesorios y reservas");
    expect(pista("Repuestos y compras", ["repuestos.ver"])).toBe("Repuestos");
    expect(pista("Clientes", [])).toBe("Buscar y registrar clientes");
  });

  it("cada dirección sabe a qué sección pertenece", () => {
    expect(seccionDe("/control").nombre).toBe("Reparaciones");
    expect(seccionDe("/control/uso").nombre).toBe("Repuestos y compras");
    expect(seccionDe("/roles").nombre).toBe("Ajustes");
  });
});
