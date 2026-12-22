"use client";

import Link from "next/link";
import { useEffect, useEffectEvent, useId, useRef, useState, type ChangeEvent, type FormEvent, type ReactNode } from "react";
import { BotonWhatsApp } from "@/features/catalogo/boton-whatsapp";
import { mensajeDeErrorDelPortal } from "@/features/portal/api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { codigoDelError, obtenerMiPedido, subirComprobante, type DatosParaTransferirDto, type PedidoDto } from "./api";
import {
  copiarTexto,
  faltaPagar,
  montoParaCopiar,
  motivoDelRechazo,
  reservaVencida,
  textoDelPlazoDePago,
  TIPOS_DE_COMPROBANTE,
  validarComprobante,
} from "./pago";
// En este orden: tienda.css se apoya en catalogo.css, y de canje.css salen el control para elegir archivos y el aviso.
import "@/features/catalogo/catalogo.css";
import "@/features/tienda/tienda.css";
import "@/features/canjes/canje.css";

const COPIADO_MS = 2000;
const ERROR_AL_COPIAR = "No se pudo copiar: mantené apretado el texto para copiarlo.";
const ERROR_AL_SUBIR = "No pudimos subir el comprobante. Verificá tu conexión e intentá de nuevo.";

type Props = {
  pedido: PedidoDto;
  obtenerToken: () => Promise<string>;
  /** El pedido actualizado: al subir el comprobante o al volver a leerlo. */
  onPedido: (pedido: PedidoDto) => void;
};

/**
 * Pago por transferencia de un pedido: cuánto y a qué cuenta, hasta cuándo, y el comprobante. Se usa yendo y viniendo de
 * la app del banco, así que al volver a la pestaña se vuelve a leer el pedido (pudo vencer, o el local revisó el pago).
 */
