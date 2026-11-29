import type { EquipoPublico } from "./api";

/** Equipo de ejemplo para las pruebas del catálogo. */
export function equipoDeEjemplo(cambios: Partial<EquipoPublico> = {}): EquipoPublico {
  return {
    id: "0195a000-0000-7000-8000-000000000001",
    marca: "Apple",
    modelo: "iPhone 13",
    almacenamiento: "128 GB",
    color: "Azul",
    estadoFisico: { codigo: "muy_bueno", nombre: "Muy bueno" },
    saludBateria: 92,
    defectos: null,
    precioVenta: 850000,
    estado: "disponible",
    fotoIds: ["0195a000-0000-7000-8000-0000000000f1", "0195a000-0000-7000-8000-0000000000f2"],
    ...cambios,
  };
}

export const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
