import { describe, expect, it } from "vitest";
import { nombreDePermiso, permisosVigentes } from "./permisos";

describe("permisosVigentes", () => {
  it("al Administrador no se le saca poner precios si el servidor es anterior y no nombra el permiso", () => {
    expect(permisosVigentes({ rol: "Administrador", permisos: ["celulares.ver"] })).toEqual(["celulares.ver", "precios.definir"]);
  });

  it("a los demás les vale lo que dice el servidor, y no inventa otros permisos nuevos", () => {
    expect(permisosVigentes({ rol: "Recepción/Ventas", permisos: ["celulares.ver"] })).toEqual(["celulares.ver"]);
    expect(permisosVigentes({ rol: "Administrador", permisos: ["precios.definir"] })).toEqual(["precios.definir"]);
  });
});

describe("nombreDePermiso", () => {
  it("nombra los permisos nuevos, y uno desconocido con lo que dice el servidor", () => {
    expect(nombreDePermiso("precios.definir")).toBe("Poner y cambiar precios");
    expect(nombreDePermiso("entregas.anular")).toBe("Deshacer entregas y ventas ya cobradas");
    expect(nombreDePermiso("futuro.nuevo", "Algo nuevo")).toBe("Algo nuevo");
  });
});
