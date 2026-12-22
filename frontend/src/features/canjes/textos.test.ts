import { describe, expect, it } from "vitest";
import type { CanjePanel } from "./api";
import {
  FILTROS_DE_CANJE,
  formatearPlazo,
  hoyEnArgentina,
  mensajeDeCanjeAceptado,
  mensajeDeOferta,
  nombreDeEstadoDeCanje,
  nombreDeMotivoDeCierre,
  sumarDias,
} from "./textos";

const oferta = {
  numero: 1,
  monto: 450000,
  nota: null,
  plazoHasta: "2026-12-22",
  creadaEn: "2026-12-20T15:00:00Z",
  respuesta: null,
  respondidaEn: null,
};

const canjePanel: CanjePanel = {
  id: "c4",
  numero: "CAN-000004",
  estado: "cotizada",
  modelo: "iphone_13",
  modeloNombre: "iPhone 13",
  almacenamiento: "128 GB",
  creadaEn: "2026-12-20T14:00:00Z",
  actualizadaEn: "2026-12-20T15:00:00Z",
  ofertaVigente: oferta,
  plazoFinalizado: false,
  porcentajeBateria: 87,
  imei: "356938035643809",
  sinHistorialDePiezas: false,
  comentario: null,
  celularInteresId: null,
  celularInteresNombre: null,
  imagenes: [],
  ofertas: [oferta],
  motivoCierre: null,
  cerradaEn: null,
  canceladaEn: null,
  notaCierre: null,
  cliente: { cuentaClienteId: "cc1", clienteId: null, nombre: "Ana Pérez", telefono: "3498 123456" },
};

const normalizar = (texto: string) => texto.replace(/\s/g, " ");

describe("fechas", () => {
  it("formatea el plazo sin correrse un día por la zona horaria", () => {
    expect(formatearPlazo("2026-12-22")).toBe("22 dic 2026");
  });

  it("calcula el día de hoy en Argentina", () => {
    expect(hoyEnArgentina(new Date("2026-12-21T02:59:00Z"))).toBe("2026-12-20");
    expect(hoyEnArgentina(new Date("2026-12-21T03:00:00Z"))).toBe("2026-12-21");
  });

  it("suma días cruzando el año", () => {
    expect(sumarDias("2026-12-30", 3)).toBe("2027-01-02");
    expect(sumarDias("2026-12-20", 0)).toBe("2026-12-20");
  });
});

describe("nombres", () => {
  it("traduce estados y motivos y deja tal cual uno desconocido", () => {
    expect(nombreDeEstadoDeCanje("cotizada")).toBe("Cotizada");
    expect(nombreDeEstadoDeCanje("otro")).toBe("otro");
    expect(nombreDeMotivoDeCierre("sin_acuerdo")).toBe("Sin acuerdo");
    expect(nombreDeMotivoDeCierre("concretada")).toBe("Concretada");
  });

  it("los filtros empiezan por Activas y terminan en Todas", () => {
    expect(FILTROS_DE_CANJE[0]).toEqual({ valor: "activas", nombre: "Activas" });
    expect(FILTROS_DE_CANJE.at(-1)).toEqual({ valor: "", nombre: "Todas" });
    expect(FILTROS_DE_CANJE.map((f) => f.valor)).toContain("plazo_finalizado");
  });
});

describe("mensajeDeOferta", () => {
  it("arma el mensaje de WhatsApp con el monto, el plazo y el enlace", () => {
    expect(normalizar(mensajeDeOferta(canjePanel, "https://punto.ios/mi-cuenta?pestana=canjes"))).toBe(
      "Hola Ana, te escribimos de Punto iOS por tu solicitud de canje CAN-000004. Por tu iPhone 13 128 GB te ofrecemos $ 450.000,00, válido hasta el 22 dic 2026. Podés aceptarla o rechazarla desde Mi cuenta, en Canjes: https://punto.ios/mi-cuenta?pestana=canjes",
    );
  });
});

describe("mensajeDeCanjeAceptado", () => {
  it("lleva el monto aceptado, el equipo y el número de la solicitud", () => {
    expect(normalizar(mensajeDeCanjeAceptado(canjePanel))).toBe(
      "Hola, acepté la oferta de $ 450.000,00 por mi iPhone 13 128 GB (solicitud CAN-000004). Quiero coordinar la entrega.",
    );
  });
});
