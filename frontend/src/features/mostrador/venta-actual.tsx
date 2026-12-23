"use client";

import Link from "next/link";
import { useRef, useState, type Ref } from "react";
import { flushSync } from "react-dom";
import type { User } from "firebase/auth";
import { CampoMonto } from "@/components/campo-monto";
import { BuscadorDeCliente } from "@/features/celulares/buscador-cliente";
import { LO_CAMBIA_GESTION } from "@/features/precios/reglas";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { OPCIONES_DE_GARANTIA, formatearMonto } from "@/features/reparaciones/api";
import { LIMITES_VENTA, METODOS_DE_PAGO, type VentaDeMostrador } from "./api";
import { cobrar } from "./cobrar";
import {
  cambiarCantidad,
  cambiarLinea,
  cantidadDe,
  celularesDe,
  faltanteDe,
  nombreDeLinea,
  precioDe,
  quitarLinea,
  subtotalDe,
  totalDe,
  type Linea,
  type LineaDeCelular,
  type Problema,
  type VentaEnCurso,
} from "./venta-en-curso";
import { cambiarVenta, leerVenta } from "./venta-guardada";

const idDePrecio = (linea: string) => `venta-precio-${linea}`;
const idDeGarantia = (linea: string) => `venta-garantia-${linea}`;
const idDeQuitar = (linea: string) => `venta-quitar-${linea}`;

/** Lleva el foco a lo que hay que arreglar. */
function enfocarProblema({ linea, campo }: Problema) {
  if (linea === undefined) return;
  const id = campo === "garantia" ? idDeGarantia(linea) : campo === "precio" ? idDePrecio(linea) : idDeQuitar(linea);
  document.getElementById(id)?.focus();
}

