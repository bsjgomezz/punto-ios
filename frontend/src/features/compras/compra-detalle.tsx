"use client";

import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { errorSinTapar, useAlSalir } from "@/lib/pantalla-conservada";
import {
  LIMITES_COMPRA,
  anularCompra,
  formatearDia,
  nombreDeEstadoCompra,
  obtenerCompra,
  type Compra,
  type ItemSinStockParaAnular,
} from "./api";
import { Marca } from "@/components/marca";

type Datos = { kind: "listo"; compra: Compra } | { kind: "noEncontrada" } | { kind: "sinPermiso" } | { kind: "error" };

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

const unidades = (n: number) => `${n} ${n === 1 ? "unidad" : "unidades"}`;

function esItemSinStock(valor: unknown): valor is ItemSinStockParaAnular {
  return (
    typeof valor === "object" &&
    valor !== null &&
    typeof (valor as ItemSinStockParaAnular).productoNombre === "string" &&
    typeof (valor as ItemSinStockParaAnular).cantidad === "number"
  );
}

/** Mensaje claro de por qué no se pudo anular. */
export function mensajeDeErrorAlAnular(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite anular compras.";
  const codigo = error instanceof ApiError ? error.problem?.codigo : undefined;
  if (codigo === "stock_insuficiente") {
    const items = error instanceof ApiError && Array.isArray(error.problem?.items) ? error.problem.items.filter(esItemSinStock) : [];
    const detalle = items
      .map((i) => `${i.productoNombre} · ${i.varianteNombre} (la compra sumó ${i.cantidad}, quedan ${i.disponible} sin reservar)`)
      .join("; ");
    return `No alcanza el stock para devolver esta compra: ${detalle || "ya se usó o se reservó parte de lo que sumó"}.`;
  }
  if (codigo === "compra_ya_anulada") return "La compra ya estaba anulada. Actualizamos la ficha.";
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return error.message;
  return "No se pudo anular la compra. Intentá de nuevo.";
}

