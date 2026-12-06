import Link from "next/link";
import type { AccesorioPublico } from "./api";
import { urlDeFotoDeAccesorio } from "./api";
import { precioDeTarjeta, textoAlternativoDeFoto, textoDeDisponibilidad } from "./accesorio";

/** Accesorios de la primera fila (en escritorio ancho, hasta 5 columnas): su foto se carga enseguida; el resto, al acercarse. */
export const FOTOS_SIN_DEMORA = 5;

/**
 * Tarjeta de la tienda: foto cuadrada, tipo en pequeño, nombre, precio ("desde" si las variantes cuestan distinto) y
 * disponibilidad con su color. El link del nombre se estira sobre toda la tarjeta.
 */
export function TarjetaAccesorio({ accesorio, indice }: { accesorio: AccesorioPublico; indice: number }) {
  const portada = accesorio.fotos[0];
  const precio = precioDeTarjeta(accesorio);

  return (
    <article className="cat-tarjeta tie-tarjeta" data-disponibilidad={accesorio.disponibilidad}>
      <div className="cat-tarjeta-foto tie-tarjeta-foto">
        {portada ? (
          // eslint-disable-next-line @next/next/no-img-element -- foto pública del backend, sin optimizador de imágenes
          <img
            src={urlDeFotoDeAccesorio(accesorio.id, portada.id)}
            alt={textoAlternativoDeFoto(accesorio.nombre, 0, accesorio.fotos.length)}
            loading={indice < FOTOS_SIN_DEMORA ? "eager" : "lazy"}
            decoding="async"
          />
        ) : (
          <span className="cat-foto-vacia">Sin foto</span>
        )}
      </div>

      <div className="cat-tarjeta-cuerpo">
        <p className="tie-tipo">{accesorio.tipoNombre}</p>
        <h2 className="cat-tarjeta-nombre tie-tarjeta-nombre">
          <Link href={`/tienda/${encodeURIComponent(accesorio.id)}`} className="cat-tarjeta-enlace">
            {accesorio.nombre}
          </Link>
        </h2>
        <div className="tie-tarjeta-pie">
          <p className="cat-precio tie-precio">
            {precio.desde && <span className="tie-desde">desde </span>}
            {precio.monto}
          </p>
          <p className="tie-disponibilidad" data-disponibilidad={accesorio.disponibilidad}>
            {textoDeDisponibilidad(accesorio.disponibilidad)}
          </p>
        </div>
      </div>
    </article>
  );
}

/** Lugar de una tarjeta mientras carga la tienda: misma forma, sin contenido. */
export function TarjetaAccesorioEsqueleto() {
  return (
    <div className="cat-tarjeta tie-tarjeta cat-esqueleto" aria-hidden="true">
      <div className="cat-tarjeta-foto tie-tarjeta-foto" />
      <div className="cat-tarjeta-cuerpo">
        <span className="cat-esqueleto-linea" data-ancho="40" />
        <span className="cat-esqueleto-linea" data-ancho="80" data-alto="nombre" />
        <div className="tie-tarjeta-pie">
          <span className="cat-esqueleto-linea" data-ancho="55" data-alto="precio" />
          <span className="cat-esqueleto-linea" data-ancho="50" />
        </div>
      </div>
    </div>
  );
}
