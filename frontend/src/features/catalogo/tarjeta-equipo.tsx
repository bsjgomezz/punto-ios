"use client";

import Link from "next/link";
import { AvisoDeAgregado, BotonAgregarEquipo, useAgregarEquipo } from "./agregar-equipo";
import type { EquipoPublico } from "./api";
import { urlDeFoto } from "./api";
import { BotonWhatsApp } from "./boton-whatsapp";
import {
  detalleCorto,
  formatearPrecio,
  linkDeWhatsApp,
  nombreCompleto,
  nombreDelEquipo,
  textoAlternativoDeFoto,
} from "./equipo";
import { DatoDeBateria, EscalaDeEstado } from "./indicadores";

/** Equipos de la primera fila (en escritorio ancho, hasta 6 columnas): su foto se carga enseguida; el resto, al acercarse. */
export const FOTOS_SIN_DEMORA = 6;

/**
 * Tarjeta del catálogo. Toda la tarjeta lleva a la ficha (el link del nombre se estira sobre ella); "Agregar al carrito" y
 * el botón de WhatsApp van aparte, encima, para no anidar links. Un reservado muestra la etiqueta y el precio, sin botones.
 * `retrasoBateriaMs`: retraso de la animación del glifo de batería, o null para mostrarlo ya lleno.
 */
export function TarjetaEquipo({
  equipo,
  indice,
  retrasoBateriaMs = null,
}: {
  equipo: EquipoPublico;
  indice: number;
  retrasoBateriaMs?: number | null;
}) {
  const reservado = equipo.estado === "reservado";
  const portada = equipo.fotoIds[0];
  const completo = nombreCompleto(equipo);
  const whatsapp = reservado ? null : linkDeWhatsApp(equipo);
  const compra = useAgregarEquipo(equipo);

  return (
    <article className="cat-tarjeta" data-estado={equipo.estado}>
      <div className="cat-tarjeta-foto">
        {portada ? (
          // eslint-disable-next-line @next/next/no-img-element -- foto pública del backend, sin optimizador de imágenes
          <img
            src={urlDeFoto(equipo.id, portada)}
            alt={textoAlternativoDeFoto(equipo, 0, equipo.fotoIds.length)}
            loading={indice < FOTOS_SIN_DEMORA ? "eager" : "lazy"}
            decoding="async"
          />
        ) : (
          <span className="cat-foto-vacia">Sin foto</span>
        )}
        {reservado && <span className="cat-pill-reservado">Reservado</span>}
      </div>

      <div className="cat-tarjeta-cuerpo">
        <h2 className="cat-tarjeta-nombre">
          <Link href={`/equipos/${encodeURIComponent(equipo.id)}`} className="cat-tarjeta-enlace">
            {nombreDelEquipo(equipo)}{" "}
            <span className="sr-only">{completo.slice(nombreDelEquipo(equipo).length).trim()}</span>
          </Link>
        </h2>
        <p className="cat-tarjeta-detalle">{detalleCorto(equipo)}</p>

        <div className="cat-tarjeta-estado">
          <EscalaDeEstado codigo={equipo.estadoFisico.codigo} nombre={equipo.estadoFisico.nombre} />
          {equipo.saludBateria !== null && <DatoDeBateria porcentaje={equipo.saludBateria} retrasoMs={retrasoBateriaMs} />}
        </div>

        <div className="cat-tarjeta-pie">
          <p className="cat-precio">
            {equipo.precioVenta === null ? "Consultá el precio" : formatearPrecio(equipo.precioVenta)}
          </p>
          <BotonAgregarEquipo equipo={equipo} estado={compra} />
          {whatsapp && (
            <BotonWhatsApp href={whatsapp} texto="Consultar" etiqueta={`Consultar por WhatsApp por ${completo}`} />
          )}
        </div>
        <AvisoDeAgregado estado={compra} />
        {reservado && <p className="cat-nota-reservado">Reservado — consultá por otros equipos</p>}
      </div>
    </article>
  );
}

/** Lugar de una tarjeta mientras carga el catálogo: misma forma, sin contenido. */
export function TarjetaEsqueleto() {
  return (
    <div className="cat-tarjeta cat-esqueleto" aria-hidden="true">
      <div className="cat-tarjeta-foto" />
      <div className="cat-tarjeta-cuerpo">
        <span className="cat-esqueleto-linea" data-ancho="70" data-alto="nombre" />
        <span className="cat-esqueleto-linea" data-ancho="40" />
        <span className="cat-esqueleto-linea" data-ancho="80" />
        <span className="cat-esqueleto-linea" data-ancho="40" data-solo-angosta="" />
        <div className="cat-tarjeta-pie">
          <span className="cat-esqueleto-linea" data-ancho="55" data-alto="precio" />
          <span className="cat-esqueleto-linea" data-alto="boton" />
          <span className="cat-esqueleto-linea" data-alto="boton" />
        </div>
      </div>
    </div>
  );
}