/** Ficha de una compra: datos, ítems con subtotal y total, y el estado (con la anulación, si corresponde). */
export function CompraDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const puedeAnular = me.kind === "listo" && me.me.permisos.includes("compras.gestionar");

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [anulando, setAnulando] = useState(false);
  const [motivo, setMotivo] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [errorMotivo, setErrorMotivo] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerCompra(t, id, controller.signal))
      .then((compra) => setDatos({ kind: "listo", compra }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 404) setDatos({ kind: "noEncontrada" });
        else if (e instanceof ApiError && e.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos(errorSinTapar<Datos>({ kind: "error" }));
      });
    return () => controller.abort();
  }, [user, id, recarga]);

  async function anular() {
    if (!user) return;
    const texto = motivo.trim();
    if (texto.length < LIMITES_COMPRA.motivoMin || texto.length > LIMITES_COMPRA.motivoMax) {
      return setErrorMotivo(`El motivo tiene que tener entre ${LIMITES_COMPRA.motivoMin} y ${LIMITES_COMPRA.motivoMax} caracteres.`);
    }
    setEnviando(true);
    setErrorMotivo(null);
    setError(null);
    try {
      const compra = await anularCompra(await user.getIdToken(), id, texto);
      setAnulando(false);
      setMotivo("");
      setMensaje("Compra anulada: el stock que había sumado se descontó.");
      if (compra && Array.isArray(compra.items)) setDatos({ kind: "listo", compra });
      else setRecarga((n) => n + 1);
    } catch (e) {
      setAnulando(false);
      setError(mensajeDeErrorAlAnular(e));
      if (e instanceof ApiError && e.problem?.codigo === "compra_ya_anulada") setRecarga((n) => n + 1);
    } finally {
      setEnviando(false);
    }
  }

  const compra = datos?.kind === "listo" ? datos.compra : null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/compras">Volver a compras</BackLink>

      {datos?.kind === "noEncontrada" && (
        <p className="form-error" role="alert">
          No se encontró la compra.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver las compras.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la compra. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando compra…
        </p>
      )}

      {compra && (
        <>
          <div className="section-head">
            <h1 className="page-title">Compra {compra.numero}</h1>
            <span className="estado-chip" data-estado={compra.estado}>
              {nombreDeEstadoCompra(compra.estado)}
            </span>
          </div>

          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}

          <section aria-label="Datos de la compra" className="history">
            <h2 className="client-form-title">Datos</h2>
            <dl className="detail-list">
              <div>
                <dt>Proveedor</dt>
                <dd>{compra.proveedorNombre}</dd>
              </div>
              <div>
                <dt>Fecha</dt>
                <dd>{formatearDia(compra.fecha)}</dd>
              </div>
              <div>
                <dt>Comprobante</dt>
                <dd>{compra.comprobante ?? "—"}</dd>
              </div>
              {compra.cuentaPagoNombre && (
                <div>
                  <dt>Pagada con</dt>
                  <dd>{compra.cuentaPagoNombre}</dd>
                </div>
              )}
              <div>
                <dt>Nota</dt>
                <dd className="texto-largo">{compra.nota ?? "—"}</dd>
              </div>
              <div>
                <dt>Registrada</dt>
                <dd>
                  {fecha(compra.registradaEn)}
                  {compra.usuario && ` · por ${compra.usuario}`}
                </dd>
              </div>
            </dl>
          </section>

          <section aria-label="Ítems de la compra" className="history">
            <h2 className="client-form-title">Ítems</h2>
            <div className="tabla-variantes-marco">
              <table className="tabla-variantes">
                <caption className="sr-only">Ítems de la compra {compra.numero}</caption>
                <thead>
                  <tr>
                    <th scope="col">Producto</th>
                    <th scope="col" className="num">
                      Cantidad
                    </th>
                    <th scope="col" className="num">
                      Costo unitario
                    </th>
                    <th scope="col" className="num">
                      Subtotal
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {compra.items.map((item) => (
                    <tr key={item.varianteId}>
                      <th scope="row" className="variante-nombre">
                        <span>{item.productoNombre}</span>{" "}
                        <span className="variante-meta">{item.varianteNombre}</span>
                      </th>
                      <td className="num">{item.cantidad}</td>
                      <td className="num">{formatearMonto(item.costoUnitario)}</td>
                      <td className="num">{formatearMonto(item.subtotal)}</td>
                    </tr>
                  ))}
                </tbody>
                <tfoot>
                  <tr>
                    <th scope="row" colSpan={3}>
                      Total · {unidades(compra.unidades)}
                    </th>
                    <td className="num">
                      <strong>{formatearMonto(compra.total)}</strong>
                    </td>
                  </tr>
                </tfoot>
              </table>
            </div>
          </section>

          <section aria-label="Estado de la compra" className="history">
            <h2 className="client-form-title">Estado</h2>
            {compra.estado === "anulada" ? (
              <dl className="detail-list">
                <div>
                  <dt>Anulada</dt>
                  <dd>
                    {compra.anuladaEn ? fecha(compra.anuladaEn) : "—"}
                    {compra.anuladaPor && ` · por ${compra.anuladaPor}`}
                  </dd>
                </div>
                <div>
                  <dt>Motivo</dt>
                  <dd className="texto-largo">{compra.motivoAnulacion ?? "—"}</dd>
                </div>
              </dl>
            ) : (
              <p className="list-count">Registrada: el stock de cada ítem ya está sumado.</p>
            )}

            {compra.estado === "registrada" && puedeAnular && !anulando && (
              <div className="form-actions">
                <button
                  type="button"
                  className="btn btn-quiet"
                  onClick={() => {
                    setMensaje(null);
                    setError(null);
                    setErrorMotivo(null);
                    setAnulando(true);
                  }}
                >
                  Anular compra
                </button>
              </div>
            )}

            {anulando && (
              <DialogoConfirmacion
                titulo={`¿Anular la compra ${compra.numero}?`}
                textoConfirmar="Sí, anular"
                ocupado={enviando}
                textoOcupado="Anulando…"
                onConfirmar={() => void anular()}
                onVolver={() => setAnulando(false)}
              >
                <p>Se descuenta del stock lo que sumó la compra. El costo de las variantes no vuelve atrás.</p>
                <div className="field">
                  <label htmlFor="anular-motivo">Motivo</label>
                  <textarea
                    id="anular-motivo"
                    rows={2}
                    value={motivo}
                    minLength={LIMITES_COMPRA.motivoMin}
                    maxLength={LIMITES_COMPRA.motivoMax}
                    required
                    disabled={enviando}
                    placeholder="Ej.: el proveedor mandó otra cosa"
                    onChange={(e) => {
                      setErrorMotivo(null);
                      setMotivo(e.target.value);
                    }}
                  />
                </div>
                {errorMotivo && (
                  <p className="form-error" role="alert">
                    {errorMotivo}
                  </p>
                )}
              </DialogoConfirmacion>
            )}

            {error && (
              <p className="form-error" role="alert">
                {error}
              </p>
            )}
          </section>
        </>
      )}
    </main>
  );
}
