"use client";

import { useSearchParams } from "next/navigation";
import { Suspense, useCallback, useEffect, useRef, useState, type FormEvent, type ReactNode, type Ref } from "react";
import { BackLink } from "@/components/back-link";
import { CampoMonto } from "@/components/campo-monto";
import { parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { formatearMonto } from "@/features/reparaciones/api";
import { animacionesActivas } from "@/lib/animaciones";
import { ApiError } from "@/lib/api/client";
import {
  LIMITES_VENTA,
  METODOS_DE_PAGO,
  PERMISOS_MOSTRADOR,
  anularVenta,
  buscarParaVender,
  enlaceWhatsApp,
  fechaYHoraDe,
  horaDe,
  listarVentas,
  nombreDeMetodo,
  obtenerVenta,
  registrarVenta,
  textoDelComprobante,
  type ItemSinStock,
  type ListadoDeVentas,
  type MetodoDePago,
  type VarianteParaVender,
  type VentaDeMostrador,
} from "./api";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/** Un ítem del carrito: la variante encontrada, la cantidad y el precio por unidad escrito (vacío = el de lista). */
type Linea = VarianteParaVender & { cantidad: number; precioTexto: string };

type Busqueda =
  | { kind: "buscando" }
  | { kind: "listo"; texto: string; opciones: VarianteParaVender[] }
  | { kind: "error"; mensaje: string };

type Ventas = { kind: "cargando" } | { kind: "listo"; listado: ListadoDeVentas } | { kind: "error" };

/** Lo que se leyó de la venta de `?venta=`. `anuladaAca`: se acaba de anular desde su comprobante. */
type Enlazada = { id: string } & (
  | { kind: "listo"; venta: VentaDeMostrador; anuladaAca?: boolean }
  | { kind: "no-existe" }
  | { kind: "error" }
);

/** `enComprobante`: se anula desde la venta de la dirección, no desde la fila de la lista. */
type Anulacion = { id: string; enComprobante: boolean; motivo: string; enviando: boolean; error: string | null };

const ES_ID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;

const nombreDe = (v: VarianteParaVender) => `${v.productoNombre} · ${v.varianteNombre}`;

const redondear = (monto: number) => Math.round(monto * 100) / 100;

/** Precio por unidad de la línea: el escrito si es un monto válido, el de lista si está vacío; NaN si no vale. */
function precioDe(linea: Linea): number {
  if (linea.precioTexto.trim() === "") return linea.precio;
  const monto = parsearMonto(linea.precioTexto);
  return monto !== undefined && !Number.isNaN(monto) && monto > 0 && monto <= linea.precio ? monto : Number.NaN;
}

function mensajeDeError(error: unknown): string {
  if (error instanceof ApiError) {
    if (error.problem?.codigo === "sin_stock_suficiente" && Array.isArray(error.problem.items)) {
      const faltan = (error.problem.items as ItemSinStock[])
        .map((i) => `${i.productoNombre} (${i.varianteNombre}): quedan ${i.disponible}`)
        .join("; ");
      return `No alcanza el stock disponible. ${faltan}.`;
    }
    if (error.status === 403) return error.problem?.title ?? "Tu rol no permite esta operación.";
    if (error.status >= 400 && error.status < 500) return error.message;
  }
  return "No se pudo completar. Verificá la conexión e intentá de nuevo.";
}

/**
 * Venta de mostrador (S30b): buscador grande (nombre, modelo o SKU; un SKU exacto, como el de un escáner, se agrega
 * solo), ítems con − / +, total grande, método de pago en botones y "Cobrar". Después, el comprobante para imprimir o
 * compartir por WhatsApp. Abajo, las ventas del día con el total por método y, con permiso, la anulación.
 * Con `?venta={id}` (desde Ventas) muestra arriba esa venta, sea del día que sea.
 */
export function MostradorPage() {
  return (
    <Suspense fallback={null}>
      <Mostrador />
    </Suspense>
  );
}

function Mostrador() {
  const { user } = useAuth();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeDescontar = permisos.includes(PERMISOS_MOSTRADOR.descuento);
  const puedeAnular = permisos.includes(PERMISOS_MOSTRADOR.anular);
  const puedeGuardar = usePuedeGuardar();

  const buscador = useRef<HTMLInputElement>(null);
  const [texto, setTexto] = useState("");
  const [busqueda, setBusqueda] = useState<Busqueda | null>(null);
  const [lineas, setLineas] = useState<Linea[]>([]);
  const [metodo, setMetodo] = useState<MetodoDePago | null>(null);
  const [nota, setNota] = useState("");
  const [cobrando, setCobrando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [comprobante, setComprobante] = useState<VentaDeMostrador | null>(null);

  const [ventas, setVentas] = useState<Ventas>({ kind: "cargando" });
  const [anulando, setAnulando] = useState<Anulacion | null>(null);

  const idEnlazado = useSearchParams().get("venta");
  const [lectura, setLectura] = useState<Enlazada | null>(null);
  const [intento, setIntento] = useState(0);
  const tituloEnlazada = useRef<HTMLHeadingElement>(null);
  /** null con un id en la dirección = todavía se está cargando. */
  const enlazada: Enlazada | null =
    idEnlazado !== null && !ES_ID.test(idEnlazado)
      ? { id: idEnlazado, kind: "no-existe" }
      : lectura?.id === idEnlazado
        ? lectura
        : null;

  const cargarVentas = useCallback(
    async (signal?: AbortSignal) => {
      if (!user) return;
      try {
        const listado = await listarVentas(await user.getIdToken(), undefined, signal);
        setVentas({ kind: "listo", listado });
      } catch {
        if (!signal?.aborted) setVentas({ kind: "error" });
      }
    },
    [user],
  );

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarVentas(t, undefined, controller.signal))
      .then((listado) => setVentas({ kind: "listo", listado }))
      .catch(() => {
        if (!controller.signal.aborted) setVentas({ kind: "error" });
      });
    return () => controller.abort();
  }, [user]);

  useEffect(() => {
    if (!user || idEnlazado === null || !ES_ID.test(idEnlazado)) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerVenta(t, idEnlazado, controller.signal))
      .then((venta) => {
        if (!controller.signal.aborted) setLectura({ id: idEnlazado, kind: "listo", venta });
      })
      .catch((e) => {
        if (controller.signal.aborted) return;
        setLectura({ id: idEnlazado, kind: e instanceof ApiError && e.status === 404 ? "no-existe" : "error" });
      });
    return () => controller.abort();
  }, [user, idEnlazado, intento]);

  // El botón de anular está debajo del comprobante y desaparece: en el celular "Anulada" quedaría arriba, fuera de la vista.
  useEffect(() => {
    if (lectura?.kind !== "listo" || !lectura.anuladaAca) return;
    tituloEnlazada.current?.focus({ preventScroll: true });
    tituloEnlazada.current?.scrollIntoView?.({ block: "nearest", behavior: animacionesActivas() ? "smooth" : "auto" });
  }, [lectura]);

  /** Saca `?venta=` de la dirección: se deja de ver esa venta y al recargar no vuelve. */
  function quitarEnlazada() {
    if (idEnlazado === null) return;
    setAnulando((actual) => (actual?.enComprobante ? null : actual));
    window.history.replaceState(null, "", "/mostrador");
  }

  function verComprobante(venta: VentaDeMostrador) {
    quitarEnlazada();
    setComprobante(venta);
  }

  function nuevaVenta() {
    quitarEnlazada();
    setComprobante(null);
    buscador.current?.focus();
  }

  function agregar(opcion: VarianteParaVender) {
    setError(null);
    setComprobante(null);
    setLineas((actuales) => {
      const existente = actuales.find((l) => l.varianteId === opcion.varianteId);
      if (existente) {
        return actuales.map((l) =>
          l.varianteId === opcion.varianteId ? { ...l, cantidad: Math.min(l.cantidad + 1, l.disponible) } : l,
        );
      }
      return actuales.length >= LIMITES_VENTA.itemsMax ? actuales : [...actuales, { ...opcion, cantidad: 1, precioTexto: "" }];
    });
  }

  async function buscar(evento: FormEvent) {
    evento.preventDefault();
    const limpio = texto.trim();
    if (!limpio || !user) return;
    setBusqueda({ kind: "buscando" });
    try {
      const opciones = await buscarParaVender(await user.getIdToken(), limpio);
      // Escáner: un SKU exacto con stock se agrega solo y el buscador queda listo para el próximo.
      const exacta = opciones.find((o) => o.sku.toUpperCase() === limpio.toUpperCase());
      if (exacta && exacta.disponible > 0) {
        agregar(exacta);
        setTexto("");
        setBusqueda(null);
        buscador.current?.focus();
        return;
      }
      setBusqueda({ kind: "listo", texto: limpio, opciones });
    } catch (e) {
      setBusqueda({ kind: "error", mensaje: mensajeDeError(e) });
    }
  }

  function cambiarCantidad(varianteId: string, delta: number) {
    setError(null);
    setLineas((actuales) =>
      actuales.map((l) =>
        l.varianteId === varianteId
          ? { ...l, cantidad: Math.max(LIMITES_VENTA.cantidadMin, Math.min(l.cantidad + delta, l.disponible, LIMITES_VENTA.cantidadMax)) }
          : l,
      ),
    );
  }

  const total = redondear(lineas.reduce((suma, l) => (Number.isNaN(precioDe(l)) ? suma : suma + precioDe(l) * l.cantidad), 0));

  async function cobrar() {
    if (!user) return;
    if (lineas.length === 0) return setError("Agregá al menos un producto.");
    if (!metodo) return setError("Elegí el método de pago.");
    const invalida = lineas.find((l) => Number.isNaN(precioDe(l)));
    if (invalida) {
      return setError(`El precio de ${nombreDe(invalida)} tiene que ser mayor a cero y no superar ${formatearMonto(invalida.precio)}.`);
    }

    setCobrando(true);
    setError(null);
    try {
      const venta = await registrarVenta(await user.getIdToken(), {
        items: lineas.map((l) => {
          const precio = precioDe(l);
          return precio < l.precio
            ? { varianteId: l.varianteId, cantidad: l.cantidad, precioUnitario: precio }
            : { varianteId: l.varianteId, cantidad: l.cantidad };
        }),
        metodoPago: metodo,
        nota: nota.trim() || undefined,
      });
      verComprobante(venta);
      setLineas([]);
      setMetodo(null);
      setNota("");
      setBusqueda(null);
      void cargarVentas();
    } catch (e) {
      setError(mensajeDeError(e));
    } finally {
      setCobrando(false);
    }
  }

  async function confirmarAnulacion() {
    if (!user || !anulando) return;
    const motivo = anulando.motivo.trim();
    if (motivo.length < LIMITES_VENTA.motivoMin) {
      return setAnulando({ ...anulando, error: `Escribí el motivo (al menos ${LIMITES_VENTA.motivoMin} caracteres).` });
    }
    setAnulando({ ...anulando, enviando: true, error: null });
    try {
      const anulada = await anularVenta(await user.getIdToken(), anulando.id, motivo);
      setAnulando(null);
      if (comprobante?.id === anulada.id) setComprobante(anulada);
      setLectura((actual) =>
        actual?.kind === "listo" && actual.venta.id === anulada.id
          ? { ...actual, venta: anulada, anuladaAca: anulando.enComprobante }
          : actual,
      );
      void cargarVentas();
    } catch (e) {
      setAnulando({ ...anulando, enviando: false, error: mensajeDeError(e) });
    }
  }

  const enCarrito = new Set(lineas.map((l) => l.varianteId));

  const formularioDeAnulacion = (v: VentaDeMostrador, anulando: Anulacion) => (
    <div className="mostrador-anular no-imprimir">
      <div className="field">
        <label htmlFor={`motivo-${v.id}`}>Motivo de la anulación de {v.numero}</label>
        <input
          id={`motivo-${v.id}`}
          value={anulando.motivo}
          maxLength={LIMITES_VENTA.motivoMax}
          disabled={anulando.enviando}
          onChange={(e) => setAnulando({ ...anulando, motivo: e.target.value, error: null })}
        />
      </div>
      {anulando.error && (
        <p className="form-error" role="alert">
          {anulando.error}
        </p>
      )}
      <div className="form-actions">
        <button type="button" className="btn btn-quiet" disabled={anulando.enviando} onClick={() => setAnulando(null)}>
          No anular
        </button>
        <button
          type="button"
          className="btn"
          disabled={anulando.enviando || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => void confirmarAnulacion()}
        >
          {anulando.enviando ? "Anulando…" : "Anular y devolver stock"}
        </button>
      </div>
    </div>
  );

  return (
    <main className="shell shell-wide mostrador">
      <header className="panel-head no-imprimir">
        <Marca />
        <SessionBar />
      </header>

      <div className="no-imprimir">
        <BackLink href="/panel">Volver al panel</BackLink>
        <PestanasDeSeccion ruta="/mostrador" />
        <h1 className="page-title">Mostrador</h1>
      </div>

      {idEnlazado === null && comprobante && <Comprobante venta={comprobante} onNueva={nuevaVenta} />}

      {idEnlazado !== null && enlazada === null && (
        <p className="gate-message no-imprimir" role="status">
          Cargando la venta…
        </p>
      )}
      {enlazada?.kind === "no-existe" && (
        <p className="form-error no-imprimir" role="alert">
          No encontramos esa venta.
        </p>
      )}
      {enlazada?.kind === "error" && (
        <p className="form-error no-imprimir" role="alert">
          No se pudo cargar la venta.{" "}
          <button
            type="button"
            className="btn btn-quiet btn-small"
            onClick={() => {
              setLectura(null);
              setIntento((n) => n + 1);
            }}
          >
            Reintentar
          </button>
        </p>
      )}
      {enlazada?.kind === "listo" && (
        <Comprobante
          venta={enlazada.venta}
          tituloRef={tituloEnlazada}
          onNueva={nuevaVenta}
          onAnular={
            puedeAnular && enlazada.venta.estado !== "anulada" && !anulando?.enComprobante
              ? () => setAnulando({ id: enlazada.venta.id, enComprobante: true, motivo: "", enviando: false, error: null })
              : undefined
          }
        >
          {anulando?.enComprobante && formularioDeAnulacion(enlazada.venta, anulando)}
        </Comprobante>
      )}

      <section aria-label="Nueva venta" className="client-form no-imprimir">
        <form className="search mostrador-buscador" role="search" onSubmit={(e) => void buscar(e)}>
          <label htmlFor="mostrador-busqueda" className="sr-only">
            Buscar producto
          </label>
          <input
            id="mostrador-busqueda"
            ref={buscador}
            type="search"
            // Con una venta para ver, el foco acá correría la pantalla y abriría el teclado.
            autoFocus={idEnlazado === null}
            autoComplete="off"
            enterKeyHint="search"
            value={texto}
            maxLength={LIMITES_VENTA.busquedaMax}
            disabled={cobrando}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Nombre, modelo o SKU (o escaneá)"
          />
          <button type="submit" className="btn" disabled={cobrando || !texto.trim()}>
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
            <ul className="client-list mostrador-resultados" aria-label="Resultados de la búsqueda">
              {busqueda.opciones.map((o) => (
                <li key={o.varianteId} className="client-row">
                  <span className="client-name">
                    {nombreDe(o)}{" "}
                    <span className="client-meta">
                      {o.sku} · {o.disponible > 0 ? `quedan ${o.disponible}` : "sin stock"}
                    </span>
                  </span>
                  <span className="client-phone">
                    <strong className="num">{formatearMonto(o.precio)}</strong>{" "}
                    <button
                      type="button"
                      className="btn btn-quiet btn-small"
                      aria-label={`Agregar ${nombreDe(o)}`}
                      disabled={cobrando || o.disponible === 0}
                      onClick={() => agregar(o)}
                    >
                      {enCarrito.has(o.varianteId) ? "+1" : "Agregar"}
                    </button>
                  </span>
                </li>
              ))}
            </ul>
          ))}

        {lineas.length === 0 ? (
          <p className="list-count">Buscá un producto y tocá &quot;Agregar&quot;.</p>
        ) : (
          <ul className="mostrador-lineas" aria-label="Productos de la venta">
            {lineas.map((l) => {
              const precio = precioDe(l);
              return (
                <li key={l.varianteId} className="mostrador-linea" aria-label={nombreDe(l)}>
                  <div className="mostrador-linea-nombre">
                    <span>{l.productoNombre}</span>
                    <span className="client-meta">
                      {l.varianteNombre} · {l.sku}
                    </span>
                  </div>
                  <div className="mostrador-cantidad" role="group" aria-label={`Cantidad de ${nombreDe(l)}`}>
                    <button
                      type="button"
                      className="btn btn-quiet"
                      aria-label={`Una menos de ${nombreDe(l)}`}
                      disabled={cobrando}
                      onClick={() => (l.cantidad <= 1 ? setLineas((a) => a.filter((x) => x.varianteId !== l.varianteId)) : cambiarCantidad(l.varianteId, -1))}
                    >
                      −
                    </button>
                    <output aria-live="polite">{l.cantidad}</output>
                    <button
                      type="button"
                      className="btn btn-quiet"
                      aria-label={`Una más de ${nombreDe(l)}`}
                      disabled={cobrando || l.cantidad >= l.disponible}
                      onClick={() => cambiarCantidad(l.varianteId, 1)}
                    >
                      +
                    </button>
                  </div>
                  <strong className="num mostrador-subtotal">
                    {Number.isNaN(precio) ? "—" : formatearMonto(redondear(precio * l.cantidad))}
                  </strong>
                  {puedeDescontar && (
                    <div className="mostrador-precio">
                      <CampoMonto
                        id={`mostrador-precio-${l.varianteId}`}
                        etiqueta="Precio por unidad"
                        valor={l.precioTexto}
                        deshabilitado={cobrando}
                        onCambio={(v) =>
                          setLineas((a) => a.map((x) => (x.varianteId === l.varianteId ? { ...x, precioTexto: v } : x)))
                        }
                        descripcion={`Lista: ${formatearMonto(l.precio)}. Vacío = precio de lista.`}
                      />
                    </div>
                  )}
                  {!puedeDescontar && <span className="client-meta">{formatearMonto(l.precio)} c/u</span>}
                  <button
                    type="button"
                    className="btn btn-quiet btn-small"
                    aria-label={`Quitar ${nombreDe(l)}`}
                    disabled={cobrando}
                    onClick={() => setLineas((a) => a.filter((x) => x.varianteId !== l.varianteId))}
                  >
                    Quitar
                  </button>
                </li>
              );
            })}
          </ul>
        )}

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
              onClick={() => {
                setError(null);
                setMetodo(m.codigo);
              }}
            >
              {m.corto}
            </button>
          ))}
        </fieldset>

        <div className="field">
          <label htmlFor="mostrador-nota">Nota (opcional)</label>
          <input
            id="mostrador-nota"
            value={nota}
            maxLength={LIMITES_VENTA.notaMax}
            disabled={cobrando}
            onChange={(e) => setNota(e.target.value)}
          />
        </div>

        {error && (
          <p className="form-error" role="alert">
            {error}
          </p>
        )}

        <button
          type="button"
          className="btn mostrador-cobrar"
          disabled={cobrando || lineas.length === 0 || !puedeGuardar}
          title={tituloSinConexion(puedeGuardar)}
          onClick={() => void cobrar()}
        >
          {cobrando ? "Cobrando…" : `Cobrar ${formatearMonto(total)}`}
        </button>
      </section>

      <section aria-label="Ventas de hoy" className="client-form no-imprimir">
        <h2 className="client-form-title">Ventas de hoy</h2>
        {ventas.kind === "cargando" && (
          <p className="gate-message" role="status">
            Cargando ventas…
          </p>
        )}
        {ventas.kind === "error" && (
          <p className="form-error" role="alert">
            No se pudieron cargar las ventas de hoy.{" "}
            <button type="button" className="btn btn-quiet btn-small" onClick={() => void cargarVentas()}>
              Reintentar
            </button>
          </p>
        )}
        {ventas.kind === "listo" && (
          <>
            <p className="mostrador-total">
              <span>
                {ventas.listado.resumen.ventas} {ventas.listado.resumen.ventas === 1 ? "venta" : "ventas"}
              </span>{" "}
              <strong>{formatearMonto(ventas.listado.resumen.total)}</strong>
            </p>
            {ventas.listado.resumen.porMetodo.length > 0 && (
              <ul className="mostrador-por-metodo" aria-label="Total por método de pago">
                {ventas.listado.resumen.porMetodo.map((m) => (
                  <li key={m.metodo}>
                    <span>{m.nombre}</span> <span className="num">{formatearMonto(m.total)}</span>
                  </li>
                ))}
              </ul>
            )}
            {ventas.listado.resumen.anuladas > 0 && (
              <p className="client-meta">
                {ventas.listado.resumen.anuladas} {ventas.listado.resumen.anuladas === 1 ? "anulada" : "anuladas"} (no suman).
              </p>
            )}
            {ventas.listado.ventas.items.length === 0 ? (
              <p className="list-count">Todavía no hay ventas hoy.</p>
            ) : (
              <ul className="client-list" aria-label="Ventas del día">
                {ventas.listado.ventas.items.map((v) => (
                  <li key={v.id} className="client-row mostrador-venta">
                    <span className="client-name">
                      {v.numero} <span className="client-meta">{horaDe(v.registradaEn)}</span>
                      {v.estado === "anulada" && <span className="mostrador-anulada"> · Anulada</span>}
                      <span className="client-meta">
                        {" "}
                        · {v.unidades} {v.unidades === 1 ? "unidad" : "unidades"} · {nombreDeMetodo(v.metodoPago)}
                      </span>
                    </span>
                    <span className="client-phone">
                      <strong className={`num ${v.estado === "anulada" ? "mostrador-tachado" : ""}`}>
                        {formatearMonto(v.total)}
                      </strong>{" "}
                      <button type="button" className="btn btn-quiet btn-small" onClick={() => verComprobante(v)}>
                        Ver
                      </button>
                      {puedeAnular && v.estado !== "anulada" && !(anulando?.id === v.id && !anulando.enComprobante) && (
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          aria-label={`Anular ${v.numero}`}
                          onClick={() => setAnulando({ id: v.id, enComprobante: false, motivo: "", enviando: false, error: null })}
                        >
                          Anular
                        </button>
                      )}
                    </span>
                    {anulando?.id === v.id && !anulando.enComprobante && formularioDeAnulacion(v, anulando)}
                  </li>
                ))}
              </ul>
            )}
          </>
        )}
      </section>
    </main>
  );
}

