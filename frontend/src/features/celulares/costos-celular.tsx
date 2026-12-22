"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { formatearMonto } from "@/features/reparaciones/api";
import { MontoConSigno } from "@/features/ventas/monto-con-signo";
import { ApiError } from "@/lib/api/client";
import {
  LARGO_MAXIMO_CONCEPTO,
  agregarGastoDeCelular,
  cambiarCostoDeCompra,
  montoEnRango,
  nombreDeEstadoCelular,
  quitarGastoDeCelular,
  recalcularGanancia,
  type Celular,
  type CostosCelular,
} from "./api";
import type { Venta } from "./reservas-api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  celularId: string;
  estado: string;
  precioVenta: number | null;
  costos: CostosCelular;
  /** La venta de un vendido: los números son los de la venta, no los del precio de lista. */
  venta: Venta | null;
  /** Tiene `celulares.gestionar` (además de `celulares.ver_costos`, sin el cual esta sección no se muestra). */
  puedeGestionar: boolean;
  /** Se llama después de cada cambio guardado, para volver a leer la ficha y el historial. */
  onCambio: () => void;
  /** La venta quedó con su costo: la ficha ya actualizada que devolvió el backend. */
  onRecalculada: (celular: Celular) => void;
};

/** La sección en la dirección de la ficha: desde Ventas se entra derecho acá. */
const ANCLA = "costos";

/** Vendido − costo total = ganancia, tal como la vio la persona: es lo que se confirma. */
type Cuenta = { vendido: number; costoTotal: number; ganancia: number };

const formatoPorcentaje = new Intl.NumberFormat("es-AR", { minimumFractionDigits: 1, maximumFractionDigits: 1 });

function mensajeDeError(error: unknown, porDefecto: string): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite cambiar los costos del celular.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return porDefecto;
}

/** Monto escrito en un input numérico: número o null si está vacío o no es un número. */
function montoDeTexto(texto: string): number | null {
  if (texto.trim() === "") return null;
  const monto = Number(texto);
  return Number.isFinite(monto) ? monto : null;
}

/** Fila "Ganancia" o "Pérdida" de una venta. */
export function FilaDeGanancia({ ganancia }: { ganancia: number }) {
  return (
    <div>
      <dt>{ganancia < 0 ? "Pérdida" : "Ganancia"}</dt>
      <dd>
        <strong>
          <MontoConSigno valor={ganancia} />
        </strong>
      </dd>
    </div>
  );
}

function CuentaDeLaVenta({ cuenta }: { cuenta: Cuenta }) {
  return (
    <dl className="detail-list" aria-label="Cuenta de la venta">
      <div>
        <dt>Vendido</dt>
        <dd>{formatearMonto(cuenta.vendido)}</dd>
      </div>
      <div>
        <dt>Costo total</dt>
        <dd>− {formatearMonto(cuenta.costoTotal)}</dd>
      </div>
      <FilaDeGanancia ganancia={cuenta.ganancia} />
    </dl>
  );
}

/**
 * Costos y ganancia de un celular en venta (solo con `celulares.ver_costos`): costo de compra, gastos de
 * reacondicionamiento y la rentabilidad estimada que calcula el backend. Con `celulares.gestionar` se editan. De un vendido
 * que quedó sin costo también, y "Recalcular ganancia" lo copia en su venta una sola vez: hasta entonces no suma.
 */
