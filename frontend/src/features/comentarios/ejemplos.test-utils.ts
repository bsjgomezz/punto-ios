import type { Comentario, ComentarioDelLocal, MisComentarios } from "./api";

/* Comentarios de mentira, solo para las pruebas (unitarias y de Playwright): nunca se importan desde una pantalla. */

export const comentarioDeEjemplo = (cambios: Partial<Comentario> = {}): Comentario => ({
  id: "c1",
  nombre: "Prueba P.",
  estrellas: 5,
  texto: "Texto de prueba número uno.",
  mes: "2026-12",
  motivo: "reparacion",
  equipo: "iPhone 13",
  ...cambios,
});

export const variosComentarios = (cantidad: number, desde = 1): Comentario[] =>
  Array.from({ length: cantidad }, (_, i) =>
    comentarioDeEjemplo({ id: `c${desde + i}`, nombre: `Prueba ${desde + i}`, texto: `Texto de prueba ${desde + i}.` }),
  );

export const paginaDe = <T,>(items: T[], page = 1, totalPages = 1, pageSize = 12) => ({
  items,
  page,
  pageSize,
  totalCount: totalPages > 1 ? totalPages * pageSize : items.length,
  totalPages,
});

export const misComentariosDeEjemplo = (cambios: Partial<MisComentarios> = {}): MisComentarios => ({
  nombrePublico: "Ana P.",
  paraComentar: [
    { tipo: "reparacion", id: "rep-77", titulo: "Reparación · iPhone X", fecha: "2026-05-06T18:00:00Z", numero: 77 },
    { tipo: "pedido", id: "p12", titulo: "Funda de silicona", fecha: "2026-12-05T15:00:00Z", numero: null },
    { tipo: "venta", id: "v5", titulo: "Cargador 20 W", fecha: "2026-11-20T15:00:00Z", numero: null },
  ],
  hechos: [],
  ...cambios,
});

export const delLocalDeEjemplo = (cambios: Partial<ComentarioDelLocal> = {}): ComentarioDelLocal => ({
  id: "c1",
  nombre: "Prueba P.",
  estrellas: 4,
  texto: "Texto de prueba para el local.",
  fecha: "2026-12-22T15:00:00Z",
  motivo: "reparacion",
  equipo: "iPhone 13",
  referencia: { tipo: "reparacion", id: "rep-1", numero: "1042" },
  estado: "visible",
  borradoPor: null,
  borradoEn: null,
  ...cambios,
});
