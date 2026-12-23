import { describe, expect, it } from "vitest";
import { ApiError } from "@/lib/api/client";
import { MENSAJE_CODIGO_INVALIDO } from "@/features/portal/api";
import {
  errorAlPublicar,
  largoDeTexto,
  largoVisible,
  mesYAnio,
  nombreDeEstrellas,
  problemaDeTexto,
  textoDeMotivo,
  textoParaMostrar,
} from "./textos";

const error = (status: number, codigo?: string, extra: Record<string, unknown> = {}) =>
  new ApiError(status, { title: "del servidor", codigo, ...extra });

describe("textos de los comentarios", () => {
  it("el mes y el año, sin depender de la zona horaria", () => {
    expect(mesYAnio("2026-12")).toBe("diciembre de 2026");
    expect(mesYAnio("2027-01")).toBe("enero de 2027");
    expect(mesYAnio("cualquiera")).toBeNull();
    expect(mesYAnio("2026-13")).toBeNull();
  });

  it("de qué fue: con el equipo si lo hay", () => {
    expect(textoDeMotivo({ motivo: "reparacion", equipo: "iPhone 13" })).toBe("Reparación · iPhone 13");
    expect(textoDeMotivo({ motivo: "reparacion", equipo: null })).toBe("Reparación");
    expect(textoDeMotivo({ motivo: "compra", equipo: null })).toBe("Compra");
  });

  it("nombra las estrellas", () => {
    expect(nombreDeEstrellas(1)).toBe("1 de 5 estrellas");
    expect(nombreDeEstrellas(4)).toBe("4 de 5 estrellas");
  });

  it("el texto va de 10 a 500 caracteres, sin contar los espacios de las puntas", () => {
    expect(problemaDeTexto("   corto   ")).toMatch(/al menos 10/);
    expect(problemaDeTexto("  diez letra  ")).toBeNull();
    expect(problemaDeTexto("a".repeat(500))).toBeNull();
    expect(problemaDeTexto("a".repeat(503))).toBe("Te pasaste por 3 caracteres: entran hasta 500.");
    expect(problemaDeTexto("a".repeat(501))).toBe("Te pasaste por 1 carácter: entran hasta 500.");
  });

  it("cuenta como el servidor: lo que se ve (un emoji compuesto es uno) y sin espacios ni renglones repetidos", () => {
    expect(largoVisible("👨‍👩‍👧‍👦👍🏽ñ")).toBe(3);
    expect(largoVisible("  a   b \n\n\n\n c  ")).toBe("a b\n\nc".length);
    expect(problemaDeTexto("👍🏽".repeat(500))).toBeNull();
  });

  it("separa cortos, medios y largos para elegir el tamaño de la letra", () => {
    expect(largoDeTexto("Muy buena atención")).toBe("corto");
    expect(largoDeTexto("a".repeat(150))).toBe("medio");
    expect(largoDeTexto("a".repeat(400))).toBe("largo");
  });

  it("junta los renglones vacíos y no deja que los saltos de línea estiren la página", () => {
    expect(textoParaMostrar("  Hola\n\n\n\n\nchau \n")).toBe("Hola\n\nchau");
    expect(textoParaMostrar("uno\r\ndos")).toBe("uno\ndos");
    expect(textoParaMostrar(Array.from({ length: 200 }, () => "a").join("\n"))).not.toContain("\n");
  });

  it("cada error va a su lugar y dice qué hacer", () => {
    expect(errorAlPublicar(error(400, "estrellas_invalidas")).campo).toBe("estrellas");
    expect(errorAlPublicar(error(400, "texto_invalido")).campo).toBe("texto");
    expect(errorAlPublicar(error(400, "texto_con_enlaces"))).toEqual({
      campo: "texto",
      mensaje: "No se pueden poner enlaces ni emails. Sacalos y publicalo de nuevo.",
    });
    expect(errorAlPublicar(error(404, "compra_inexistente"))).toEqual({
      campo: null,
      mensaje: "Esto ya no se puede comentar. Actualizá la página y fijate de nuevo.",
    });
    expect(errorAlPublicar(error(409, "ya_comentado")).mensaje).toBe("Ya habías dejado un comentario por esto. Actualizá la página para verlo.");
    expect(errorAlPublicar(error(404, "codigo_invalido")).mensaje).toBe(MENSAJE_CODIGO_INVALIDO);
    expect(errorAlPublicar(error(429, undefined, { reintentarEnSegundos: 90 })).mensaje).toBe(
      "Todavía no lo podemos publicar: probá de nuevo en 2 minutos. Lo que escribiste sigue acá.",
    );
    expect(errorAlPublicar(error(429, "demasiadas_consultas", { reintentarEnSegundos: 30 })).mensaje).toMatch(/en 1 minuto\./);
    expect(errorAlPublicar(error(429)).mensaje).toMatch(/en unos minutos\./);
    // El tope por día se explica solo: "en 1440 minutos" no le sirve a nadie.
    expect(errorAlPublicar(error(429, "demasiadas_consultas", { reintentarEnSegundos: 86_400 })).mensaje).toBe("del servidor");
    // Un código que la pantalla no conoce (p. ej. el tope por día) trae su propia explicación.
    expect(errorAlPublicar(error(409, "demasiados_comentarios"))).toEqual({ campo: null, mensaje: "del servidor" });
    expect(errorAlPublicar(error(500)).mensaje).toMatch(/^No pudimos publicar tu comentario/);
    expect(errorAlPublicar(new TypeError("Failed to fetch"))).toEqual({
      campo: null,
      mensaje: "No pudimos publicar tu comentario. Lo que escribiste sigue acá: probá de nuevo.",
    });
  });
});
