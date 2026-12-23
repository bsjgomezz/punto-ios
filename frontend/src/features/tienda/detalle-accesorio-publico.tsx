"use client";

import Link from "next/link";
import { useEffect, useId, useState } from "react";
import { ErrorEnLaBarra } from "@/features/catalogo/agregar-equipo";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { formatearPrecio } from "@/features/catalogo/equipo";
import { GaleriaDeFotos } from "@/features/catalogo/galeria";
import { ApiError } from "@/lib/api/client";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { obtenerAccesorio, urlDeFotoDeAccesorio, type AccesorioPublicoDetalle } from "./api";
import { useCarrito } from "./carrito/carrito-provider";
import {
  hayStock,
  topeDeCantidad,
  linkDeConsulta,
  precioDeTarjeta,
  textoAlternativoDeFoto,
  textoDeDisponibilidad,
  varianteInicial,
} from "./accesorio";

type Estado =
  | { tipo: "cargando" }
  | { tipo: "no_disponible" }
  | { tipo: "error" }
  | { tipo: "listo"; accesorio: AccesorioPublicoDetalle };

/**
 * Ficha pública de un accesorio, para compartir: fotos, modelos compatibles, variantes, precio, cantidad y "Agregar al
 * carrito" (S23.10); la consulta por WhatsApp queda como acción secundaria. Va dentro de `CarritoProvider`.
 */
export function DetalleAccesorioPublico({ id }: { id: string }) {
  const [estado, setEstado] = useState<Estado>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    const control = new AbortController();
    obtenerAccesorio(id, control.signal).then(
      (accesorio) => {
        if (!control.signal.aborted) setEstado({ tipo: "listo", accesorio });
      },
      (error: unknown) => {
        if (control.signal.aborted) return;
        setEstado(error instanceof ApiError && error.status === 404 ? { tipo: "no_disponible" } : { tipo: "error" });
      },
    );
    return () => control.abort();
  }, [id, intento]);

  if (estado.tipo === "cargando") {
    return (
      <p className="cat-aviso" role="status">
        Cargando el accesorio…
      </p>
    );
  }

  if (estado.tipo === "no_disponible") {
    return (
      <div className="cat-aviso">
        <h1 className="cat-aviso-titulo">Este accesorio ya no está disponible.</h1>
        <p>Mirá los otros accesorios que tenemos en la tienda.</p>
        <Link href="/tienda" className="btn">
          Ver la tienda
        </Link>
      </div>
    );
  }

  if (estado.tipo === "error") {
    return (
      <div className="cat-aviso" role="alert">
        <p>No pudimos cargar el accesorio. Probá de nuevo en unos minutos.</p>
        <button
          type="button"
          className="btn"
          onClick={() => {
            setEstado({ tipo: "cargando" });
            setIntento((n) => n + 1);
          }}
        >
          Reintentar
        </button>
      </div>
    );
  }

  return <FichaDeAccesorio key={estado.accesorio.id} accesorio={estado.accesorio} />;
}

function Agregado() {
  return (
    <p className="tie-agregado">
      Agregado al carrito.{" "}
      <Link href="/tienda/carrito" className="tie-ver-carrito">
        Ver carrito
      </Link>
    </p>
  );
}

type Aviso = { tipo: "agregado" } | { tipo: "error"; mensaje: string };

