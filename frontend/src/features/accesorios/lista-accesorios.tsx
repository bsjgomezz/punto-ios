import Link from "next/link";
import { formatearMonto } from "@/features/reparaciones/api";
import { nombreDeEstadoAccesorio, type ProductoResumen } from "./api";
import { MiniaturaAccesorio } from "./miniatura-accesorio";

/** "$ 5.000" o "$ 5.000 a $ 9.000"; sin variantes no hay precio. */
export function rangoDePrecio(desde: number | null, hasta: number | null): string {
  if (desde === null) return "Sin variantes";
  if (hasta === null || hasta === desde) return formatearMonto(desde);
  return `${formatearMonto(desde)} a ${formatearMonto(hasta)}`;
}

/**
 * Filas de accesorios: portada, nombre y marca, tipo, rango de precio, stock total (con la marca "Stock bajo") y estado.
 * Cada fila entera es un solo enlace a la ficha, igual que el listado de celulares.
 */
export function ListaAccesorios({ productos, token }: { productos: ProductoResumen[]; token: string | null }) {
  return (
    <ul className="client-list">
      {productos.map((p) => (
        <li key={p.id}>
          <Link className="orden-row" href={`/accesorios/${p.id}`}>
            {p.portadaFotoId && token ? (
              <MiniaturaAccesorio token={token} productoId={p.id} fotoId={p.portadaFotoId} alt="" />
            ) : (
              <span className="foto-miniatura" aria-hidden="true" />
            )}{" "}
            <span className="orden-row-cuerpo">
              <span className="client-name">
                {p.nombre}
                {p.marca && (
                  <>
                    {" "}
                    <span className="client-meta">· {p.marca}</span>
                  </>
                )}
              </span>{" "}
              <span className="client-meta">
                {p.tipoNombre} · {rangoDePrecio(p.precioDesde, p.precioHasta)} · Stock: {p.stockTotal}
                {p.stockBajo && (
                  <>
                    {" "}
                    <span className="version-borrador">Stock bajo</span>
                  </>
                )}
              </span>
            </span>{" "}
            <span className="estado-chip" data-estado={p.estado}>
              {nombreDeEstadoAccesorio(p.estado)}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