/** "Esta venta": lo que se lleva el cliente, la garantía de cada celular, el total, cómo paga y Cobrar. */
export function VentaActual({
  user,
  venta,
  puedeDescontar,
  puedeDefinirPrecio,
  tituloRef,
  seccionRef,
  onCobrada,
}: {
  user: User;
  venta: VentaEnCurso;
  /** Bajar el precio de un accesorio. */
  puedeDescontar: boolean;
  /** `precios.definir`: vender un celular a otro precio que el publicado. */
  puedeDefinirPrecio: boolean;
  tituloRef: Ref<HTMLHeadingElement>;
  seccionRef: Ref<HTMLElement>;
  onCobrada: (venta: VentaDeMostrador) => void;
}) {
  const puedeGuardar = usePuedeGuardar();
  const { lineas, metodo, nota, cobrando, error } = venta;
  const celulares = celularesDe(venta);
  const total = totalDe(venta);

  // Cliente y nota se usan poco: se abren con su botón, o solos si ya tienen algo.
  const [abiertos, setAbiertos] = useState({ cliente: false, nota: false });
  const campoDeCliente = useRef<HTMLDivElement>(null);
  const campoDeNota = useRef<HTMLInputElement>(null);
  const conCliente = celulares.length > 0 && (abiertos.cliente || venta.cliente !== null);
  const conNota = abiertos.nota || nota !== "";

  function abrir(campo: "cliente" | "nota") {
    flushSync(() => setAbiertos((a) => ({ ...a, [campo]: true })));
    (campo === "nota" ? campoDeNota.current : campoDeCliente.current?.querySelector("input"))?.focus();
  }

  const cambiar = (cambio: (v: VentaEnCurso) => VentaEnCurso) => cambiarVenta(user.uid, cambio);

  async function alCobrar() {
    const cobrada = await cobrar(user);
    if (cobrada) {
      setAbiertos({ cliente: false, nota: false });
      return onCobrada(cobrada);
    }
    const problema = leerVenta(user.uid).error;
    if (problema) enfocarProblema(problema);
  }

  return (
    <section ref={seccionRef} aria-label="Esta venta" className="client-form vender-venta no-imprimir" aria-busy={cobrando}>
      <h2 ref={tituloRef} tabIndex={-1} className="client-form-title">
        Esta venta
      </h2>

      {lineas.length === 0 ? (
        <p className="vender-venta-vacia">Tocá Agregar en lo que se lleva el cliente.</p>
      ) : (
        <>
          <div className="vender-venta-cuerpo">
            <ul className="mostrador-lineas" aria-label="Productos de la venta">
              {lineas.map((l) => (
                <Renglon
                  key={l.id}
                  linea={l}
                  puedeCambiarPrecio={l.tipo === "celular" ? puedeDefinirPrecio : puedeDescontar}
                  ocupado={cobrando}
                  onCantidad={(delta) => cambiar((v) => cambiarCantidad(v, l.id, delta))}
                  onPrecio={(precioTexto) => cambiar((v) => cambiarLinea(v, l.id, { precioTexto }))}
                  onQuitar={() => cambiar((v) => quitarLinea(v, l.id))}
                />
              ))}
            </ul>

            {celulares.map((l) => (
              <Garantia
                key={l.id}
                linea={l}
                etiqueta={celulares.length === 1 ? "Garantía del celular" : `Garantía del ${l.nombre}`}
                falta={error?.campo === "garantia" && error.linea === l.id}
                ocupado={cobrando}
                onElegir={(garantia) => cambiar((v) => cambiarLinea(v, l.id, { garantia }))}
              />
            ))}

            {conCliente && (
              <div ref={campoDeCliente}>
                <BuscadorDeCliente
                  etiqueta="Cliente (opcional)"
                  elegido={venta.cliente}
                  onElegir={(cliente) => cambiar((v) => ({ ...v, cliente }))}
                  opcional
                  deshabilitado={cobrando}
                />
              </div>
            )}
            {conNota && (
              <div className="field">
                <label htmlFor="mostrador-nota">Nota (opcional)</label>
                <input
                  id="mostrador-nota"
                  ref={campoDeNota}
                  value={nota}
                  maxLength={LIMITES_VENTA.notaMax}
                  disabled={cobrando}
                  onChange={(e) => cambiar((v) => ({ ...v, nota: e.target.value }))}
                />
              </div>
            )}
            {(!conNota || (celulares.length > 0 && !conCliente)) && (
              <div className="form-actions">
                {celulares.length > 0 && !conCliente && (
                  <button type="button" className="btn btn-quiet" disabled={cobrando} onClick={() => abrir("cliente")}>
                    Agregar cliente
                  </button>
                )}
                {!conNota && (
                  <button type="button" className="btn btn-quiet" disabled={cobrando} onClick={() => abrir("nota")}>
                    Agregar nota
                  </button>
                )}
              </div>
            )}
          </div>

          <div className="vender-venta-pie">
            <p className="mostrador-total" aria-live="polite">
              <span>Total</span> <strong>{formatearMonto(total)}</strong>
            </p>

            <fieldset className="mostrador-metodos" disabled={cobrando}>
              <legend>Método de pago</legend>
              {METODOS_DE_PAGO.map((m) => (
                <button
                  key={m.codigo}
                  type="button"
                  className={`btn ${metodo === m.codigo ? "" : "btn-quiet"}`}
                  aria-pressed={metodo === m.codigo}
                  onClick={() => cambiar((v) => ({ ...v, metodo: m.codigo, error: null }))}
                >
                  {m.corto}
                </button>
              ))}
            </fieldset>

            {error && (
              <p className="form-error" role="alert">
                {error.mensaje}
                {error.dudosa && (
                  <>
                    {" "}
                    <Link href="/mostrador/ventas" className="btn btn-quiet">
                      Ver las ventas de hoy
                    </Link>
                  </>
                )}
              </p>
            )}

            <button
              type="button"
              className="btn mostrador-cobrar"
              disabled={cobrando || !puedeGuardar}
              title={tituloSinConexion(puedeGuardar)}
              onClick={() => void alCobrar()}
            >
              {cobrando ? "Cobrando…" : `Cobrar ${formatearMonto(total)}`}
            </button>
          </div>
        </>
      )}
    </section>
  );
}

