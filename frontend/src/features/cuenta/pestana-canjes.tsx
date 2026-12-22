"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import {
  aceptarOferta,
  cancelarMiCanje,
  codigoDeError,
  listarMisCanjes,
  obtenerImagenDeMiCanje,
  obtenerMiCanje,
  rechazarOferta,
  type Canje,
  type CanjeResumen,
  type OfertaDeCanje,
} from "@/features/canjes/api";
import { ImagenPrivada } from "@/features/canjes/imagen-privada";
import { formatearPlazo, mensajeDeCanjeAceptado, nombreDeEstadoDeCanje } from "@/features/canjes/textos";
import { formatearMonto } from "@/features/reparaciones/api";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { DialogoConfirmacion } from "./dialogo-confirmacion";
// En este orden: el tamaño de los botones del bloque destacado (canje.css) pisa el del botón de WhatsApp (catalogo.css).
import "@/features/catalogo/catalogo.css";
import "@/features/canjes/canje.css";

/** Copy obligatorio del Plan canje, siempre junto a las fotos. */
const AVISO_FOTOS =
  'Si el dispositivo de las fotos no es el mismo al momento de la compra o se ocultan los "detalles" del mismo, el precio puede variar considerablemente';

/** Los 409 al responder o cancelar: se explican y la solicitud se vuelve a leer. */
const MENSAJES_DE_CONFLICTO: Record<string, string> = {
  oferta_desactualizada: "La oferta cambió. Te mostramos la nueva.",
  plazo_finalizado: "El plazo de esta oferta terminó. Escribinos por WhatsApp si te sigue interesando.",
  transicion_invalida: "Esta solicitud cambió mientras tanto. Actualizala y probá de nuevo.",
};

/** La línea que explica el estado de la solicitud al cliente. */
export function descripcionDeCanje(canje: Canje): string {
  switch (canje.estado) {
    case "nueva":
      return "Recibimos tu solicitud. Estamos revisando los datos para mandarte una oferta.";
    case "cotizada":
      if (canje.plazoFinalizado || !canje.ofertaVigente) {
        return "El plazo de la oferta terminó. Escribinos por WhatsApp si te sigue interesando.";
      }
      return `Te ofrecemos ${formatearMonto(canje.ofertaVigente.monto)} por tu iPhone. La oferta vale hasta el ${formatearPlazo(canje.ofertaVigente.plazoHasta)}.`;
    case "aceptada":
      return "Aceptaste la oferta. Escribinos por WhatsApp para coordinar el canje.";
    case "rechazada":
      return "Rechazaste la oferta.";
    case "cerrada":
      return canje.motivoCierre === "concretada" ? "Canje concretado." : "Cerramos la solicitud.";
    case "cancelada":
      return "Cancelaste la solicitud.";
  }
}

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });

function fecha(iso: string | null): string | null {
  if (!iso) return null;
  const valor = new Date(iso);
  return Number.isNaN(valor.getTime()) ? null : formatoFecha.format(valor);
}

function ChipDeEstado({ estado }: { estado: string }) {
  return (
    <span className="estado-chip canje-estado" data-estado={estado}>
      {nombreDeEstadoDeCanje(estado)}
    </span>
  );
}

type EstadoLista =
  | { tipo: "cargando" }
  | { tipo: "error" }
  | {
      tipo: "listo";
      canjes: CanjeResumen[];
      pagina: number;
      totalPaginas: number;
    };

