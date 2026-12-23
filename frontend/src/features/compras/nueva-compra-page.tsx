"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { listarAccesorios, obtenerAccesorio, type Producto, type Variante } from "@/features/accesorios/api";
import { parsearEntero, parsearMonto } from "@/features/accesorios/monto";
import { SECCION_ACCESORIOS, SECCION_REPUESTOS, type SeccionDeProductos } from "@/features/accesorios/seccion";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { montoEnRango } from "@/features/celulares/api";
import { listarCuentasDeDinero, type CuentaDeDinero } from "@/features/finanzas/api";
import { PROVEEDORES_PARA_ELEGIR, listarProveedores, type ProveedorCompleto } from "@/features/proveedores/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { EnvioUnico, MENSAJE_EN_DUDA } from "@/lib/envio-unico";
import { useEmpezarDeNuevo } from "@/lib/pantalla-conservada";
import { LIMITES_COMPRA, costoPromedio, hoyEnArgentina, redondearACentavos, registrarCompra } from "./api";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/** Productos que se traen de cada sección por búsqueda (cada uno se pide entero para ver sus variantes). */
const PRODUCTOS_POR_BUSQUEDA = 5;

/** Una variante encontrada en la búsqueda, con lo que hace falta para sumarla a la compra. */
type Opcion = {
  varianteId: string;
  productoNombre: string;
  varianteNombre: string;
  sku: string;
  stockActual: number;
  /** null si no tiene costo o si el rol no puede verlo. */
  costo: number | null;
  /** Sección de la que vino: decide qué permiso deja ver su costo. */
  seccion: SeccionDeProductos;
};

type Fila = Opcion & { cantidadTexto: string; costoTexto: string };

type Busqueda =
  | { kind: "buscando" }
  | { kind: "listo"; texto: string; opciones: Opcion[] }
  | { kind: "error"; mensaje: string };

const opcionesDe = (producto: Producto, seccion: SeccionDeProductos): Opcion[] =>
  producto.estado === "archivado"
    ? []
    : producto.variantes
        .filter((v: Variante) => v.activa)
        .map((v) => ({
          varianteId: v.id,
          productoNombre: producto.nombre,
          varianteNombre: v.nombre,
          sku: v.sku,
          stockActual: v.stockActual,
          costo: v.costo,
          seccion,
        }));

/** Busca en una sección y trae las fichas para ver las variantes. Sin permiso para esa sección (403): nada. */
async function buscarEnSeccion(
  token: string,
  seccion: SeccionDeProductos,
  texto: string,
  signal: AbortSignal,
): Promise<Opcion[] | null> {
  const base = seccion.lecturas;
  try {
    const pagina = await listarAccesorios(
      token,
      { buscar: texto, tipo: "", estado: "", stockBajo: false, page: 1 },
      signal,
      base,
      PRODUCTOS_POR_BUSQUEDA,
    );
    const productos = await Promise.all(pagina.items.map((p) => obtenerAccesorio(token, p.id, signal, base)));
    return productos.flatMap((p) => opcionesDe(p, seccion));
  } catch (error) {
    if (error instanceof ApiError && error.status === 403) return null;
    throw error;
  }
}

/** Entero de un campo, o NaN si no lo es ("1.000" son mil). */
const entero = parsearEntero;

const cantidadValida = (n: number) => n >= LIMITES_COMPRA.cantidadMin && n <= LIMITES_COMPRA.cantidadMax;

/** Costo unitario escrito, si es un monto válido (0 vale: una unidad bonificada). */
function costoDe(texto: string): number | undefined {
  const monto = parsearMonto(texto);
  return monto !== undefined && !Number.isNaN(monto) && monto >= 0 && montoEnRango(monto) ? monto : undefined;
}

const nombreDeFila = (f: Opcion) => `${f.productoNombre} · ${f.varianteNombre}`;

function mensajeDeError(error: unknown, enDuda: boolean): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite registrar compras.";
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return error.message;
  return enDuda ? MENSAJE_EN_DUDA : "No se pudo registrar la compra. Verificá la conexión e intentá de nuevo.";
}

/**
 * Registrar una compra: datos (proveedor, fecha, comprobante y nota) e ítems buscados entre repuestos y accesorios, con
 * cantidad, costo unitario, el costo promedio que va a quedar en cada variante y el total en vivo. Después de registrar,
 * al volver empieza otra: Next conserva la pantalla.
 */
export function NuevaCompraPage() {
  const { vuelta, terminar } = useEmpezarDeNuevo();
  return <FormularioDeCompra key={vuelta} onRegistrada={terminar} />;
}

