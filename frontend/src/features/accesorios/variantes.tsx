"use client";

import { useEffect, useState, type FormEvent } from "react";
import { CampoMonto } from "@/components/campo-monto";
import { useAuth } from "@/features/auth/auth-provider";
import { montoEnRango } from "@/features/celulares/api";
import type { Pagina } from "@/features/clientes/api";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { PrecioFijo } from "@/features/precios/precio-fijo";
import { guardarSinTocarElPrecio } from "@/features/precios/reglas";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { useAlSalir } from "@/lib/pantalla-conservada";
import {
  LIMITES,
  TIPOS_DE_MOVIMIENTO,
  actualizarVariante,
  agregarVariante,
  exigeMotivo,
  listarMovimientos,
  nombreDeTipoDeMovimiento,
  registrarMovimiento,
  reservadasDe,
  signoDeMovimiento,
  type Movimiento,
  type Producto,
  type TipoDeMovimientoManual,
  type Variante,
} from "./api";
import { montoParaCampo, parsearEntero, parsearMonto } from "./monto";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

const MENSAJE_MONTO =
  'escrito como "40.000" o "1.500,50", y no puede superar 99.999.999,99';

const formatoFecha = new Intl.DateTimeFormat("es-AR", {
  dateStyle: "medium",
  timeStyle: "short",
});

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

const unidades = (n: number) => `${n} ${n === 1 ? "unidad" : "unidades"}`;

/** Entero de un campo, o NaN si no lo es ("1.000" son mil). */
const entero = parsearEntero;

function mensajeDeError(
  error: unknown,
  sinPermiso: string,
  porDefecto: string,
): string {
  if (error instanceof ApiError && error.status === 403) return sinPermiso;
  if (error instanceof ApiError && error.status >= 400 && error.status < 500)
    return error.message;
  return porDefecto;
}

type Panel =
  | { kind: "agregar" }
  | { kind: "editar"; varianteId: string }
  | { kind: "mover"; varianteId: string }
  | { kind: "movimientos"; varianteId: string };

type Props = {
  producto: Producto;
  /** Alta y edición de variantes (`accesorios.gestionar`, producto no archivado). */
  puedeGestionar: boolean;
  /** `precios.definir`: sin él las variantes se editan menos el precio, y no se agregan (no pueden quedar sin precio). */
  puedeDefinirPrecio: boolean;
  /** Movimientos de stock (`accesorios.stock`, producto no archivado). */
  puedeMoverStock: boolean;
  /** Columna y campos de costo (`accesorios.ver_costos` o `repuestos.ver_costos`). */
  puedeVerCostos: boolean;
  /** Columna y campo del stock mínimo (`accesorios.stock_minimo`); sin él solo se ve el aviso de stock bajo. */
  puedeStockMinimo?: boolean;
  /** "accesorio" o "repuesto", para las etiquetas. */
  singular?: string;
  /** Base de las lecturas de movimientos (`/api/v1/accesorios` o `/api/v1/repuestos`). */
  lecturas?: string;
  /** Ficha actualizada que devolvió el backend. */
  onProducto: (producto: Producto) => void;
  /** Volver a pedir la ficha (p. ej. si el stock cambió mientras tanto). */
  onRecargar: () => void;
};