export function PagoPorTransferencia({ pedido, obtenerToken, onPedido }: Props) {
  const puedeGuardar = usePuedeGuardar();
  const [archivo, setArchivo] = useState<File | null>(null);
  const [errorArchivo, setErrorArchivo] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [subiendo, setSubiendo] = useState(false);
  /** El servidor respondió que venció: vale aunque después no se pueda volver a leer el pedido. */
  const [vencioAlSubir, setVencioAlSubir] = useState(false);
  const subiendoAhora = useRef(false);
  const lectura = useRef<AbortController | null>(null);
  const titulo = useRef<HTMLHeadingElement>(null);
  const idTitulo = useId();
  const idArchivo = useId();
  const idAyuda = useId();
  const idErrorArchivo = useId();

  /** Vuelve a leer el pedido; null si no se pudo o si ya no sirve (se está subiendo un comprobante). */
  async function releer(): Promise<PedidoDto | null> {
    lectura.current?.abort();
    const control = new AbortController();
    lectura.current = control;
    try {
      const actualizado = await obtenerMiPedido(await obtenerToken(), pedido.id, control.signal);
      if (control.signal.aborted) return null;
      onPedido(actualizado);
      return actualizado;
    } catch {
      return null;
    }
  }

  const alVolver = useEffectEvent(() => {
    if (document.visibilityState === "visible" && !subiendoAhora.current) void releer();
  });

  useEffect(() => {
    const escuchar = () => alVolver();
    document.addEventListener("visibilitychange", escuchar);
    return () => {
      document.removeEventListener("visibilitychange", escuchar);
      lectura.current?.abort();
    };
  }, []);

  function elegirArchivo(evento: ChangeEvent<HTMLInputElement>) {
    const elegido = evento.target.files?.[0] ?? null;
    // Se vacía para poder volver a elegir el mismo archivo.
    evento.target.value = "";
    if (!elegido) return;
    const problema = validarComprobante(elegido);
    setArchivo(problema ? null : elegido);
    setErrorArchivo(problema);
    setError(null);
  }

  async function subir(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (subiendoAhora.current || !archivo || !puedeGuardar) return;
    subiendoAhora.current = true;
    // Una lectura en camino traería el pedido de antes de subir.
    lectura.current?.abort();
    setSubiendo(true);
    setError(null);
    setErrorArchivo(null);
    try {
      const actualizado = await subirComprobante(await obtenerToken(), pedido.id, archivo);
      setArchivo(null);
      onPedido(actualizado);
      titulo.current?.focus();
    } catch (e) {
      await manejarError(e);
    } finally {
      subiendoAhora.current = false;
      setSubiendo(false);
    }
  }

  async function manejarError(e: unknown) {
    if (e instanceof ApiError && e.status === 429) return setError(mensajeDeErrorDelPortal(e));
    const codigo = codigoDelError(e);
    const texto = e instanceof ApiError && codigo && e.problem?.title?.trim() ? e.problem.title : ERROR_AL_SUBIR;
    if (codigo === "comprobante_invalido" || codigo === "comprobante_muy_grande") {
      setArchivo(null);
      return setErrorArchivo(texto);
    }
    if (codigo === "pedido_vencido") setVencioAlSubir(true);
    else setError(texto);
    // Un 409 dice que el pedido cambió: se muestra como quedó.
    if (e instanceof ApiError && e.status === 409) {
      const actualizado = await releer();
      if (actualizado && !faltaPagar(actualizado)) setError(null);
    }
  }

  const { estadoDePago, datosParaTransferir } = pedido;
  const vencido = faltaPagar(pedido) && (vencioAlSubir || reservaVencida(pedido));
  const puedeTransferir = faltaPagar(pedido) && !vencido && Boolean(datosParaTransferir);

  let nombre = "Pago por transferencia";
  let cuerpo: ReactNode;
  if (estadoDePago === "informado") {
    cuerpo = <p>Recibimos tu comprobante. Lo revisamos y te confirmamos el pago.</p>;
  } else if (estadoDePago === "pagado") {
    cuerpo = <p>Pago confirmado.</p>;
  } else if (estadoDePago === "a_devolver") {
    cuerpo = <p>Cancelamos el pedido: te devolvemos lo que pagaste por transferencia.</p>;
  } else if (estadoDePago === "devuelto") {
    cuerpo = <p>Te devolvimos el pago.</p>;
  } else if (vencido) {
    nombre = "La reserva venció";
    cuerpo = (
      <>
        <p>La reserva de este pedido venció. Hacé el pedido de nuevo.</p>
        <p>Si ya hiciste la transferencia, no la repitas: escribinos por WhatsApp.</p>
        <div className="car-confirmacion-acciones">
          <WhatsAppDelPago numero={pedido.numero} />
          <Link href="/tienda" className="btn btn-quiet cj-boton">
            Ver accesorios
          </Link>
        </div>
      </>
    );
  } else if (pedido.estado === "cancelado") {
    cuerpo = <p>Este pedido está cancelado: no hagas la transferencia.</p>;
  } else if (datosParaTransferir) {
    nombre = "Pagá por transferencia";
    cuerpo = (
      <>
        <p className="car-confirmacion-total">
          Transferí exactamente <strong>{formatearMonto(pedido.total)}</strong> a esta cuenta:
        </p>
        <DatosParaTransferir datos={datosParaTransferir} total={pedido.total} />
        {pedido.estado === "pendiente" && (
          <div className="cj-aviso" role="note">
            {textoDelPlazoDePago(pedido.venceEn)}
          </div>
        )}
        <form className="car-form" onSubmit={(evento) => void subir(evento)} noValidate>
          <div className="cat-campo">
            <label htmlFor={idArchivo}>Comprobante de la transferencia</label>
            <div className="cj-archivo">
              <span className="btn btn-quiet" aria-hidden="true">
                {archivo ? "Cambiar archivo" : "Elegir archivo"}
              </span>
              <input
                id={idArchivo}
                className="cj-archivo-input"
                type="file"
                accept={TIPOS_DE_COMPROBANTE.join(",")}
                disabled={subiendo}
                aria-invalid={errorArchivo ? true : undefined}
                aria-describedby={errorArchivo ? `${idAyuda} ${idErrorArchivo}` : idAyuda}
                onChange={elegirArchivo}
              />
            </div>
            <span className="cat-campo-hint" id={idAyuda} style={{ overflowWrap: "anywhere" }}>
              {archivo ? archivo.name : "Una captura de pantalla o el PDF del banco, hasta 10 MB."}
            </span>
            {errorArchivo && (
              <span className="cat-campo-error" id={idErrorArchivo} role="alert">
                {errorArchivo}
              </span>
            )}
          </div>
          {error && (
            <div className="form-error" role="alert">
              {error}
            </div>
          )}
          {!puedeGuardar && <p role="status">Sin conexión: cuando vuelva vas a poder subir el comprobante.</p>}
          <button
            type="submit"
            className="btn car-confirmar"
            disabled={subiendo || !archivo || !puedeGuardar}
            title={tituloSinConexion(puedeGuardar)}
          >
            {subiendo ? "Subiendo…" : "Subir comprobante"}
          </button>
        </form>
      </>
    );
  } else {
    cuerpo = (
      <>
        {error && (
          <div className="form-error" role="alert">
            {error}
          </div>
        )}
        <p>Escribinos por WhatsApp para coordinar el pago.</p>
        <div className="car-confirmacion-acciones">
          <WhatsAppDelPago numero={pedido.numero} />
        </div>
      </>
    );
  }

  return (
    <section className="car-confirmacion-pasos car-pedido" aria-labelledby={idTitulo}>
      <h2 id={idTitulo} ref={titulo} tabIndex={-1} className="car-confirmacion-subtitulo">
        {nombre}
      </h2>
      {estadoDePago === "rechazado" && <Rechazo motivo={motivoDelRechazo(pedido)} puedeSubirOtro={puedeTransferir} />}
      {cuerpo}
    </section>
  );
}

