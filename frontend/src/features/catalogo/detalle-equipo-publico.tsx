"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { ApiError } from "@/lib/api/client";
import { AvisoDeAgregado, BotonAgregarEquipo, ErrorEnLaBarra, useAgregarEquipo } from "./agregar-equipo";
import { obtenerEquipo, type EquipoPublico } from "./api";
import { BotonWhatsApp } from "./boton-whatsapp";
import { detalleCorto, esDeApple, formatearPrecio, linkDeWhatsApp, nombreCompleto, nombreDelEquipo } from "./equipo";
import { Galeria } from "./galeria";
import { CondicionDeBateria, EscalaDeEstadoCompleta } from "./indicadores";
// El acceso al Plan canje de la ficha (y que se vea también en el celular) tiene su estilo ahí.
import "@/features/canjes/canje.css";

type Estado =
  | { tipo: "cargando" }
  | { tipo: "no_disponible" }
  | { tipo: "error" }
  | { tipo: "listo"; equipo: EquipoPublico };

/** Ficha pública de un equipo, para compartir: fotos, especificaciones, batería, detalles, precio, compra y contacto. */
export function DetalleEquipoPublico({ id }: { id: string }) {
  const [estado, setEstado] = useState<Estado>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);

  useEffect(() => {
    const control = new AbortController();
    obtenerEquipo(id, control.signal).then(
      (equipo) => {
        if (!control.signal.aborted) setEstado({ tipo: "listo", equipo });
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
        Cargando el equipo…
      </p>
    );
  }

  if (estado.tipo === "no_disponible") {
    return (
      <div className="cat-aviso">
        <h1 className="cat-aviso-titulo">Este equipo ya no está disponible.</h1>
        <p>Mirá los otros equipos que tenemos en el catálogo.</p>
        <Link href="/" className="btn">
          Ver el catálogo
        </Link>
      </div>
    );
  }

  if (estado.tipo === "error") {
    return (
      <div className="cat-aviso" role="alert">
        <p>No pudimos cargar el equipo. Probá de nuevo en unos minutos.</p>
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

  return <FichaPublica equipo={estado.equipo} />;
}

function FichaPublica({ equipo }: { equipo: EquipoPublico }) {
  const reservado = equipo.estado === "reservado";
  const completo = nombreCompleto(equipo);
  const whatsapp = reservado ? null : linkDeWhatsApp(equipo);
  // Plan canje: un iPhone a la venta se puede pagar en parte con el iPhone usado del cliente.
  const ofreceCanje = !reservado && esDeApple(equipo.marca);
  const precio = equipo.precioVenta === null ? "Consultá el precio" : formatearPrecio(equipo.precioVenta);
  const compra = useAgregarEquipo(equipo);
  const etiquetaWhatsApp = `Consultar por WhatsApp por ${completo}`;

  return (
    <article className="cat-detalle" data-estado={equipo.estado}>
      <div className="cat-detalle-galeria">
        <Galeria equipo={equipo} />
      </div>

      <div className="cat-detalle-info">
        {reservado && <p className="cat-pill-reservado cat-pill-en-linea">Reservado</p>}
        <h1 className="cat-detalle-nombre">{nombreDelEquipo(equipo)}</h1>
        <p className="cat-detalle-sub">{detalleCorto(equipo)}</p>
        <p className="cat-detalle-precio">{precio}</p>

        {reservado ? (
          <p className="cat-nota-reservado">Este equipo está reservado. Consultá por otros equipos del catálogo.</p>
        ) : (
          (compra.visible || whatsapp || ofreceCanje) && (
            <div className={compra.visible ? "cat-detalle-cta tie-cta" : "cat-detalle-cta"}>
              <BotonAgregarEquipo equipo={equipo} estado={compra} grande />
              {whatsapp && (
                <BotonWhatsApp href={whatsapp} texto="Consultar por WhatsApp" etiqueta={etiquetaWhatsApp} grande />
              )}
              {ofreceCanje && (
                <Link href={`/plan-canje?equipo=${encodeURIComponent(equipo.id)}`} className="btn btn-quiet cj-ficha-canje">
                  Entregá tu iPhone como parte de pago
                </Link>
              )}
            </div>
          )
        )}
        <AvisoDeAgregado estado={compra} enFicha />

        <section className="cat-seccion" aria-labelledby="cat-titulo-specs">
          <h2 id="cat-titulo-specs" className="cat-grupo-titulo">
            Especificaciones
          </h2>
          <dl className="cat-grupo">
            <div className="cat-grupo-fila">
              <dt>Modelo</dt>
              <dd className="cat-grupo-valor">{nombreDelEquipo(equipo)}</dd>
            </div>
            <div className="cat-grupo-fila">
              <dt>Almacenamiento</dt>
              <dd className="cat-grupo-valor">{equipo.almacenamiento}</dd>
            </div>
            {equipo.color && (
              <div className="cat-grupo-fila">
                <dt>Color</dt>
                <dd className="cat-grupo-valor">{equipo.color}</dd>
              </div>
            )}
            <div className="cat-grupo-fila cat-grupo-fila-escala">
              <dt>Estado físico</dt>
              <dd className="cat-grupo-valor">{equipo.estadoFisico.nombre}</dd>
              <dd className="cat-grupo-ancho">
                <EscalaDeEstadoCompleta codigo={equipo.estadoFisico.codigo} />
              </dd>
            </div>
          </dl>
        </section>

        {equipo.saludBateria !== null && <CondicionDeBateria porcentaje={equipo.saludBateria} />}

        {equipo.defectos && (
          <section className="cat-seccion" aria-labelledby="cat-titulo-detalles">
            <h2 id="cat-titulo-detalles" className="cat-grupo-titulo">
              Detalles a tener en cuenta
            </h2>
            <p className="cat-grupo cat-grupo-texto">{equipo.defectos}</p>
          </section>
        )}
      </div>

      {(compra.visible || whatsapp) && (
        <div className="cat-barra-movil">
          {compra.visible && (
            <ErrorEnLaBarra
              mensaje={compra.aviso !== null && compra.aviso !== "agregado" ? compra.aviso.error : null}
            />
          )}
          <p className="cat-barra-precio">{precio}</p>
          {compra.visible ? (
            <div className="tie-barra-acciones">
              <BotonAgregarEquipo equipo={equipo} estado={compra} />
              {whatsapp && (
                <span className="tie-barra-whatsapp">
                  <BotonWhatsApp href={whatsapp} texto="" etiqueta={etiquetaWhatsApp} />
                </span>
              )}
            </div>
          ) : (
            whatsapp && <BotonWhatsApp href={whatsapp} texto="Consultar por WhatsApp" etiqueta={etiquetaWhatsApp} />
          )}
        </div>
      )}
    </article>
  );
}
