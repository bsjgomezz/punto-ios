import { describe, expect, it } from "vitest";
import { ApiError } from "@/lib/api/client";
import { mensajeDeErrorDeRoles, MENSAJE_ROL_MODIFICADO } from "./api";

function fallo(codigo: string, problem: Record<string, unknown> = {}) {
  return new ApiError(409, { title: "Conflicto", codigo, ...problem });
}

describe("mensajeDeErrorDeRoles", () => {
  it("explica el conflicto de concurrencia con el texto que muestra el editor", () => {
    expect(mensajeDeErrorDeRoles(fallo("rol_modificado"))).toBe(MENSAJE_ROL_MODIFICADO);
  });

  it("informa cuántas personas tienen el rol al intentar eliminarlo", () => {
    expect(mensajeDeErrorDeRoles(fallo("rol_con_usuarios", { cantidadUsuarios: 1 }))).toContain(
      "1 persona la tiene asignado",
    );
    expect(mensajeDeErrorDeRoles(fallo("rol_con_usuarios", { cantidadUsuarios: 3 }))).toContain(
      "3 personas lo tienen asignado",
    );
  });

  it("traduce las protecciones del Administrador, los roles del sistema y los nombres repetidos", () => {
    expect(mensajeDeErrorDeRoles(fallo("rol_de_sistema"))).toMatch(/del sistema/i);
    expect(mensajeDeErrorDeRoles(fallo("rol_administrador_protegido"))).toMatch(/Administrador/i);
    expect(mensajeDeErrorDeRoles(fallo("rol_duplicado"))).toMatch(/Ya existe un rol/i);
    expect(mensajeDeErrorDeRoles(fallo("permiso_inexistente"))).toMatch(/permisos/i);
  });

  it("tiene un mensaje de reserva para errores desconocidos", () => {
    expect(mensajeDeErrorDeRoles(new Error("otro"))).toMatch(/No se pudo guardar el rol/i);
  });
});