function FormularioDeCompra({ onRegistrada }: { onRegistrada: () => void }) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const router = useRouter();
  const hoy = hoyEnArgentina();

  const [proveedores, setProveedores] = useState<ProveedorCompleto[] | null>(null);
  const [errorProveedores, setErrorProveedores] = useState<string | null>(null);
  const [proveedorId, setProveedorId] = useState("");
  const [fecha, setFecha] = useState(hoy);
  const [comprobante, setComprobante] = useState("");
  const [nota, setNota] = useState("");
  // null = cargando o sin acceso a finanzas (el campo "Pagada con" no se muestra ni se manda).
  const [cuentas, setCuentas] = useState<CuentaDeDinero[] | null>(null);
  const [cuentaPagoId, setCuentaPagoId] = useState("");

  const [texto, setTexto] = useState("");
  // `vez` hace que repetir la misma búsqueda la vuelva a pedir.
  const [consulta, setConsulta] = useState<{ texto: string; vez: number } | null>(null);
  const [busqueda, setBusqueda] = useState<Busqueda | null>(null);
  const [filas, setFilas] = useState<Fila[]>([]);

  const [envio] = useState(() => new EnvioUnico());
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) =>
        listarProveedores(t, { buscar: "", incluirInactivos: false, page: 1, pageSize: PROVEEDORES_PARA_ELEGIR }, controller.signal),
      )
      .then((pagina) => setProveedores(pagina.items))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        setProveedores([]);
        setErrorProveedores(
          e instanceof ApiError && e.status === 403
            ? "Tu rol no permite ver los proveedores."
            : "No se pudieron cargar los proveedores. Intentá de nuevo.",
        );
      });
    return () => controller.abort();
  }, [user]);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarCuentasDeDinero(t, controller.signal))
      .then((lista) => setCuentas(lista.filter((c) => c.activa)))
      .catch(() => {
        // Sin finanzas.ver (403) o si falla: el pago es opcional, la compra se registra sin él.
        if (!controller.signal.aborted) setCuentas(null);
      });
    return () => controller.abort();
  }, [user]);

  useEffect(() => {
    if (!user || consulta === null) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) =>
        Promise.all([
          buscarEnSeccion(t, SECCION_REPUESTOS, consulta.texto, controller.signal),
          buscarEnSeccion(t, SECCION_ACCESORIOS, consulta.texto, controller.signal),
        ]),
      )
      .then(([repuestos, accesorios]) => {
        if (repuestos === null && accesorios === null) {
          setBusqueda({ kind: "error", mensaje: "Tu rol no permite ver repuestos ni accesorios." });
        } else {
          setBusqueda({ kind: "listo", texto: consulta.texto, opciones: [...(repuestos ?? []), ...(accesorios ?? [])] });
        }
      })
      .catch(() => {
        if (controller.signal.aborted) return;
        setBusqueda({ kind: "error", mensaje: "No se pudo buscar. Verificá la conexión e intentá de nuevo." });
      });
    return () => controller.abort();
  }, [user, consulta]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    const limpio = texto.trim();
    if (!limpio) return;
    setBusqueda({ kind: "buscando" });
    setConsulta((c) => ({ texto: limpio, vez: (c?.vez ?? 0) + 1 }));
  }

  function agregar(opcion: Opcion) {
    setError(null);
    setFilas((actuales) =>
      actuales.some((f) => f.varianteId === opcion.varianteId) || actuales.length >= LIMITES_COMPRA.itemsMax
        ? actuales
        : [...actuales, { ...opcion, cantidadTexto: "1", costoTexto: "" }],
    );
  }

  function cambiarFila(varianteId: string, cambio: Partial<Pick<Fila, "cantidadTexto" | "costoTexto">>) {
    setError(null);
    setFilas((actuales) => actuales.map((f) => (f.varianteId === varianteId ? { ...f, ...cambio } : f)));
  }

  const total = redondearACentavos(
    filas.reduce((suma, f) => {
      const cantidad = entero(f.cantidadTexto);
      const costo = costoDe(f.costoTexto);
      return cantidadValida(cantidad) && costo !== undefined ? suma + cantidad * costo : suma;
    }, 0),
  );

  async function registrar() {
    if (!user) return;
    if (!proveedorId) return setError("Elegí el proveedor.");
    if (filas.length === 0) return setError("Agregá al menos un ítem.");
    if (fecha && fecha > hoy) return setError("La fecha no puede ser futura.");
    for (const f of filas) {
      if (!cantidadValida(entero(f.cantidadTexto))) {
        return setError(
          `La cantidad de ${nombreDeFila(f)} tiene que ser un número entero de ${LIMITES_COMPRA.cantidadMin} a ${LIMITES_COMPRA.cantidadMax}.`,
        );
      }
      if (costoDe(f.costoTexto) === undefined) {
        return setError(`Escribí el costo unitario de ${nombreDeFila(f)} como "40.000" o "1.500,50".`);
      }
    }

    setEnviando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      const compra = await envio.enviar(
        {
          proveedorId,
          fecha: fecha || undefined,
          comprobante: comprobante.trim() || undefined,
          nota: nota.trim() || undefined,
          cuentaPagoId: cuentas && cuentaPagoId ? cuentaPagoId : undefined,
          items: filas.map((f) => ({
            varianteId: f.varianteId,
            cantidad: entero(f.cantidadTexto),
            costoUnitario: costoDe(f.costoTexto)!,
          })),
        },
        (datos) => registrarCompra(token, datos),
      );
      onRegistrada();
      router.push(`/compras/${compra.id}`);
    } catch (e) {
      setError(mensajeDeError(e, envio.enDuda));
      setEnviando(false);
    }
  }

  const agregadas = new Set(filas.map((f) => f.varianteId));

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/compras">Volver a compras</BackLink>

      <h1 className="page-title">Registrar compra</h1>

      <section aria-label="Datos de la compra" className="client-form">
        <h2 className="client-form-title">Datos</h2>
        <div className="form-grid">
          <div className="field">
            <label htmlFor="compra-proveedor">Proveedor</label>
            <select
              id="compra-proveedor"
              value={proveedorId}
              disabled={enviando || proveedores === null}
              onChange={(e) => {
                setError(null);
                setProveedorId(e.target.value);
              }}
            >
              <option value="">{proveedores === null ? "Cargando proveedores…" : "Elegí el proveedor"}</option>
              {(proveedores ?? []).map((p) => (
                <option key={p.id} value={p.id}>
                  {p.nombre}
                </option>
              ))}
            </select>
            {errorProveedores && (
              <p className="form-error" role="alert">
                {errorProveedores}
              </p>
            )}
          </div>
          <div className="field">
            <label htmlFor="compra-fecha">Fecha (opcional)</label>
            <input
              id="compra-fecha"
              type="date"
              value={fecha}
              max={hoy}
              disabled={enviando}
              onChange={(e) => setFecha(e.target.value)}
            />
          </div>
          <div className="field">
            <label htmlFor="compra-comprobante">Comprobante (opcional)</label>
            <input
              id="compra-comprobante"
              value={comprobante}
              maxLength={LIMITES_COMPRA.comprobanteMax}
              disabled={enviando}
              placeholder="Ej.: Factura A 0001-00001234"
              onChange={(e) => setComprobante(e.target.value)}
            />
          </div>
          {cuentas && cuentas.length > 0 && (
            <div className="field">
              <label htmlFor="compra-cuenta-pago">Pagada con (opcional)</label>
              <select
                id="compra-cuenta-pago"
                value={cuentaPagoId}
                disabled={enviando}
                onChange={(e) => setCuentaPagoId(e.target.value)}
              >
                <option value="">Sin registrar el pago</option>
                {cuentas.map((c) => (
                  <option key={c.id} value={c.id}>
                    {c.nombre}
                  </option>
                ))}
              </select>
            </div>
          )}
          <div className="field field-wide">
            <label htmlFor="compra-nota">Nota (opcional)</label>
            <textarea
              id="compra-nota"
              rows={2}
              value={nota}
              maxLength={LIMITES_COMPRA.notaMax}
              disabled={enviando}
              onChange={(e) => setNota(e.target.value)}
            />
          </div>
        </div>
      </section>

      <section aria-label="Ítems de la compra" className="client-form">
        <h2 className="client-form-title">Ítems</h2>

        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="compra-busqueda" className="sr-only">
            Buscar repuestos y accesorios
          </label>
          <input
            id="compra-busqueda"
            type="search"
            value={texto}
            disabled={enviando}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Repuesto o accesorio: nombre, modelo o SKU"
          />
          <button type="submit" className="btn btn-quiet" disabled={enviando || !texto.trim()}>
            Buscar
          </button>
        </form>

        {busqueda?.kind === "buscando" && (
          <p className="gate-message" role="status">
            Buscando…
          </p>
        )}
        {busqueda?.kind === "error" && (
          <p className="form-error" role="alert">
            {busqueda.mensaje}
          </p>
        )}
        {busqueda?.kind === "listo" &&
          (busqueda.opciones.length === 0 ? (
            <p className="list-count" role="status">
              Nada coincide con &quot;{busqueda.texto}&quot;.
            </p>
          ) : (
            <ul className="client-list" aria-label="Resultados de la búsqueda">
              {busqueda.opciones.map((o) => (
                <li key={o.varianteId} className="client-row">
                  <span className="client-name">
                    {nombreDeFila(o)}{" "}
                    <span className="client-meta">
                      ({o.sku}) — stock {o.stockActual}
                    </span>
                  </span>
                  <span className="client-phone">
                    <button
                      type="button"
                      className="btn btn-quiet btn-small"
                      aria-label={`Agregar ${nombreDeFila(o)}`}
                      disabled={enviando || agregadas.has(o.varianteId)}
                      onClick={() => agregar(o)}
                    >
                      {agregadas.has(o.varianteId) ? "Agregado" : "Agregar"}
                    </button>
                  </span>
                </li>
              ))}
            </ul>
          ))}

        {filas.length === 0 ? (
          <p className="list-count">Todavía no agregaste ítems. Buscá el repuesto o el accesorio y tocá &quot;Agregar&quot;.</p>
        ) : (
          <div className="tabla-variantes-marco">
            <table className="tabla-variantes">
              <caption className="sr-only">Ítems de la compra</caption>
              <thead>
                <tr>
                  <th scope="col">Producto</th>
                  <th scope="col" className="num">
                    Stock
                  </th>
                  <th scope="col" className="num">
                    Costo actual
                  </th>
                  <th scope="col">Compra</th>
                  <th scope="col" className="num">
                    Subtotal
                  </th>
                  <th scope="col">
                    <span className="sr-only">Acciones</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {filas.map((f) => {
                  const cantidad = entero(f.cantidadTexto);
                  const costo = costoDe(f.costoTexto);
                  const completa = cantidadValida(cantidad) && costo !== undefined;
                  const veCostos = permisos.includes(f.seccion.permisos.verCostos);
                  // Sin costo actual el promedio no se puede calcular: con permiso de ver costos, un costo null es que
                  // nunca tuvo (queda el de la compra); sin permiso no sabemos, así que no se muestra nada.
                  const ayudaCosto =
                    f.costo !== null
                      ? completa
                        ? `Costo nuevo ≈ ${formatearMonto(costoPromedio(f.stockActual, f.costo, cantidad, costo))}`
                        : undefined
                      : veCostos
                        ? "Sin costo cargado: queda el de esta compra"
                        : undefined;
                  return (
                    <tr key={f.varianteId} aria-label={nombreDeFila(f)}>
                      <th scope="row" className="variante-nombre">
                        <span>{f.productoNombre}</span>{" "}
                        <span className="variante-meta">
                          {f.varianteNombre} <code>{f.sku}</code>
                        </span>
                      </th>
                      <td className="num">{f.stockActual}</td>
                      <td className="num">{f.costo === null ? "—" : formatearMonto(f.costo)}</td>
                      <td>
                        <div className="field">
                          <label htmlFor={`compra-cantidad-${f.varianteId}`}>Cantidad</label>
                          <input
                            id={`compra-cantidad-${f.varianteId}`}
                            type="number"
                            inputMode="numeric"
                            min={LIMITES_COMPRA.cantidadMin}
                            max={LIMITES_COMPRA.cantidadMax}
                            step={1}
                            value={f.cantidadTexto}
                            disabled={enviando}
                            onChange={(e) => cambiarFila(f.varianteId, { cantidadTexto: e.target.value })}
                          />
                        </div>
                        <CampoMonto
                          id={`compra-costo-${f.varianteId}`}
                          etiqueta="Costo unitario"
                          valor={f.costoTexto}
                          deshabilitado={enviando}
                          requerido
                          onCambio={(v) => cambiarFila(f.varianteId, { costoTexto: v })}
                          descripcion={ayudaCosto}
                        />
                      </td>
                      <td className="num">{completa ? formatearMonto(redondearACentavos(cantidad * costo)) : "—"}</td>
                      <td>
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          aria-label={`Quitar ${nombreDeFila(f)}`}
                          disabled={enviando}
                          onClick={() => setFilas((actuales) => actuales.filter((x) => x.varianteId !== f.varianteId))}
                        >
                          Quitar
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}

        <p className="compra-total" aria-live="polite">
          <span>Total</span> <strong>{formatearMonto(total)}</strong>
        </p>
      </section>

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="form-actions">
        <button
          type="button"
          className="btn"
          disabled={enviando || !proveedorId || filas.length === 0 || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => void registrar()}
        >
          {enviando ? "Registrando…" : "Registrar compra"}
        </button>
      </div>
    </main>
  );
}