function Rechazo({ motivo, puedeSubirOtro }: { motivo: string | null; puedeSubirOtro: boolean }) {
  return (
    <div className="form-error">
      {`Rechazamos el comprobante anterior${motivo ? `: ${motivo}` : ""}.${puedeSubirOtro ? " Subí otro." : ""}`}
    </div>
  );
}

function WhatsAppDelPago({ numero }: { numero: string }) {
  const href = linkDeWhatsApp(`Hola, te escribo por el pago del pedido ${numero}.`);
  if (!href) return null;
  return (
    <BotonWhatsApp
      href={href}
      texto="Escribinos por WhatsApp"
      etiqueta={`Escribinos por WhatsApp por el pago del pedido ${numero}`}
      grande
    />
  );
}

/** Una fila de la cuenta; con `copiar`, el texto que va al portapapeles y cómo se nombra el botón. */
type Fila = { etiqueta: string; valor: string; copiar?: { texto: string; nombre: string } };

function DatosParaTransferir({ datos, total }: { datos: DatosParaTransferirDto; total: number }) {
  const [copia, setCopia] = useState<{ etiqueta: string; ok: boolean } | null>(null);
  const reloj = useRef<number | undefined>(undefined);

  useEffect(() => () => window.clearTimeout(reloj.current), []);

  async function copiar(etiqueta: string, texto: string) {
    window.clearTimeout(reloj.current);
    const ok = await copiarTexto(texto);
    window.clearTimeout(reloj.current);
    setCopia({ etiqueta, ok });
    if (ok) reloj.current = window.setTimeout(() => setCopia(null), COPIADO_MS);
  }

  const filas: Fila[] = [
    { etiqueta: "Monto", valor: formatearMonto(total), copiar: { texto: montoParaCopiar(total), nombre: "monto" } },
    { etiqueta: "Alias", valor: datos.alias, copiar: { texto: datos.alias, nombre: "alias" } },
    { etiqueta: "CBU", valor: datos.cbu, copiar: { texto: datos.cbu, nombre: "CBU" } },
    { etiqueta: "Titular", valor: datos.titular, copiar: { texto: datos.titular, nombre: "titular" } },
    { etiqueta: "Banco", valor: datos.banco },
    ...(datos.cuit ? [{ etiqueta: "CUIT", valor: datos.cuit }] : []),
  ];

  return (
    <div>
      <dl className="cat-grupo">
        {filas.map(({ etiqueta, valor, copiar: portapapeles }) => {
          const estado = copia?.etiqueta === etiqueta ? copia : null;
          return (
            <div key={etiqueta} className="cat-grupo-fila">
              <dt className="cat-campo-hint">{etiqueta}</dt>
              {portapapeles ? (
                <>
                  <dd>
                    <button
                      type="button"
                      className="btn btn-quiet btn-small cj-boton"
                      aria-label={estado?.ok ? `Copiado: ${portapapeles.nombre}` : `Copiar ${portapapeles.nombre}`}
                      onClick={() => void copiar(etiqueta, portapapeles.texto)}
                    >
                      {estado?.ok ? "Copiado" : "Copiar"}
                    </button>
                  </dd>
                  <dd className="cat-grupo-ancho cj-codigo" style={{ overflowWrap: "anywhere" }}>
                    {valor}
                  </dd>
                  {estado && !estado.ok && (
                    <dd className="cat-grupo-ancho cat-campo-error" role="alert">
                      {ERROR_AL_COPIAR}
                    </dd>
                  )}
                </>
              ) : (
                <dd className="cat-grupo-valor">{valor}</dd>
              )}
            </div>
          );
        })}
      </dl>
      <p className="sr-only" role="status">
        {copia?.ok ? `${copia.etiqueta} copiado` : ""}
      </p>
    </div>
  );
}
