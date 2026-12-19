"use client";

import { useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import {
  LARGO_MAXIMO_CONCEPTO,
  agregarGastoDeCelular,
  cambiarCostoDeCompra,
  montoEnRango,
  nombreDeEstadoCelular,
  quitarGastoDeCelular,
  type CostosCelular,
} from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  celularId: string;
  estado: string;
  precioVenta: number | null;
  costos: CostosCelular;
  /** Tiene `celulares.gestionar` (además de `celulares.ver_costos`, sin el cual esta sección no se muestra). */
  puedeGestionar: boolean;
  /** Se llama después de cada cambio guardado, para volver a leer la ficha y el historial. */
  onCambio: () => void;
};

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

/**
 * Costos y ganancia de un celular en venta (solo con `celulares.ver_costos`): costo de compra, gastos de
 * reacondicionamiento y la rentabilidad estimada que calcula el backend. Con `celulares.gestionar` se editan.
 */
export function CostosDelCelular({ celularId, estado, precioVenta, costos, puedeGestionar, onCambio }: Props) {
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

  return (
    <section aria-label="Costos y ganancia" className="history">
      <h2 className="client-form-title">Costos y ganancia</h2>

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
        <div>
          <dt>Costo total</dt>
          <dd>
            <strong>{formatearMonto(costos.costoTotal)}</strong>
          </dd>
        </div>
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
        <div>
          <dt>% sobre el costo</dt>
          <dd className={negativa ? "ganancia-negativa" : undefined}>
            {margen === null ? "—" : `${formatoPorcentaje.format(margen)} %`}
          </dd>
        </div>
      </dl>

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
