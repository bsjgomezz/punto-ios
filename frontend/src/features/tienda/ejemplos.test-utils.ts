import type { AccesorioPublico, AccesorioPublicoDetalle, VariantePublica } from "./api";

/** Accesorio de ejemplo para las pruebas de la tienda. */
export function accesorioDeEjemplo(cambios: Partial<AccesorioPublico> = {}): AccesorioPublico {
  return {
    id: "0195b000-0000-7000-8000-000000000001",
    tipo: "funda",
    tipoNombre: "Funda",
    nombre: "Funda de silicona MagSafe",
    marca: "Apple",
    modelosCompatibles: ["iPhone 15"],
    fotos: [{ id: "0195b000-0000-7000-8000-0000000000f1" }, { id: "0195b000-0000-7000-8000-0000000000f2" }],
    precioDesde: 25000,
    precioHasta: 25000,
    disponibilidad: "disponible",
    ...cambios,
  };
}

export function varianteDeEjemplo(cambios: Partial<VariantePublica> = {}): VariantePublica {
  const disponibilidad = cambios.disponibilidad ?? "disponible";
  return {
    id: "v1",
    nombre: "Negro",
    precio: 25000,
    disponibilidad,
    cantidadMaxima: disponibilidad === "sin_stock" ? 0 : disponibilidad === "ultimas_unidades" ? 2 : 10,
    ...cambios,
  };
}

export function detalleDeEjemplo(cambios: Partial<AccesorioPublicoDetalle> = {}): AccesorioPublicoDetalle {
  return {
    ...accesorioDeEjemplo(),
    descripcion: "Silicona suave al tacto, con imanes para MagSafe.",
    variantes: [
      varianteDeEjemplo({ id: "v1", nombre: "iPhone 15 · Negro", precio: 25000, disponibilidad: "disponible" }),
      varianteDeEjemplo({ id: "v2", nombre: "iPhone 15 · Lila", precio: 27000, disponibilidad: "ultimas_unidades" }),
      varianteDeEjemplo({ id: "v3", nombre: "iPhone 15 · Verde", precio: 25000, disponibilidad: "sin_stock" }),
    ],
    precioHasta: 27000,
    ...cambios,
  };
}

export const json = (cuerpo: unknown, status = 200) => new Response(JSON.stringify(cuerpo), { status });