function Renglon({
  linea: l,
  puedeCambiarPrecio,
  ocupado,
  onCantidad,
  onPrecio,
  onQuitar,
}: {
  linea: Linea;
  puedeCambiarPrecio: boolean;
  ocupado: boolean;
  onCantidad: (delta: number) => void;
  onPrecio: (precioTexto: string) => void;
  onQuitar: () => void;
}) {
  const nombre = nombreDeLinea(l);
  const faltante = faltanteDe(l);
  const subtotal = subtotalDe(l);
  const [abierto, setAbierto] = useState(false);
  const conPrecio = puedeCambiarPrecio && (abierto || l.precioTexto !== "");
  const cadaUno = cantidadDe(l) > 1 && !Number.isNaN(subtotal) ? `${formatearMonto(precioDe(l))} c/u` : null;
  const cambiarPrecio = puedeCambiarPrecio && !conPrecio && !faltante && (
    <button
      type="button"
      className="btn btn-quiet"
      aria-label={`Cambiar precio de ${nombre}`}
      disabled={ocupado}
      onClick={() => {
        flushSync(() => setAbierto(true));
        document.getElementById(idDePrecio(l.id))?.focus();
      }}
    >
      Cambiar precio
    </button>
  );

  return (
    <li className="mostrador-linea" aria-label={nombre} data-falta={faltante !== null || undefined}>
      <div className="mostrador-linea-nombre">
        <span>{l.nombre}</span>
        {(l.detalle || cadaUno) && <span className="client-meta">{[l.detalle, cadaUno].filter(Boolean).join(" · ")}</span>}
      </div>
      <strong className="num mostrador-subtotal">{Number.isNaN(subtotal) ? "—" : formatearMonto(subtotal)}</strong>

      {faltante && <p className="mostrador-linea-falta">{faltante}</p>}

      <div className="mostrador-linea-acciones">
        {l.tipo === "accesorio" && (
          <div className="mostrador-cantidad" role="group" aria-label={`Cantidad de ${nombre}`}>
            <button
              type="button"
              className="btn btn-quiet"
              aria-label={`Una menos de ${nombre}`}
              disabled={ocupado}
              onClick={() => onCantidad(-1)}
            >
              −
            </button>
            <output aria-live="polite">{l.cantidad}</output>
            <button
              type="button"
              className="btn btn-quiet"
              aria-label={`Una más de ${nombre}`}
              disabled={ocupado || l.cantidad >= l.disponible}
              onClick={() => onCantidad(1)}
            >
              +
            </button>
          </div>
        )}
        {l.tipo === "celular" && cambiarPrecio}
        <button
          id={idDeQuitar(l.id)}
          type="button"
          className={`btn ${faltante ? "" : "btn-quiet"} mostrador-quitar`}
          aria-label={`Quitar ${nombre}`}
          disabled={ocupado}
          onClick={onQuitar}
        >
          Quitar
        </button>
        {l.tipo === "accesorio" && cambiarPrecio}
      </div>

      {l.tipo === "celular" && !puedeCambiarPrecio && <p className="client-meta">{LO_CAMBIA_GESTION}</p>}

      {conPrecio && (
        <div className="mostrador-precio">
          <CampoMonto
            id={idDePrecio(l.id)}
            etiqueta={l.tipo === "celular" ? "Precio" : "Precio por unidad"}
            valor={l.precioTexto}
            deshabilitado={ocupado}
            onCambio={onPrecio}
            descripcion={`Lista: ${formatearMonto(l.precio)}. Vacío = precio de lista.`}
          />
        </div>
      )}
    </li>
  );
}

function Garantia({
  linea,
  etiqueta,
  falta,
  ocupado,
  onElegir,
}: {
  linea: LineaDeCelular;
  etiqueta: string;
  /** Se quiso cobrar sin elegirla. */
  falta: boolean;
  ocupado: boolean;
  onElegir: (garantia: string) => void;
}) {
  const id = idDeGarantia(linea.id);
  return (
    <div className="field">
      <label htmlFor={id}>{etiqueta}</label>
      <select
        id={id}
        value={linea.garantia}
        disabled={ocupado}
        aria-required="true"
        aria-invalid={falta || undefined}
        aria-describedby={falta ? `${id}-falta` : undefined}
        onChange={(e) => onElegir(e.target.value)}
      >
        <option value="">Elegí la garantía</option>
        {OPCIONES_DE_GARANTIA.map((g) => (
          <option key={g.codigo} value={g.codigo}>
            {g.nombre}
          </option>
        ))}
      </select>
      {falta && (
        <p id={`${id}-falta`} className="monto-ayuda" data-error>
          Falta elegir la garantía.
        </p>
      )}
    </div>
  );
}