/** Pestaña "Canjes" de Mi cuenta: las solicitudes del Plan canje, la más nueva primero; al abrir una, su detalle. */
export function PestanaCanjes({ obtenerToken }: { obtenerToken: () => Promise<string> }) {
  const [lista, setLista] = useState<EstadoLista>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  const [cargandoMas, setCargandoMas] = useState(false);
  const [errorMas, setErrorMas] = useState(false);
  const [abierto, setAbierto] = useState<string | null>(null);
  const [volverA, setVolverA] = useState<string | null>(null);

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => listarMisCanjes(token, 1, control.signal))
      .then(
        (pagina) => {
          if (!control.signal.aborted) {
            setLista({
              tipo: "listo",
              canjes: pagina.items,
              pagina: pagina.page,
              totalPaginas: pagina.totalPages,
            });
          }
        },
        () => {
          if (!control.signal.aborted) setLista({ tipo: "error" });
        },
      );
    return () => control.abort();
  }, [obtenerToken, intento]);

  // Al volver del detalle, el foco vuelve a la fila que se abrió.
  useEffect(() => {
    if (!abierto && volverA) document.getElementById(`cuenta-canje-${volverA}`)?.focus();
  }, [abierto, volverA]);

  async function verMas() {
    if (lista.tipo !== "listo" || cargandoMas) return;
    setCargandoMas(true);
    setErrorMas(false);
    try {
      const pagina = await listarMisCanjes(await obtenerToken(), lista.pagina + 1);
      setLista((previa) =>
        previa.tipo === "listo"
          ? {
              tipo: "listo",
              canjes: [...previa.canjes, ...pagina.items.filter((c) => !previa.canjes.some((d) => d.id === c.id))],
              pagina: pagina.page,
              totalPaginas: pagina.totalPages,
            }
          : previa,
      );
    } catch {
      setErrorMas(true);
    } finally {
      setCargandoMas(false);
    }
  }

  /** El detalle cambió (respuesta, cancelación o recarga): la fila se actualiza sin volver a pedir la lista. */
  function actualizarResumen(canje: Canje) {
    setLista((previa) =>
      previa.tipo === "listo"
        ? {
            ...previa,
            canjes: previa.canjes.map((c) =>
              c.id === canje.id
                ? {
                    ...c,
                    estado: canje.estado,
                    ofertaVigente: canje.ofertaVigente,
                    plazoFinalizado: canje.plazoFinalizado,
                  }
                : c,
            ),
          }
        : previa,
    );
  }

  if (abierto) {
    return (
      <DetalleDeCanje
        id={abierto}
        obtenerToken={obtenerToken}
        onVolver={() => {
          setVolverA(abierto);
          setAbierto(null);
        }}
        onCambio={actualizarResumen}
      />
    );
  }

  if (lista.tipo === "cargando") {
    return (
      <p className="cuenta-texto" role="status">
        Cargando tus canjes…
      </p>
    );
  }

  if (lista.tipo === "error") {
    return (
      <>
        <p className="form-error cuenta-error-carga" role="alert">
          No pudimos cargar tus canjes. Verificá tu conexión e intentá de nuevo.
        </p>
        <p className="hero-actions">
          <button
            type="button"
            className="btn"
            onClick={() => {
              setLista({ tipo: "cargando" });
              setIntento((n) => n + 1);
            }}
          >
            Reintentar
          </button>
        </p>
      </>
    );
  }

  if (lista.canjes.length === 0) {
    return (
      <div className="cuenta-vacio">
        <p className="cuenta-vacio-titulo">Todavía no pediste canjes.</p>
        <p className="cuenta-texto">Entregá tu iPhone usado como parte de pago de uno de la tienda.</p>
        <Link href="/plan-canje" className="cuenta-enlace">
          Ver el Plan canje
        </Link>
      </div>
    );
  }

  return (
    <section className="cuenta-compras" aria-labelledby="cuenta-canjes-titulo">
      <h2 id="cuenta-canjes-titulo" className="cuenta-seccion-titulo">
        Tus solicitudes de canje
      </h2>
      <ul className="cuenta-compras-lista">
        {lista.canjes.map((canje) => (
          <li key={canje.id}>
            <button
              type="button"
              id={`cuenta-canje-${canje.id}`}
              className="cuenta-compra"
              onClick={() => {
                setVolverA(null);
                setAbierto(canje.id);
              }}
            >
              <span className="cuenta-compra-principal">
                <span className="cuenta-compra-numero">{canje.numero}</span>
                <span className="cuenta-compra-fecha">{fecha(canje.creadaEn)}</span>
              </span>
              <ChipDeEstado estado={canje.estado} />
              <span className="cuenta-compra-entrega">
                {canje.modeloNombre} {canje.almacenamiento}
                {canje.plazoFinalizado ? " · Plazo finalizado" : ""}
              </span>
              <span className="cuenta-compra-total">
                {canje.ofertaVigente ? formatearMonto(canje.ofertaVigente.monto) : null}
              </span>
            </button>
          </li>
        ))}
      </ul>
      {lista.pagina < lista.totalPaginas && (
        <p className="hero-actions">
          <button type="button" className="btn btn-quiet" onClick={verMas} disabled={cargandoMas}>
            {cargandoMas ? "Cargando…" : "Ver más"}
          </button>
        </p>
      )}
      {errorMas && (
        <p className="form-error" role="alert">
          No pudimos cargar más canjes. Probá de nuevo.
        </p>
      )}
    </section>
  );
}

