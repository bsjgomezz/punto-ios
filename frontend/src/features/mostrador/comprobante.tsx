"use client";

import type { ReactNode, Ref } from "react";
import { formatearMonto } from "@/features/reparaciones/api";
import { animacionesActivas } from "@/lib/animaciones";
import { enlaceWhatsApp, fechaYHoraDe, nombreDeMetodo, textoDeGarantia, textoDelComprobante, type VentaDeMostrador } from "./api";

/** Acerca el título del comprobante y le da el foco: en el teléfono puede haber quedado lejos de donde se tocó. */
export function mostrarComprobante(titulo: HTMLHeadingElement | null) {
  titulo?.focus({ preventScroll: true });
  titulo?.scrollIntoView?.({ block: "nearest", behavior: animacionesActivas() ? "smooth" : "auto" });
}

/** Comprobante de una venta, para imprimir o compartir: los celulares con su garantía y los accesorios. */
export function Comprobante({
  venta,
  tituloRef,
  cerrar,
  onAnular,
  children,
}: {
  venta: VentaDeMostrador;
  tituloRef?: Ref<HTMLHeadingElement>;
  /** El botón principal: qué se hace después de verlo. */
  cerrar: { texto: string; onCerrar: () => void };
  /** Sin esto no se ofrece anular. */
  onAnular?: () => void;
  children?: ReactNode;
}) {
  const anulada = venta.estado === "anulada";
  return (
    <section aria-label="Comprobante" className="client-form mostrador-comprobante">
      <h2 ref={tituloRef} tabIndex={-1} className="client-form-title">
        {/* Un solo bloque: el título es flex y, sueltos, cada pedazo se partía por su lado. */}
        <span>
          Comprobante <span className="fin-nowrap">{venta.numero}</span>
          {anulada && (
            <>
              {" "}
              <span className="mostrador-anulada fin-nowrap">· Anulada</span>
            </>
          )}
        </span>
      </h2>
      <p className="client-meta">{fechaYHoraDe(venta.registradaEn)}</p>
      <ul className="mostrador-comprobante-items">
        {(venta.celulares ?? []).map((c) => (
          <li key={c.celularId}>
            <span>
              1 × {c.nombre}
              {/* Una venta anulada no tiene garantía vigente. */}
              {!anulada && <span className="mostrador-garantia-dada">{textoDeGarantia(c)}</span>}
            </span>
            <span className="num">{formatearMonto(c.precio)}</span>
          </li>
        ))}
        {venta.items.map((i) => (
          <li key={i.varianteId}>
            <span>
              {i.cantidad} × {i.productoNombre} <span className="client-meta">({i.varianteNombre})</span>
            </span>
            <span className="num">{formatearMonto(i.subtotal)}</span>
          </li>
        ))}
      </ul>
      <p className="mostrador-total">
        <span>Total</span> <strong>{formatearMonto(venta.total)}</strong>
      </p>
      <p className="client-meta">
        Pago: {nombreDeMetodo(venta.metodoPago)}
        {venta.cliente && ` · Cliente: ${venta.cliente}`}
      </p>
      <div className="form-actions no-imprimir">
        <button type="button" className="btn btn-quiet" onClick={() => window.print()}>
          Imprimir
        </button>
        <a
          className="btn btn-quiet"
          href={enlaceWhatsApp(textoDelComprobante(venta, formatearMonto))}
          target="_blank"
          rel="noopener noreferrer"
        >
          Compartir por WhatsApp
        </a>
        {onAnular && (
          <button type="button" className="btn btn-quiet" aria-label={`Anular ${venta.numero}`} onClick={onAnular}>
            Anular
          </button>
        )}
        <button type="button" className="btn" onClick={cerrar.onCerrar}>
          {cerrar.texto}
        </button>
      </div>
      {children}
    </section>
  );
}