/** Variantes del accesorio: tabla con precio, costo (con permiso) y stock, y sus acciones por fila. */
export function VariantesAccesorio({
  producto,
  puedeGestionar,
  puedeDefinirPrecio,
  puedeMoverStock,
  puedeVerCostos,
  puedeStockMinimo = false,
  singular = "accesorio",
  lecturas,
  onProducto,
  onRecargar,
}: Props) {
  const [panel, setPanel] = useState<Panel | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));

  const variante =
    panel && panel.kind !== "agregar"
      ? producto.variantes.find((v) => v.id === panel.varianteId)
      : undefined;

  function abrir(p: Panel) {
    setMensaje(null);
    setPanel(p);
  }

  function listo(actualizado: Producto, texto: string) {
    setPanel(null);
    setMensaje(texto);
    onProducto(actualizado);
  }

  return (
    <section
      aria-label={`Variantes del ${singular}`}
      className="client-form ficha-variantes"
    >
      <div className="section-head">
        <h2 className="client-form-title">Variantes</h2>
        {puedeGestionar && puedeDefinirPrecio && panel?.kind !== "agregar" && (
          <button
            type="button"
            className="btn btn-quiet"
            onClick={() => abrir({ kind: "agregar" })}
          >
            Agregar variante
          </button>
        )}
      </div>

      {mensaje && (
        <p className="identity" data-state="ok" role="status">
          {mensaje}
        </p>
      )}
      {puedeGestionar && !puedeDefinirPrecio && (
        <p className="list-count">
          Las variantes nuevas las agrega Gestión, porque llevan precio.
        </p>
      )}

      {producto.variantes.length === 0 ? (
        <p className="list-count">
          Todavía no tiene variantes. Cada variante lleva su precio y su stock
          (por ejemplo, un color).
        </p>
      ) : (
        <div className="tabla-variantes-marco">
          <table className="tabla-variantes">
            <caption className="sr-only">
              Variantes de {producto.nombre}
            </caption>
            <thead>
              <tr>
                <th scope="col">Variante</th>
                <th scope="col" className="num">
                  Precio
                </th>
                {puedeVerCostos && (
                  <th scope="col" className="num">
                    Costo
                  </th>
                )}
                <th scope="col" className="num">
                  Stock
                </th>
                {puedeStockMinimo && (
                  <th scope="col" className="num">
                    Mínimo
                  </th>
                )}
                <th scope="col">
                  <span className="sr-only">Acciones</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {producto.variantes.map((v) => (
                <tr key={v.id} data-inactiva={!v.activa || undefined}>
                  <th scope="row" className="variante-nombre">
                    <span>{v.nombre}</span>{" "}
                    <span className="variante-meta">
                      <code>{v.sku}</code>
                      {!v.activa && (
                        <span className="variante-inactiva">Inactiva</span>
                      )}
                    </span>
                  </th>
                  <td className="num">{formatearMonto(v.precio)}</td>
                  {puedeVerCostos && (
                    <td className="num">
                      {v.costo === null ? "—" : formatearMonto(v.costo)}
                    </td>
                  )}
                  <td className="num">
                    <span className="stock-celda">
                      {v.stockActual}
                      {reservadasDe(v) > 0 && " "}
                      {reservadasDe(v) > 0 && (
                        <span className="client-meta stock-reservado">
                          ({reservadasDe(v)}{" "}
                          {reservadasDe(v) === 1 ? "reservada" : "reservadas"})
                        </span>
                      )}
                      {v.activa && v.stockActual === 0 ? (
                        <span className="stock-aviso" data-nivel="sin">
                          Sin stock
                        </span>
                      ) : (
                        v.stockBajo && <span className="stock-aviso">Bajo</span>
                      )}
                    </span>
                  </td>
                  {puedeStockMinimo && (
                    <td className="num">{v.stockMinimo ?? "—"}</td>
                  )}
                  <td>
                    <span className="tabla-variantes-acciones">
                      {puedeGestionar && (
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          aria-label={`Editar ${v.nombre}`}
                          onClick={() =>
                            abrir({ kind: "editar", varianteId: v.id })
                          }
                        >
                          Editar
                        </button>
                      )}
                      {puedeMoverStock && (
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          aria-label={`Mover stock de ${v.nombre}`}
                          onClick={() =>
                            abrir({ kind: "mover", varianteId: v.id })
                          }
                        >
                          Mover stock
                        </button>
                      )}
                      <button
                        type="button"
                        className="btn btn-quiet btn-small"
                        aria-label={`Ver movimientos de ${v.nombre}`}
                        onClick={() =>
                          abrir({ kind: "movimientos", varianteId: v.id })
                        }
                      >
                        Movimientos
                      </button>
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {panel?.kind === "agregar" && (
        <VarianteForm
          productoId={producto.id}
          puedeDefinirPrecio={puedeDefinirPrecio}
          puedeVerCostos={puedeVerCostos}
          puedeStockMinimo={puedeStockMinimo}
          onGuardado={(p, nombre) => listo(p, `Variante agregada: ${nombre}.`)}
          onCancelar={() => setPanel(null)}
        />
      )}
      {panel?.kind === "editar" && variante && (
        <VarianteForm
          key={variante.id}
          productoId={producto.id}
          inicial={variante}
          puedeDefinirPrecio={puedeDefinirPrecio}
          puedeVerCostos={puedeVerCostos}
          puedeStockMinimo={puedeStockMinimo}
          onGuardado={(p, nombre) => listo(p, `Cambios guardados: ${nombre}.`)}
          onCancelar={() => setPanel(null)}
        />
      )}
      {panel?.kind === "mover" && variante && (
        <MoverStock
          key={variante.id}
          productoId={producto.id}
          variante={variante}
          puedeVerCostos={puedeVerCostos}
          onRegistrado={(p, resultante) =>
            listo(
              p,
              `Movimiento registrado: ${variante.nombre} quedó en ${unidades(resultante)}.`,
            )
          }
          onVolver={() => setPanel(null)}
          onDesactualizado={onRecargar}
        />
      )}
      {panel?.kind === "movimientos" && variante && (
        <MovimientosDeVariante
          key={variante.id}
          productoId={producto.id}
          variante={variante}
          lecturas={lecturas}
          onCerrar={() => setPanel(null)}
        />
      )}
    </section>
  );
}

/** Alta (con stock inicial) o edición (sin stock: el stock se mueve solo con movimientos) de una variante. */
function VarianteForm({
  productoId,
  inicial,
  puedeDefinirPrecio,
  puedeVerCostos,
  puedeStockMinimo,
  onGuardado,
  onCancelar,
}: {
  productoId: string;
  inicial?: Variante;
  puedeDefinirPrecio: boolean;
  puedeVerCostos: boolean;
  puedeStockMinimo: boolean;
  onGuardado: (producto: Producto, nombre: string) => void;
  onCancelar: () => void;
}) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const editando = inicial !== undefined;
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [precioTexto, setPrecioTexto] = useState(
    montoParaCampo(inicial?.precio),
  );
  const [costoTexto, setCostoTexto] = useState(montoParaCampo(inicial?.costo));
  // El de cuando se abrió: si la ficha se actualiza mientras tanto, lo escrito se sigue comparando con lo que se vio.
  const [costoAlAbrir] = useState(costoTexto);
  const titulo = editando
    ? `Editar variante ${inicial.nombre}`
    : "Agregar variante";

  async function onSubmit(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const datos = new FormData(evento.currentTarget);
    const texto = (campo: string) => String(datos.get(campo) ?? "").trim();

    const nombre = texto("nombre");
    const sku = texto("sku");
    const precio = puedeDefinirPrecio ? parsearMonto(precioTexto) : inicial?.precio;
    const costo = puedeVerCostos ? parsearMonto(costoTexto) : undefined;
    const tocoElCosto = costo !== parsearMonto(costoAlAbrir);
    // Sin el permiso el campo no está y no se manda: el backend deja el actual (0 en una variante nueva).
    const stockMinimo = !puedeStockMinimo
      ? undefined
      : texto("stockMinimo") === ""
        ? 0
        : entero(texto("stockMinimo"));
    const stockInicial =
      editando || texto("stockInicial") === ""
        ? 0
        : entero(texto("stockInicial"));

    if (nombre.length < 1 || nombre.length > LIMITES.varianteNombreMax) {
      return setError(
        `El nombre de la variante tiene que tener entre 1 y ${LIMITES.varianteNombreMax} caracteres.`,
      );
    }
    if (editando && !sku) return setError("El SKU no puede quedar vacío.");
    if (precio === undefined || !(precio > 0) || !montoEnRango(precio)) {
      return setError(
        `El precio tiene que ser mayor a cero, ${MENSAJE_MONTO}.`,
      );
    }
    if (tocoElCosto && costo !== undefined && (!(costo > 0) || !montoEnRango(costo))) {
      return setError(`El costo tiene que ser mayor a cero, ${MENSAJE_MONTO}.`);
    }
    if (
      stockMinimo !== undefined &&
      !(stockMinimo >= 0 && stockMinimo <= LIMITES.stockMinimoMax)
    ) {
      return setError(
        `El stock mínimo es un número entero de 0 a ${LIMITES.stockMinimoMax}.`,
      );
    }
    if (!(stockInicial >= 0))
      return setError("El stock inicial es un número entero, 0 o más.");

    setEnviando(true);
    setError(null);
    try {
      const token = await user.getIdToken();
      const editar = (conPrecio: { precio?: number }) =>
        actualizarVariante(token, productoId, inicial!.id, {
          nombre,
          sku,
          ...conPrecio,
          ...(puedeVerCostos && (tocoElCosto ? { costo: costo ?? null } : { actualizarCosto: false })),
          ...(stockMinimo !== undefined ? { stockMinimo } : {}),
          activa: datos.get("activa") === "on",
        });
      const producto = editando
        ? puedeDefinirPrecio
          ? await editar({ precio })
          : await guardarSinTocarElPrecio(
              () => editar({ precio }),
              () => editar({}),
            )
        : await agregarVariante(token, productoId, {
            nombre,
            sku: sku || undefined,
            precio,
            costo,
            ...(stockMinimo !== undefined ? { stockMinimo } : {}),
            stockInicial: stockInicial > 0 ? stockInicial : undefined,
          });
      onGuardado(producto, nombre);
    } catch (e) {
      setError(
        mensajeDeError(
          e,
          editando
            ? "Tu rol no permite editar variantes."
            : "Tu rol no permite agregar variantes.",
          "No se pudo guardar la variante. Verificá la conexión e intentá de nuevo.",
        ),
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form
      className="client-form"
      onSubmit={(e) => void onSubmit(e)}
      aria-label={titulo}
    >
      <h3 className="client-form-title">{titulo}</h3>
      <div className="form-grid">
        <div className="field">
          <label htmlFor="variante-nombre">Nombre</label>
          <input
            id="variante-nombre"
            name="nombre"
            required
            maxLength={LIMITES.varianteNombreMax}
            defaultValue={inicial?.nombre}
            placeholder="Ej.: Negro, 20 W, iPhone 15 · Lila"
          />
        </div>
        <div className="field">
          <label htmlFor="variante-sku">
            {editando ? "SKU" : "SKU (opcional)"}
          </label>
          <input
            id="variante-sku"
            name="sku"
            required={editando}
            maxLength={LIMITES.skuMax}
            autoComplete="off"
            spellCheck={false}
            defaultValue={inicial?.sku}
            placeholder={
              editando ? undefined : "Si lo dejás vacío se genera solo"
            }
          />
        </div>
        {puedeDefinirPrecio ? (
          <CampoMonto
            id="variante-precio"
            etiqueta="Precio"
            valor={precioTexto}
            onCambio={setPrecioTexto}
            requerido
          />
        ) : (
          <PrecioFijo etiqueta="Precio" monto={inicial?.precio ?? null} />
        )}
        {puedeVerCostos && (
          <CampoMonto
            id="variante-costo"
            etiqueta="Costo (opcional)"
            valor={costoTexto}
            onCambio={setCostoTexto}
          />
        )}
        {puedeStockMinimo && (
          <div className="field">
            <label htmlFor="variante-minimo">Stock mínimo</label>
            <input
              id="variante-minimo"
              name="stockMinimo"
              type="number"
              inputMode="numeric"
              min={0}
              max={LIMITES.stockMinimoMax}
              step={1}
              defaultValue={inicial?.stockMinimo ?? 0}
            />
          </div>
        )}
        {!editando && (
          <div className="field">
            <label htmlFor="variante-stock-inicial">Stock inicial</label>
            <input
              id="variante-stock-inicial"
              name="stockInicial"
              type="number"
              inputMode="numeric"
              min={0}
              step={1}
              defaultValue={0}
            />
          </div>
        )}
        {editando && (
          <div className="field">
            <label className="chip">
              <input
                type="checkbox"
                name="activa"
                defaultChecked={inicial.activa}
              />
              <span>Activa</span>
            </label>
          </div>
        )}
      </div>
      {editando && (
        <p className="client-meta">
          El stock no se edita acá: usá &quot;Mover stock&quot;.
        </p>
      )}

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando
            ? "Guardando…"
            : editando
              ? "Guardar cambios"
              : "Guardar variante"}
        </button>
        <button type="button" className="btn btn-quiet" onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}

const TIPOS_MANUALES = TIPOS_DE_MOVIMIENTO.filter((t) => t.codigo !== "venta");

/** Etiqueta de cada tipo en el selector. */
const ETIQUETA_DE_TIPO: Record<TipoDeMovimientoManual, string> = {
  ingreso: "Ingreso (compra o reposición)",
  ajuste_positivo: "Ajuste positivo",
  ajuste_negativo: "Ajuste negativo",
  devolucion: "Devolución",
};

/**
 * Diálogo para registrar un movimiento de stock: tipo, cantidad, motivo (obligatorio en ajustes) y costo unitario en
 * ingresos (con permiso). Antes de confirmar muestra cómo va a quedar el stock.
 */
function MoverStock({
  productoId,
  variante,
  puedeVerCostos,
  onRegistrado,
  onVolver,
  onDesactualizado,
}: {
  productoId: string;
  variante: Variante;
  puedeVerCostos: boolean;
  onRegistrado: (producto: Producto, resultante: number) => void;
  onVolver: () => void;
  onDesactualizado: () => void;
}) {
  const { user } = useAuth();
  const [tipo, setTipo] = useState<TipoDeMovimientoManual>("ingreso");
  const [cantidadTexto, setCantidadTexto] = useState("");
  const [motivo, setMotivo] = useState("");
  const [costoTexto, setCostoTexto] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const cantidad = entero(cantidadTexto);
  const cantidadValida = cantidad > 0;
  const resultante = cantidadValida
    ? variante.stockActual + signoDeMovimiento(tipo) * cantidad
    : null;
  const conMotivo = exigeMotivo(tipo);
  const conCosto = tipo === "ingreso" && puedeVerCostos;

  async function confirmar() {
    if (!user) return;
    const textoMotivo = motivo.trim();
    const costo = conCosto ? parsearMonto(costoTexto) : undefined;
    if (!cantidadValida)
      return setError(
        "La cantidad tiene que ser un número entero mayor a cero.",
      );
    if (resultante !== null && resultante < 0) {
      return setError(
        `No alcanza el stock: hay ${unidades(variante.stockActual)}.`,
      );
    }
    if (conMotivo && textoMotivo.length < LIMITES.motivoMin) {
      return setError(
        `En un ajuste el motivo es obligatorio (de ${LIMITES.motivoMin} a ${LIMITES.motivoMax} caracteres).`,
      );
    }
    if (textoMotivo.length > LIMITES.motivoMax)
      return setError(
        `El motivo admite hasta ${LIMITES.motivoMax} caracteres.`,
      );
    if (costo !== undefined && (!(costo > 0) || !montoEnRango(costo))) {
      return setError(
        `El costo unitario tiene que ser mayor a cero, ${MENSAJE_MONTO}.`,
      );
    }

    setEnviando(true);
    setError(null);
    try {
      const producto = await registrarMovimiento(
        await user.getIdToken(),
        productoId,
        variante.id,
        {
          tipo,
          cantidad,
          motivo: textoMotivo || undefined,
          costoUnitario: costo,
        },
      );
      const actualizada = Array.isArray(producto?.variantes)
        ? producto.variantes.find((v) => v.id === variante.id)
        : undefined;
      onRegistrado(
        producto,
        actualizada?.stockActual ?? resultante ?? variante.stockActual,
      );
    } catch (e) {
      if (e instanceof ApiError && e.problem?.codigo === "stock_insuficiente") {
        setError(
          "No hay stock suficiente para ese movimiento: el stock cambió mientras tanto. Revisá el stock actual e intentá de nuevo.",
        );
        onDesactualizado();
      } else {
        setError(
          mensajeDeError(
            e,
            "Tu rol no permite registrar movimientos de stock.",
            "No se pudo registrar el movimiento. Intentá de nuevo.",
          ),
        );
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <DialogoConfirmacion
      titulo={`Mover stock de ${variante.nombre}`}
      textoConfirmar="Registrar movimiento"
      ocupado={enviando}
      textoOcupado="Registrando…"
      onConfirmar={() => void confirmar()}
      onVolver={onVolver}
    >
      <div className="form-grid">
        <div className="field">
          <label htmlFor="movimiento-tipo">Tipo de movimiento</label>
          <select
            id="movimiento-tipo"
            value={tipo}
            disabled={enviando}
            onChange={(e) => {
              setError(null);
              setTipo(e.target.value as TipoDeMovimientoManual);
            }}
          >
            {TIPOS_MANUALES.map((t) => (
              <option key={t.codigo} value={t.codigo}>
                {ETIQUETA_DE_TIPO[t.codigo as TipoDeMovimientoManual]}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="movimiento-cantidad">Cantidad</label>
          <input
            id="movimiento-cantidad"
            type="number"
            inputMode="numeric"
            min={1}
            step={1}
            value={cantidadTexto}
            disabled={enviando}
            onChange={(e) => {
              setError(null);
              setCantidadTexto(e.target.value);
            }}
          />
        </div>
        <div className="field field-wide">
          <label htmlFor="movimiento-motivo">
            {conMotivo ? "Motivo" : "Motivo (opcional)"}
          </label>
          <input
            id="movimiento-motivo"
            value={motivo}
            maxLength={LIMITES.motivoMax}
            required={conMotivo}
            disabled={enviando}
            placeholder={
              conMotivo ? "Ej.: conteo de inventario, unidad dañada" : undefined
            }
            onChange={(e) => {
              setError(null);
              setMotivo(e.target.value);
            }}
          />
        </div>
        {conCosto && (
          <CampoMonto
            id="movimiento-costo"
            etiqueta="Costo unitario (opcional)"
            valor={costoTexto}
            deshabilitado={enviando}
            onCambio={(v) => {
              setError(null);
              setCostoTexto(v);
            }}
          />
        )}
      </div>

      <p className="list-count" aria-live="polite">
        Stock actual: {unidades(variante.stockActual)}
        {resultante !== null && resultante >= 0 && (
          <> · queda en {unidades(resultante)}</>
        )}
      </p>
      {resultante !== null && resultante < 0 && !error && (
        <p className="form-error">
          No alcanza el stock: hay {unidades(variante.stockActual)}. Bajá la
          cantidad o registrá primero un ingreso.
        </p>
      )}

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </DialogoConfirmacion>
  );
}

type EstadoMovimientos =
  | { clave: number; kind: "listo"; pagina: Pagina<Movimiento> }
  | { clave: number; kind: "sinPermiso" }
  | { clave: number; kind: "error" };

/** Movimientos de stock de una variante, paginados, el más nuevo primero. */
function MovimientosDeVariante({
  productoId,
  variante,
  lecturas,
  onCerrar,
}: {
  productoId: string;
  variante: Variante;
  lecturas?: string;
  onCerrar: () => void;
}) {
  const { user } = useAuth();
  const [page, setPage] = useState(1);
  const [estado, setEstado] = useState<EstadoMovimientos | null>(null);
  const actualizando = estado?.clave !== page;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) =>
        listarMovimientos(
          t,
          productoId,
          variante.id,
          page,
          controller.signal,
          lecturas,
        ),
      )
      .then((pagina) => setEstado({ clave: page, kind: "listo", pagina }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setEstado({
          clave: page,
          kind:
            error instanceof ApiError && error.status === 403
              ? "sinPermiso"
              : "error",
        });
      });
    return () => controller.abort();
  }, [user, productoId, variante.id, page, lecturas]);

  const pagina = estado?.kind === "listo" ? estado.pagina : null;

  return (
    <section
      aria-label={`Movimientos de ${variante.nombre}`}
      className="client-form"
    >
      <div className="section-head">
        <h3 className="client-form-title">Movimientos de {variante.nombre}</h3>
        <button
          type="button"
          className="btn btn-quiet btn-small"
          onClick={onCerrar}
        >
          Cerrar
        </button>
      </div>

      {!estado && (
        <p className="gate-message" role="status">
          Cargando movimientos…
        </p>
      )}
      {estado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los movimientos de stock.
        </p>
      )}
      {estado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudieron cargar los movimientos. Intentá de nuevo.
        </p>
      )}

      {pagina &&
        (pagina.items.length === 0 ? (
          <p className="list-count">Todavía no tiene movimientos.</p>
        ) : (
          <ol className="history-list" aria-busy={actualizando}>
            {pagina.items.map((m) => (
              <li key={m.id} className="history-item">
                <p className="history-head">
                  <strong>
                    {nombreDeTipoDeMovimiento(m.tipo)}{" "}
                    {signoDeMovimiento(m.tipo) < 0 ? "−" : "+"}
                    {m.cantidad}
                  </strong>
                  <span className="client-meta">
                    {" "}
                    · quedó en {m.stockResultante}
                    {m.usuario ? ` · por ${m.usuario}` : ""} · {fecha(m.fecha)}
                  </span>
                </p>
                {(m.motivo || m.costoUnitario !== null) && (
                  <ul className="history-changes">
                    {m.motivo && <li>{m.motivo}</li>}
                    {m.costoUnitario !== null && (
                      <li>Costo unitario: {formatearMonto(m.costoUnitario)}</li>
                    )}
                  </ul>
                )}
              </li>
            ))}
          </ol>
        ))}

      {pagina && pagina.totalPages > 1 && (
        <nav
          className="pager"
          aria-label={`Páginas de movimientos de ${variante.nombre}`}
        >
          <button
            type="button"
            className="btn btn-quiet"
            disabled={pagina.page <= 1 || actualizando}
            onClick={() => setPage((p) => p - 1)}
          >
            Anterior
          </button>
          <span>
            Página {pagina.page} de {pagina.totalPages}
          </span>
          <button
            type="button"
            className="btn btn-quiet"
            disabled={pagina.page >= pagina.totalPages || actualizando}
            onClick={() => setPage((p) => p + 1)}
          >
            Siguiente
          </button>
        </nav>
      )}
    </section>
  );
}
