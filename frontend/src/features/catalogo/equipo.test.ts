import { afterEach, describe, expect, it, vi } from "vitest";
import {
  detalleCorto,
  formatearPrecio,
  linkDeWhatsApp,
  linkDeWhatsAppGeneral,
  mensajeDeBateria,
  nivelDeBateria,
  nivelDeEstadoFisico,
  nombreCompleto,
  nombreDelEquipo,
  numeroDeWhatsAppDelLocal,
  textoAlternativoDeFoto,
  textoDeCantidad,
  titularDelCatalogo,
} from "./equipo";

const iphone13 = { marca: "Apple", modelo: "iPhone 13", almacenamiento: "128 GB", color: "Azul" };
const sinEspacios = (texto: string) => texto.replace(/\s/g, " ");

afterEach(() => {
  vi.unstubAllEnvs();
});

describe("nombres", () => {
  it("omite la marca Apple y la agrega para otras marcas", () => {
    expect(nombreDelEquipo(iphone13)).toBe("iPhone 13");
    expect(nombreDelEquipo({ marca: "Samsung", modelo: "Galaxy S23" })).toBe("Samsung Galaxy S23");
    expect(nombreDelEquipo({ marca: "Motorola", modelo: "Motorola Edge 40" })).toBe("Motorola Edge 40");
  });

  it("arma el nombre completo y la línea corta, con y sin color", () => {
    expect(nombreCompleto(iphone13)).toBe("iPhone 13 128 GB Azul");
    expect(detalleCorto(iphone13)).toBe("128 GB · Azul");
    expect(nombreCompleto({ ...iphone13, color: null })).toBe("iPhone 13 128 GB");
    expect(detalleCorto({ ...iphone13, color: null })).toBe("128 GB");
  });

  it("describe cada foto para lectores de pantalla", () => {
    expect(textoAlternativoDeFoto(iphone13, 0, 4)).toBe("iPhone 13 128 GB Azul, foto 1 de 4");
  });
});

describe("precio y cantidad", () => {
  it("formatea pesos, con centavos solo si los hay", () => {
    expect(sinEspacios(formatearPrecio(850000))).toBe("$ 850.000");
    // Los centavos se muestran cuando los hay: si no, el total no coincide con lo que hay que transferir.
    expect(sinEspacios(formatearPrecio(1250000.4))).toBe("$ 1.250.000,40");
    expect(sinEspacios(formatearPrecio(9999.99))).toBe("$ 9.999,99");
  });

  it("pluraliza la cantidad de equipos", () => {
    expect(textoDeCantidad(0)).toBe("0 equipos");
    expect(textoDeCantidad(1)).toBe("1 equipo");
    expect(textoDeCantidad(6)).toBe("6 equipos");
  });
});

describe("batería", () => {
  it("elige el color según la capacidad máxima (límites 80 y 60)", () => {
    expect(nivelDeBateria(100)).toBe("buena");
    expect(nivelDeBateria(80)).toBe("buena");
    expect(nivelDeBateria(79)).toBe("media");
    expect(nivelDeBateria(60)).toBe("media");
    expect(nivelDeBateria(59)).toBe("baja");
  });

  it("explica la condición en lenguaje simple", () => {
    expect(mensajeDeBateria(92)).toBe("Rinde como se espera para su uso diario.");
    expect(mensajeDeBateria(80)).toBe("Rinde como se espera para su uso diario.");
    expect(mensajeDeBateria(70)).toBe("Autonomía algo menor que la original.");
    expect(mensajeDeBateria(60)).toBe("Autonomía algo menor que la original.");
    expect(mensajeDeBateria(59)).toBe("Recomendamos cambio de batería.");
  });
});

describe("estado físico", () => {
  it("llena la escala de 5 según el estado", () => {
    expect(nivelDeEstadoFisico("sellado")).toBe(5);
    expect(nivelDeEstadoFisico("excelente")).toBe(4);
    expect(nivelDeEstadoFisico("muy_bueno")).toBe(3);
    expect(nivelDeEstadoFisico("bueno")).toBe(2);
    expect(nivelDeEstadoFisico("con_detalles")).toBe(1);
    expect(nivelDeEstadoFisico("otro")).toBe(0);
  });
});

describe("titular", () => {
  const disponible = { ...iphone13, estado: "disponible" as const };
  const reservado = { ...iphone13, estado: "reservado" as const };

  it("cuenta solo los disponibles, en singular y en plural", () => {
    expect(titularDelCatalogo([disponible, disponible, reservado])).toEqual({
      numero: "2",
      texto: " iPhones revisados, listos para llevar.",
    });
    expect(titularDelCatalogo([disponible, reservado])).toEqual({
      numero: "1",
      texto: " iPhone revisado, listo para llevar.",
    });
  });

  it("sin disponibles invita a volver", () => {
    expect(titularDelCatalogo([])).toEqual({ numero: null, texto: "Pronto entran equipos nuevos." });
    expect(titularDelCatalogo([reservado])).toEqual({ numero: null, texto: "Pronto entran equipos nuevos." });
  });

  it("dice equipos si alguno no es un iPhone", () => {
    const samsung = { marca: "Samsung", modelo: "Galaxy S23", estado: "disponible" as const };
    expect(titularDelCatalogo([disponible, samsung]).texto).toBe(" equipos revisados, listos para llevar.");
  });
});

describe("WhatsApp", () => {
  it("arma el link con el número y el mensaje codificado", () => {
    const link = linkDeWhatsApp(iphone13, "5493498522613");
    expect(link).toBe(
      `https://wa.me/5493498522613?text=${encodeURIComponent("Hola, me interesa el iPhone 13 128 GB Azul que vi en el catálogo")}`,
    );
    expect(link).toContain("Hola%2C%20me%20interesa%20el%20iPhone%2013%20128%20GB%20Azul");
    expect(link).toContain("cat%C3%A1logo");
  });

  it("toma el número de NEXT_PUBLIC_WHATSAPP_NUMERO y limpia lo que no es dígito", () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "+54 9 3498 52-2613");
    expect(numeroDeWhatsAppDelLocal()).toBe("5493498522613");
    expect(linkDeWhatsApp(iphone13)).toMatch(/^https:\/\/wa\.me\/5493498522613\?text=/);
  });

  it("sin número configurado no hay link (y no se muestra el botón)", () => {
    vi.stubEnv("NEXT_PUBLIC_WHATSAPP_NUMERO", "");
    expect(numeroDeWhatsAppDelLocal()).toBeNull();
    expect(linkDeWhatsApp(iphone13)).toBeNull();
    expect(linkDeWhatsAppGeneral()).toBeNull();
  });
});