function Comprobante({
  venta,
  tituloRef,
  onNueva,
  onAnular,
  children,
}: {
  venta: VentaDeMostrador;
  /** Con esto el título puede recibir el foco. */
  tituloRef?: Ref<HTMLHeadingElement>;
  onNueva: () => void;
  /** Sin esto no se ofrece anular. */
  onAnular?: () => void;
  children?: ReactNode;
}) {
  return (
    <section aria-label="Comprobante" className="client-form mostrador-comprobante">
      <h2 className="client-form-title" ref={tituloRef} tabIndex={tituloRef ? -1 : undefined}>
        {/* Un solo bloque: el título es flex y, sueltos, cada pedazo se partía por su lado. */}
        <span>
          Comprobante <span className="fin-nowrap">{venta.numero}</span>
          {venta.estado === "anulada" && (
            <>
              {" "}
              <span className="mostrador-anulada fin-nowrap">· Anulada</span>
            </>
          )}
        </span>
      </h2>
      <p className="client-meta">{fechaYHoraDe(venta.registradaEn)}</p>
      <ul className="mostrador-comprobante-items">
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
      <p className="client-meta">Pago: {nombreDeMetodo(venta.metodoPago)}</p>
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
        <button type="button" className="btn" onClick={onNueva}>
          Nueva venta
        </button>
      </div>
      {children}
    </section>
  );
}