function ImagenDelCanje({
  canjeId,
  imagenId,
  alt,
  obtenerToken,
}: {
  canjeId: string;
  imagenId: string;
  alt: string;
  obtenerToken: () => Promise<string>;
}) {
  const cargar = useCallback(
    async (signal: AbortSignal) => obtenerImagenDeMiCanje(await obtenerToken(), canjeId, imagenId, signal),
    [obtenerToken, canjeId, imagenId],
  );
  return <ImagenPrivada cargar={cargar} alt={alt} ampliable />;
}

function textoDeRespuesta(oferta: OfertaDeCanje): string {
  if (oferta.respuesta === "aceptada") return "Aceptada";
  if (oferta.respuesta === "rechazada") return "Rechazada";
  return "Sin respuesta";
}

/** Oferta aceptada: lo que más se tiene que ver es cómo seguir, porque muchos clientes no leen el texto. */
function CoordinarCanje({ canje }: { canje: Canje }) {
  const whatsapp = linkDeWhatsApp(mensajeDeCanjeAceptado(canje));
  const oferta = canje.ofertaVigente ? formatearMonto(canje.ofertaVigente.monto) : "la oferta";
  return (
    <div className="cat-aviso cj-exito">
      <div className="cj-destino">
        <p className="cj-destino-titulo">Coordiná tu canje</p>
        <p>{`Aceptaste ${oferta} por tu ${canje.modeloNombre} ${canje.almacenamiento}. Solicitud ${canje.numero}.`}</p>
        {whatsapp && (
          <div className="cj-acciones">
            <BotonWhatsApp
              href={whatsapp}
              texto="Coordinar por WhatsApp"
              etiqueta={`Coordinar por WhatsApp la solicitud ${canje.numero}`}
              grande
            />
          </div>
        )}
      </div>
    </div>
  );
}

type EstadoDetalle = { tipo: "cargando" } | { tipo: "error"; noExiste: boolean } | { tipo: "listo"; canje: Canje };

type Accion = "aceptar" | "rechazar" | "cancelar";