export function CostosDelCelular({
  celularId,
  estado,
  precioVenta,
  costos,
  venta,
  puedeGestionar,
  onCambio,
  onRecalculada,
}: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);
  const puedeEditar = puedeGestionar && costos.editables;

  const [editandoCosto, setEditandoCosto] = useState(false);
  const [costoTexto, setCostoTexto] = useState("");
  const [concepto, setConcepto] = useState("");
  const [montoTexto, setMontoTexto] = useState("");
  const [confirmandoQuitar, setConfirmandoQuitar] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [confirmando, setConfirmando] = useState<Cuenta | null>(null);
  const [recalculada, setRecalculada] = useState(false);
  const seccion = useRef<HTMLElement>(null);
  const titulo = useRef<HTMLHeadingElement>(null);

  // La ficha se dibuja cuando llegan los datos, después de que el navegador buscó el ancla: se acerca acá, una sola vez.
  useEffect(() => {
    if (window.location.hash !== `#${ANCLA}`) return;
    seccion.current?.scrollIntoView?.();
    titulo.current?.focus({ preventScroll: true });
  }, []);

  /** Vendido y sin costo en la venta: no suma a la ganancia hasta recalcular. */
  const sinCostoEnLaVenta = venta !== null && (venta.costoTotal ?? null) === null;
  const cuenta: Cuenta | null =
    venta !== null && sinCostoEnLaVenta && costos.costoCompra !== null && costos.gananciaEstimada !== null
      ? { vendido: venta.precioFinal, costoTotal: costos.costoTotal, ganancia: costos.gananciaEstimada }
      : null;

  function revisarCuenta() {
    // Después queda fijo: lo que está escrito y sin guardar se perdería sin que nadie lo note.
    if (concepto.trim() !== "" || montoTexto.trim() !== "") {
      setError("Tenés un gasto sin agregar: agregalo o borralo antes de recalcular.");
      return;
    }
    if (editandoCosto && montoDeTexto(costoTexto) !== costos.costoCompra) {
      setError("Tenés un costo sin guardar: guardalo o cancelalo antes de recalcular.");
      return;
    }
    setError(null);
    setConfirmando(cuenta);
  }

  async function recalcular(vista: Cuenta) {
    if (!user) return;
    setGuardando(true);
    try {
      const actualizado = await recalcularGanancia(await user.getIdToken(), celularId, vista.costoTotal);
      setEditandoCosto(false);
      setRecalculada(true);
      onRecalculada(actualizado);
      // El botón desaparece: el foco queda en el título, al lado del resultado.
      titulo.current?.focus();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo recalcular la ganancia. Intentá de nuevo."));
      // La venta o el costo ya son otros: se vuelve a leer lo que hay.
      if (e instanceof ApiError && e.status === 409) onCambio();
    } finally {
      setConfirmando(null);
      setGuardando(false);
    }
  }

  async function guardarCosto(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const costo = montoDeTexto(costoTexto);
    if (costoTexto.trim() !== "" && (costo === null || costo < 0 || !montoEnRango(costo))) {
      setError("El costo de compra no puede ser negativo, admite hasta 2 decimales y no puede superar 99.999.999,99.");
      return;
    }
    setError(null);
    setGuardando(true);
    try {
      await cambiarCostoDeCompra(await user.getIdToken(), celularId, costo);
      setEditandoCosto(false);
      onCambio();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo guardar el costo. Intentá de nuevo."));
    } finally {
      setGuardando(false);
    }
  }

  async function agregarGasto(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const limpio = concepto.trim();
    const monto = montoDeTexto(montoTexto);
    if (!limpio) {
      setError("Escribí el concepto del gasto.");
      return;
    }
    if (monto === null || monto <= 0 || !montoEnRango(monto)) {
      setError("El monto del gasto tiene que ser mayor a cero, admite hasta 2 decimales y no puede superar 99.999.999,99.");
      return;
    }
    setError(null);
    setGuardando(true);
    try {
      await agregarGastoDeCelular(await user.getIdToken(), celularId, { concepto: limpio, monto });
      setConcepto("");
      setMontoTexto("");
      onCambio();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo agregar el gasto. Intentá de nuevo."));
    } finally {
      setGuardando(false);
    }
  }

  async function quitarGasto(gastoId: string) {
    if (!user) return;
    setError(null);
    setGuardando(true);
    try {
      await quitarGastoDeCelular(await user.getIdToken(), celularId, gastoId);
      setConfirmandoQuitar(null);
      onCambio();
    } catch (e) {
      setError(mensajeDeError(e, "No se pudo quitar el gasto. Intentá de nuevo."));
    } finally {
      setGuardando(false);
    }
  }

  const ganancia = costos.gananciaEstimada;
  const margen = costos.margenSobreCosto;
  const negativa = ganancia !== null && ganancia < 0;
  const faltaParaGanancia =
    precioVenta === null ? "Falta el precio de venta." : costos.costoCompra === null ? "Falta el costo de compra." : null;

  const avisoSinCosto =
    costos.costoCompra === null
      ? `Se vendió sin costo cargado, así que esta venta no suma a la ganancia.${
          puedeEditar ? " Cargá el costo de compra y los gastos, y después tocá “Recalcular ganancia”." : ""
        }`
      : `Esta venta todavía no suma a la ganancia: ${
          puedeEditar ? "revisá los costos y tocá “Recalcular ganancia”." : "falta recalcularla."
        }`;

  return (
    <section ref={seccion} id={ANCLA} aria-label="Costos y ganancia" className="history">
      <h2 ref={titulo} tabIndex={-1} className="client-form-title">
        Costos y ganancia
      </h2>

      {sinCostoEnLaVenta ? (
        <p className="aviso-destacado" role="status">
          {avisoSinCosto}
        </p>
      ) : (
        recalculada && (
          <p className="identity" data-state="ok" role="status">
            {venta?.pedido
              ? "Listo: la ganancia de este celular quedó calculada. En Ventas, el pedido suma a la ganancia cuando todo lo que lleva tiene costo."
              : "Listo: esta venta ya suma a la ganancia, en Ventas y en Finanzas."}
          </p>
        )
      )}

      <dl className="detail-list">
        <div>
          <dt>Costo de compra</dt>
          <dd>
            {costos.costoCompra === null ? "Sin cargar" : formatearMonto(costos.costoCompra)}
            {puedeEditar && !editandoCosto && (
              <>
                {" "}
                <button
                  type="button"
                  className="btn btn-quiet btn-small"
                  onClick={() => {
                    setError(null);
                    setCostoTexto(costos.costoCompra === null ? "" : String(costos.costoCompra));
                    setEditandoCosto(true);
                  }}
                >
                  Editar costo
                </button>
              </>
            )}
          </dd>
        </div>
      </dl>

      {editandoCosto && (
        <form className="form-actions" aria-label="Editar costo de compra" onSubmit={(e) => void guardarCosto(e)}>
          <span className="presupuesto-monto">
            <span className="presupuesto-monto-signo" aria-hidden="true">
              $
            </span>
            <input
              aria-label="Costo de compra"
              className="presupuesto-monto-input"
              type="number"
              min="0"
              step="0.01"
              inputMode="decimal"
              value={costoTexto}
              disabled={guardando}
              onChange={(e) => setCostoTexto(e.target.value)}
            />
          </span>
          <button type="submit" className="btn" disabled={guardando || !puedeGuardar} title={sinConexion}>
            {guardando ? "Guardando…" : "Guardar costo"}
          </button>
          <button type="button" className="btn btn-quiet" onClick={() => setEditandoCosto(false)}>
            Cancelar
          </button>
        </form>
      )}

      <p>
        <strong>Gastos de reacondicionamiento</strong>
      </p>
      {costos.gastos.length === 0 ? (
        <p className="list-count">Sin gastos cargados.</p>
      ) : (
        <ul className="checklist-resultado" aria-label="Gastos de reacondicionamiento">
          {costos.gastos.map((gasto) => (
            <li key={gasto.id}>
              {gasto.concepto} — {formatearMonto(gasto.monto)}
              {puedeEditar &&
                (confirmandoQuitar === gasto.id ? (
                  <>
                    {" "}
                    <button
                      type="button"
                      className="btn btn-quiet btn-small"
                      disabled={guardando || !puedeGuardar}
                      title={sinConexion}
                      onClick={() => void quitarGasto(gasto.id)}
                    >
                      Sí, quitar
                    </button>
                    <button type="button" className="btn btn-quiet btn-small" onClick={() => setConfirmandoQuitar(null)}>
                      No
                    </button>
                  </>
                ) : (
                  <>
                    {" "}
                    <button
                      type="button"
                      className="btn btn-quiet btn-small"
                      onClick={() => setConfirmandoQuitar(gasto.id)}
                      aria-label={`Quitar el gasto ${gasto.concepto}`}
                    >
                      Quitar
                    </button>
                  </>
                ))}
            </li>
          ))}
        </ul>
      )}

      {puedeEditar && (
        <form className="form-actions" aria-label="Agregar gasto" onSubmit={(e) => void agregarGasto(e)}>
          <input
            aria-label="Concepto"
            maxLength={LARGO_MAXIMO_CONCEPTO}
            placeholder="Ej.: batería nueva"
            value={concepto}
            disabled={guardando}
            onChange={(e) => setConcepto(e.target.value)}
          />
          <span className="presupuesto-monto">
            <span className="presupuesto-monto-signo" aria-hidden="true">
              $
            </span>
            <input
              aria-label="Monto"
              className="presupuesto-monto-input"
              type="number"
              min="0"
              step="0.01"
              inputMode="decimal"
              value={montoTexto}
              disabled={guardando}
              onChange={(e) => setMontoTexto(e.target.value)}
            />
          </span>
          <button type="submit" className="btn btn-quiet" disabled={guardando || !puedeGuardar} title={sinConexion}>
            Agregar gasto
          </button>
        </form>
      )}

      <dl className="detail-list" aria-label="Totales">
        <div>
          <dt>Total de gastos</dt>
          <dd>{formatearMonto(costos.totalGastos)}</dd>
        </div>
        {/* Sin costo en la venta, el costo total y la ganancia van en la cuenta de abajo: todavía no son los de la venta. */}
        {sinCostoEnLaVenta ? (
          cuenta === null && (
            <div>
              <dt>Costo total</dt>
              <dd>
                — <span className="client-meta">Falta el costo de compra.</span>
              </dd>
            </div>
          )
        ) : (
          <>
            <div>
              <dt>Costo total</dt>
              <dd>
                <strong>{formatearMonto(costos.costoTotal)}</strong>
              </dd>
            </div>
            {venta !== null && typeof venta.ganancia === "number" ? (
              <>
                <div>
                  <dt>Vendido</dt>
                  <dd>{formatearMonto(venta.precioFinal)}</dd>
                </div>
                <FilaDeGanancia ganancia={venta.ganancia} />
              </>
            ) : (
              <div>
                <dt>Ganancia estimada</dt>
                <dd className={negativa ? "ganancia-negativa" : undefined}>
                  {ganancia === null ? (
                    <>
                      — <span className="client-meta">{faltaParaGanancia}</span>
                    </>
                  ) : (
                    <strong>{formatearMonto(ganancia)}</strong>
                  )}
                </dd>
              </div>
            )}
            <div>
              <dt>% sobre el costo</dt>
              <dd className={negativa ? "ganancia-negativa" : undefined}>
                {margen === null ? "—" : `${formatoPorcentaje.format(margen)} %`}
              </dd>
            </div>
          </>
        )}
      </dl>

      {cuenta &&
        (confirmando ? (
          <div className="costos-recalcular">
            <DialogoConfirmacion
              titulo="¿Recalcular la ganancia de esta venta?"
              textoConfirmar="Sí, recalcular"
              ocupado={guardando}
              textoOcupado="Recalculando la ganancia…"
              onConfirmar={() => void recalcular(confirmando)}
              onVolver={() => setConfirmando(null)}
            >
              <CuentaDeLaVenta cuenta={confirmando} />
              <p>Después no vas a poder cambiar el costo, los gastos ni la ganancia de esta venta.</p>
            </DialogoConfirmacion>
          </div>
        ) : (
          <div className="costos-recalcular">
            <CuentaDeLaVenta cuenta={cuenta} />
            {puedeEditar && (
              <>
                <button
                  type="button"
                  className="btn"
                  disabled={guardando || !puedeGuardar}
                  title={sinConexion}
                  onClick={revisarCuenta}
                >
                  Recalcular ganancia
                </button>
                <p className="list-count">Una vez recalculada, no se puede cambiar.</p>
              </>
            )}
          </div>
        ))}

      {puedeGestionar && !costos.editables && (
        <p className="list-count">
          Un celular en estado &quot;{nombreDeEstadoCelular(estado)}&quot; no admite cambios de costo ni de gastos.
        </p>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
