import { describe, expect, it } from "vitest";
import {
  linkDeConsulta,
  mensajeDeConsulta,
  mismoModelo,
  precioDeTarjeta,
  textoDeCantidad,
  textoDeDisponibilidad,
  tiposPresentes,
  varianteInicial,
} from "./accesorio";
import { varianteDeEjemplo } from "./ejemplos.test-utils";

const sinEspacios = (texto: string) => texto.replace(/\s/g, " ");

describe("accesorio", () => {
  it("el precio dice 'desde' solo si las variantes cuestan distinto, y lleva los centavos si los hay", () => {
    expect(precioDeTarjeta({ precioDesde: 8000, precioHasta: 12500 })).toEqual({ desde: true, monto: expect.any(String) });
    expect(sinEspacios(precioDeTarjeta({ precioDesde: 8000, precioHasta: 12500 }).monto)).toBe("$ 8.000");
    expect(precioDeTarjeta({ precioDesde: 8000.4, precioHasta: 8000.4 }).desde).toBe(false);
    expect(sinEspacios(precioDeTarjeta({ precioDesde: 8000.4, precioHasta: 8000.4 }).monto)).toBe("$ 8.000,40");
  });

  it("disponibilidad pública sin cantidades; un valor desconocido no promete stock", () => {
    expect(textoDeDisponibilidad("disponible")).toBe("Disponible");
    expect(textoDeDisponibilidad("ultimas_unidades")).toBe("Últimas unidades");
    expect(textoDeDisponibilidad("sin_stock")).toBe("Sin stock");
    expect(textoDeDisponibilidad("otra_cosa")).toBe("Sin stock");
  });

  it("los tipos presentes salen sin repetir y en el orden del catálogo de tipos", () => {
    expect(
      tiposPresentes([
        { tipo: "vidrio", tipoNombre: "Vidrio templado" },
        { tipo: "otro", tipoNombre: "Otro" },
        { tipo: "cargador", tipoNombre: "Cargador" },
        { tipo: "vidrio", tipoNombre: "Vidrio templado" },
      ]),
    ).toEqual([
      { codigo: "cargador", nombre: "Cargador" },
      { codigo: "vidrio", nombre: "Vidrio templado" },
      { codigo: "otro", nombre: "Otro" },
    ]);
  });

  it("compara modelos sin distinguir mayúsculas ni espacios", () => {
    expect(mismoModelo("iPhone 13", " iphone  13 ")).toBe(true);
    expect(mismoModelo("iPhone 13", "iPhone 13 Pro")).toBe(false);
    expect(mismoModelo(null, null)).toBe(false);
  });

  it("la variante inicial es la primera con stock", () => {
    const variantes = [
      varianteDeEjemplo({ id: "a", disponibilidad: "sin_stock" }),
      varianteDeEjemplo({ id: "b", disponibilidad: "ultimas_unidades" }),
      varianteDeEjemplo({ id: "c" }),
    ];
    expect(varianteInicial(variantes)?.id).toBe("b");
    expect(varianteInicial([varianteDeEjemplo({ disponibilidad: "sin_stock" })])).toBeNull();
  });

  it("arma el mensaje de WhatsApp del spec", () => {
    expect(mensajeDeConsulta("Cargador 20 W", "Blanco")).toBe("Hola, quiero consultar por Cargador 20 W (Blanco).");
    expect(mensajeDeConsulta("Cargador 20 W", null)).toBe("Hola, quiero consultar por Cargador 20 W.");
    expect(linkDeConsulta("Cargador 20 W", "Blanco", "5493498522613")).toBe(
      "https://wa.me/5493498522613?text=Hola%2C%20quiero%20consultar%20por%20Cargador%2020%20W%20(Blanco).",
    );
    expect(linkDeConsulta("Cargador 20 W", "Blanco", null)).toBeNull();
  });

  it("cuenta en singular y plural", () => {
    expect(textoDeCantidad(1)).toBe("1 accesorio");
    expect(textoDeCantidad(7)).toBe("7 accesorios");
  });
});