function DetalleDeCanje({
  id,
  obtenerToken,
  onVolver,
  onCambio,
}: {
  id: string;
  obtenerToken: () => Promise<string>;
  onVolver: () => void;
  onCambio: (canje: Canje) => void;
}) {
  const [estado, setEstado] = useState<EstadoDetalle>({ tipo: "cargando" });
  const [intento, setIntento] = useState(0);
  const [confirmando, setConfirmando] = useState<Accion | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const titulo = useRef<HTMLHeadingElement>(null);
  const onCambioRef = useRef(onCambio);
  useEffect(() => {
    onCambioRef.current = onCambio;
  }, [onCambio]);

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerMiCanje(token, id, control.signal))
      .then(
        (canje) => {
          if (control.signal.aborted) return;
          setEstado({ tipo: "listo", canje });
          onCambioRef.current(canje);
        },
        (e: unknown) => {
          if (!control.signal.aborted) {
            setEstado({
              tipo: "error",
              noExiste: codigoDeError(e) === "canje_inexistente",
            });
          }
        },
      );
    return () => control.abort();
  }, [obtenerToken, id, intento]);

  const listo = estado.tipo === "listo";
  useEffect(() => {
    if (listo) titulo.current?.focus();
  }, [listo]);

  async function confirmar() {
    if (estado.tipo !== "listo" || !confirmando || guardando) return;
    const { canje } = estado;
    setGuardando(true);
    setError(null);
    try {
      const token = await obtenerToken();
      const numero = canje.ofertaVigente?.numero ?? 0;
      const actualizado =
        confirmando === "aceptar"
          ? await aceptarOferta(token, canje.id, numero)
          : confirmando === "rechazar"
            ? await rechazarOferta(token, canje.id, numero)
            : await cancelarMiCanje(token, canje.id);
      setEstado({ tipo: "listo", canje: actualizado });
      onCambio(actualizado);
      setConfirmando(null);
    } catch (e) {
      setConfirmando(null);
      const mensaje = MENSAJES_DE_CONFLICTO[codigoDeError(e) ?? ""];
      if (mensaje) {
        setError(mensaje);
        setIntento((n) => n + 1);
      } else {
        setError("No pudimos guardar tu respuesta. Verificá tu conexión e intentá de nuevo.");
      }
    } finally {
      setGuardando(false);
    }
  }

  const volver = (
    <button type="button" className="btn btn-quiet btn-small cuenta-compra-volver" onClick={onVolver}>
      Volver a mis canjes
    </button>
  );

  if (estado.tipo === "cargando") {
    return (
      <>
        {volver}
        <p className="cuenta-texto" role="status">
          Cargando la solicitud…
        </p>
      </>
    );
  }

  if (estado.tipo === "error") {
    return (
      <>
        {volver}
        <p className="form-error cuenta-error-carga" role="alert">
          {estado.noExiste
            ? "No encontramos esa solicitud."
            : "No pudimos cargar la solicitud. Verificá tu conexión e intentá de nuevo."}
        </p>
        {!estado.noExiste && (
          <p className="hero-actions">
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
          </p>
        )}
      </>
    );
  }

  const { canje } = estado;
  const vigente = canje.ofertaVigente;
  const cotizada = canje.estado === "cotizada" && vigente !== null;
  const puedeAceptar = cotizada && !canje.plazoFinalizado;
  const aceptada = canje.estado === "aceptada";
  const puedeCancelar = canje.estado === "nueva" || canje.estado === "cotizada";
  const whatsapp = linkDeWhatsApp(`Hola, te escribo por la solicitud de canje ${canje.numero}.`);
  const captura = canje.imagenes.filter((i) => i.tipo === "historial");
  const fotos = canje.imagenes.filter((i) => i.tipo === "foto");
  const anteriores = canje.ofertas.filter((o) => o.numero !== vigente?.numero).sort((a, b) => b.numero - a.numero);

  const datos: [string, string | null][] = [
    ["iPhone que te interesa", canje.celularInteresNombre],
    ["Modelo", canje.modeloNombre],
    ["Almacenamiento", canje.almacenamiento],
    ["Batería", `${canje.porcentajeBateria} %`],
    ["IMEI", canje.imei],
    ["Historial de piezas", canje.sinHistorialDePiezas ? "No te aparecía la sección" : null],
    ["Comentario", canje.comentario?.trim() ? canje.comentario : null],
  ];

  const dialogos: Record<Accion, { titulo: string; texto: string; ocupado: string; cuerpo?: string }> = {
    aceptar: {
      titulo: `¿Aceptás la oferta de ${vigente ? formatearMonto(vigente.monto) : ""}?`,
      texto: "Sí, acepto la oferta",
      ocupado: "Aceptando la oferta…",
      cuerpo: "Después escribinos por WhatsApp para coordinar la entrega de tu iPhone y la compra.",
    },
    rechazar: {
      titulo: "¿Rechazás la oferta?",
      texto: "Sí, rechazar",
      ocupado: "Rechazando la oferta…",
    },
    cancelar: {
      titulo: `¿Cancelar la solicitud ${canje.numero}?`,
      texto: "Sí, cancelar la solicitud",
      ocupado: "Cancelando la solicitud…",
    },
  };

  return (
    <article className="cuenta-compra-detalle" aria-labelledby="cuenta-canje-titulo">
      {volver}
      <header className="cuenta-compra-cabecera">
        <h2 id="cuenta-canje-titulo" ref={titulo} tabIndex={-1} className="cuenta-seccion-titulo">
          Solicitud {canje.numero}
        </h2>
        <ChipDeEstado estado={canje.estado} />
      </header>
      <p className="cuenta-compra-descripcion">{descripcionDeCanje(canje)}</p>
      {aceptada && <CoordinarCanje canje={canje} />}

      <dl className="cuenta-compra-datos">
        {datos
          .filter((par): par is [string, string] => par[1] !== null)
          .map(([etiqueta, valor]) => (
            <div key={etiqueta}>
              <dt>{etiqueta}</dt>
              <dd>{valor}</dd>
            </div>
          ))}
      </dl>

      {canje.imagenes.length > 0 && (
        <>
          <ul className="fotos-galeria" aria-label="Imágenes">
            {captura.map((i) => (
              <li key={i.id}>
                <ImagenDelCanje
                  canjeId={canje.id}
                  imagenId={i.id}
                  alt="Captura del historial de piezas"
                  obtenerToken={obtenerToken}
                />
              </li>
            ))}
            {fotos.map((i, indice) => (
              <li key={i.id}>
                <ImagenDelCanje
                  canjeId={canje.id}
                  imagenId={i.id}
                  alt={`Foto ${indice + 1} del equipo`}
                  obtenerToken={obtenerToken}
                />
              </li>
            ))}
          </ul>
          <p className="cuenta-texto">{AVISO_FOTOS}</p>
        </>
      )}

      {canje.ofertas.length > 0 && (
        <ul className="cuenta-compra-items" aria-label="Ofertas">
          {vigente && (
            <li className="cuenta-compra-item">
              <span className="cuenta-compra-item-nombre">
                Oferta {vigente.numero}
                {vigente.nota?.trim() && <span className="cuenta-compra-item-variante">{vigente.nota}</span>}
              </span>
              <span className="cuenta-compra-item-cantidad">
                {vigente.respuesta
                  ? textoDeRespuesta(vigente)
                  : canje.plazoFinalizado
                    ? "Plazo finalizado"
                    : `Válida hasta el ${formatearPlazo(vigente.plazoHasta)}`}
              </span>
              <span className="cuenta-compra-item-subtotal">{formatearMonto(vigente.monto)}</span>
            </li>
          )}
          {anteriores.map((o) => (
            <li key={o.numero} className="cuenta-compra-item">
              <span className="cuenta-compra-item-nombre">
                Oferta {o.numero}
                {o.nota?.trim() && <span className="cuenta-compra-item-variante">{o.nota}</span>}
              </span>
              <span className="cuenta-compra-item-cantidad">{textoDeRespuesta(o)}</span>
              <span className="cuenta-compra-item-subtotal">{formatearMonto(o.monto)}</span>
            </li>
          ))}
        </ul>
      )}

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      {confirmando ? (
        <DialogoConfirmacion
          titulo={dialogos[confirmando].titulo}
          textoConfirmar={dialogos[confirmando].texto}
          ocupado={guardando}
          textoOcupado={dialogos[confirmando].ocupado}
          onConfirmar={confirmar}
          onVolver={() => setConfirmando(null)}
        >
          {dialogos[confirmando].cuerpo ? <p>{dialogos[confirmando].cuerpo}</p> : null}
        </DialogoConfirmacion>
      ) : (
        <div className="cuenta-compra-acciones">
          {puedeAceptar && (
            <button type="button" className="btn" onClick={() => setConfirmando("aceptar")}>
              Aceptar oferta
            </button>
          )}
          {cotizada && (
            <button type="button" className="btn btn-quiet" onClick={() => setConfirmando("rechazar")}>
              Rechazar oferta
            </button>
          )}
          {whatsapp && !aceptada && (
            <BotonWhatsApp
              href={whatsapp}
              texto="Escribinos por WhatsApp"
              etiqueta={`Escribinos por WhatsApp por la solicitud ${canje.numero}`}
            />
          )}
          {puedeCancelar && (
            <button type="button" className="btn btn-quiet" onClick={() => setConfirmando("cancelar")}>
              Cancelar solicitud
            </button>
          )}
        </div>
      )}
    </article>
  );
}