function FichaDeAccesorio({ accesorio }: { accesorio: AccesorioPublicoDetalle }) {
  const carrito = useCarrito();
  const idCantidad = useId();
  const [varianteId, setVarianteId] = useState<string | null>(() => varianteInicial(accesorio.variantes)?.id ?? null);
  const [cantidad, setCantidad] = useState(1);
  const [agregando, setAgregando] = useState(false);
  const [aviso, setAviso] = useState<Aviso | null>(null);
  // Next conserva la ficha: al volver del carrito, "Agregado al carrito" ya no viene al caso.
  useAlSalir(() => setAviso(null));
  const variante = accesorio.variantes.find((v) => v.id === varianteId) ?? null;
  const tope = variante ? topeDeCantidad(variante) : 0;
  const sinStock = tope === 0;

  function elegirVariante(id: string) {
    setVarianteId(id);
    setCantidad(1);
    setAviso(null);
  }

  async function agregar() {
    if (!variante || sinStock || agregando) return;
    setAgregando(true);
    setAviso(null);
    const resultado = await carrito.agregar(variante.id, Math.min(cantidad, tope), tope);
    setAgregando(false);
    setAviso(resultado.ok ? { tipo: "agregado" } : { tipo: "error", mensaje: resultado.mensaje });
  }

  const textoAgregar = sinStock ? "Sin stock" : agregando ? "Agregando…" : "Agregar al carrito";
  const botonAgregar = (grande: boolean) => (
    <button
      type="button"
      className="btn tie-agregar"
      data-grande={grande || undefined}
      disabled={sinStock || agregando}
      onClick={agregar}
    >
      {textoAgregar}
    </button>
  );

  // Sin variante elegible (todas sin stock): el precio del producto y su disponibilidad.
  const desde = precioDeTarjeta(accesorio);
  const precio = variante ? formatearPrecio(variante.precio) : desde.monto;
  const prefijo = variante === null && desde.desde ? "desde " : "";
  const disponibilidad = variante?.disponibilidad ?? accesorio.disponibilidad;
  const whatsapp = linkDeConsulta(accesorio.nombre, variante?.nombre ?? null);
  const etiquetaWhatsApp = `Consultar por WhatsApp por ${accesorio.nombre}${variante ? ` (${variante.nombre})` : ""}`;
  const universal = accesorio.modelosCompatibles.length === 0;

  return (
    <article className="cat-detalle tie-detalle">
      <div className="cat-detalle-galeria tie-detalle-galeria">
        <GaleriaDeFotos
          fotoIds={accesorio.fotos.map((f) => f.id)}
          urlDeFoto={(fotoId) => urlDeFotoDeAccesorio(accesorio.id, fotoId)}
          textoAlternativo={(indice, total) => textoAlternativoDeFoto(accesorio.nombre, indice, total)}
          sujeto="del accesorio"
        />
      </div>

      <div className="cat-detalle-info">
        <p className="tie-tipo">{accesorio.tipoNombre}</p>
        <h1 className="cat-detalle-nombre">{accesorio.nombre}</h1>
        {accesorio.marca && <p className="cat-detalle-sub">{accesorio.marca}</p>}

        <ul className="tie-modelos-compatibles" aria-label="Modelos compatibles">
          {universal ? (
            <li className="tie-etiqueta">Universal</li>
          ) : (
            accesorio.modelosCompatibles.map((modelo) => (
              <li key={modelo} className="tie-etiqueta">
                {modelo}
              </li>
            ))
          )}
        </ul>

        {accesorio.descripcion && (
          <section className="cat-seccion tie-descripcion" aria-labelledby="tie-titulo-descripcion">
            <h2 id="tie-titulo-descripcion" className="cat-grupo-titulo">
              Descripción
            </h2>
            <p className="cat-grupo cat-grupo-texto">{accesorio.descripcion}</p>
          </section>
        )}

        {accesorio.variantes.length > 0 && (
          <fieldset className="tie-variantes">
            <legend className="cat-grupo-titulo tie-variantes-titulo">Elegí la opción</legend>
            <div className="tie-segmentos">
              {accesorio.variantes.map((v) => {
                const sinStock = !hayStock(v.disponibilidad);
                return (
                  <label key={v.id} className="tie-segmento" data-sin-stock={sinStock || undefined}>
                    <input
                      type="radio"
                      name={`variante-${accesorio.id}`}
                      value={v.id}
                      checked={v.id === varianteId}
                      disabled={sinStock}
                      onChange={() => elegirVariante(v.id)}
                    />
                    <span className="tie-segmento-nombre">{v.nombre}</span>
                    {sinStock && <span className="tie-segmento-nota">Sin stock</span>}
                  </label>
                );
              })}
            </div>
          </fieldset>
        )}

        <p className="cat-detalle-precio tie-detalle-precio" aria-live="polite">
          {prefijo && <span className="tie-desde">{prefijo}</span>}
          {precio}
        </p>
        <p className="tie-disponibilidad tie-detalle-disponibilidad" data-disponibilidad={disponibilidad}>
          {textoDeDisponibilidad(disponibilidad)}
        </p>

        {!sinStock && (
          <div className="tie-cantidad">
            <label htmlFor={idCantidad}>Cantidad</label>
            <select
              id={idCantidad}
              value={Math.min(cantidad, tope)}
              onChange={(evento) => {
                setCantidad(Number(evento.target.value));
                setAviso(null);
              }}
            >
              {Array.from({ length: tope }, (_, i) => i + 1).map((n) => (
                <option key={n} value={n}>
                  {n}
                </option>
              ))}
            </select>
          </div>
        )}

        {/* Botón principal en escritorio; en el celular va en la barra de abajo. */}
        <div className="cat-detalle-cta tie-cta">
          {botonAgregar(true)}
          {whatsapp && <BotonWhatsApp href={whatsapp} texto="Consultar por WhatsApp" etiqueta={etiquetaWhatsApp} />}
        </div>

        <div className="tie-aviso-carrito" role="status">
          {aviso?.tipo === "agregado" && (
            <div className="tie-solo-en-pagina">
              <Agregado />
            </div>
          )}
          {aviso?.tipo === "error" && <p className="form-error tie-solo-en-pagina">{aviso.mensaje}</p>}
        </div>
      </div>

      <div className="cat-barra-movil">
        <ErrorEnLaBarra mensaje={aviso?.tipo === "error" ? aviso.mensaje : null}>
          {aviso?.tipo === "agregado" && <Agregado />}
        </ErrorEnLaBarra>
        <p className="cat-barra-precio">
          {prefijo && <span className="tie-desde">{prefijo}</span>}
          {precio}
        </p>
        <div className="tie-barra-acciones">
          {botonAgregar(false)}
          {whatsapp && (
            <span className="tie-barra-whatsapp">
              <BotonWhatsApp href={whatsapp} texto="" etiqueta={etiquetaWhatsApp} />
            </span>
          )}
        </div>
      </div>
    </article>
  );
}
