import { describe, expect, it } from "vitest";
import { destinoAlIngresar } from "@/features/auth/login-form";
import { rutaInternaSegura, type Sesion } from "@/features/auth/use-sesion";
import { enlaceSeguro } from "@/features/notificaciones/api";
import { rutaPropia } from "./ruta-propia";

const cliente: Sesion = { tipo: "cliente", email: "ana@mail.com", nombre: "Ana" };
const personal: Sesion = { tipo: "personal", nombre: "Laura", rol: "Dueña", permisos: [] };

/** Todo lo que un enlace armado por otro podría traer para sacar a la persona del sitio después de ingresar. */
const AJENAS = [
  "https://evil.example",
  "//evil.example",
  "///evil.example",
  "/\t/evil.example", // lo que llega de ?volver=/%09/evil.example
  "/\n/evil.example",
  "/\r\n/evil.example",
  "\t//evil.example",
  " //evil.example",
  "/\\evil.example",
  "/\\/evil.example",
  "\\\\evil.example",
  "/..//evil.example",
  "/.//evil.example",
  "/%2e%2e//evil.example",
  "/%2F/evil.example",
  "/%2F%2Fevil.example",
  "/%252F%252Fevil.example",
  "/%5Cevil.example",
  "/%255Cevil.example",
  "/%09/evil.example",
  "/%2509/evil.example",
  "/%0a/evil.example",
  "/%0d%0aLocation:%20https://evil.example",
  "/%zz",
  "javascript:alert(1)",
  "JaVaScRiPt:alert(1)",
  "java\nscript:alert(1)",
  "data:text/html,<script>alert(1)</script>",
  "evil.example",
  "@evil.example",
  "",
];

describe("rutaPropia", () => {
  it.each(AJENAS)("rechaza %j", (valor) => {
    expect(rutaPropia(valor)).toBeNull();
    expect(rutaInternaSegura(valor)).toBeNull();
    expect(enlaceSeguro(valor)).toBe("/notificaciones");
    expect(destinoAlIngresar(cliente, valor)).toBe("/mi-cuenta");
    expect(destinoAlIngresar(personal, valor)).toBe("/panel");
  });

  it.each([null, undefined, 7, ["/tienda", "/panel"]])("lo que no es un texto (%j) también", (valor) => {
    expect(rutaPropia(valor)).toBeNull();
  });

  it.each([
    "/tienda/carrito",
    "/tienda/carrito?pedido=p1",
    "/plan-canje?equipo=a%20b",
    "/clientes?buscar=ana%2Fluis%0A",
    "/tienda?volver=https://evil.example",
    "/reparaciones/o1#fotos",
    "/",
  ])("deja pasar %s", (valor) => {
    expect(rutaPropia(valor)).toBe(valor);
  });

  it("devuelve la dirección ya resuelta: nada se cuela con puntos", () => {
    expect(rutaPropia("/tienda/../panel")).toBe("/panel");
    expect(destinoAlIngresar(cliente, "/tienda/../panel")).toBe("/mi-cuenta");
    expect(destinoAlIngresar(cliente, "/tienda/../ingresar?volver=/x")).toBe("/mi-cuenta");
    expect(destinoAlIngresar(cliente, "/tienda/carrito")).toBe("/tienda/carrito");
    expect(destinoAlIngresar(personal, "/reparaciones/o1")).toBe("/reparaciones/o1");
  });
});
