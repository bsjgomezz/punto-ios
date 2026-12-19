"use client";

import { useEffect, useState, type FormEvent } from "react";
import { listarAccesorios, obtenerAccesorio, type Producto } from "@/features/accesorios/api";
import { parsearMonto } from "@/features/accesorios/monto";
import { ApiError } from "@/lib/api/client";
import {
  actualizarAjustesDePresupuesto,
  AJUSTES_POR_DEFECTO,
  formatearMonto,
  nombreDeEstadoDeReserva,
  obtenerAjustesDePresupuesto,
  type AjustesDePresupuesto,
  type ReservaDeRepuesto,
} from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

const RUTA_REPUESTOS = "/api/v1/repuestos";
const PRODUCTOS_POR_BUSQUEDA = 5;

/** Un repuesto del stock elegido para el presupuesto (una variante activa de un producto de tipo repuesto). */
export type RepuestoDelStock = {
  varianteId: string;
  /** "Pantalla iPhone 13 · OLED". */
  nombre: string;
  sku: string;
  /** Lo que se puede usar sin tocar lo reservado; null si no se sabe (p. ej. al editar una versión guardada). */
  disponible: number | null;
  /** Costo promedio; null si no tiene o si el rol no puede ver costos. */
  costo: number | null;
};

function opcionesDe(producto: Producto): RepuestoDelStock[] {
  if (producto.estado === "archivado") return [];
  return producto.variantes
    .filter((v) => v.activa)
    .map((v) => ({
      varianteId: v.id,
      nombre: `${producto.nombre} · ${v.nombre}`,
      sku: v.sku,
      disponible: v.disponible ?? v.stockActual - (v.stockReservado ?? 0),
      costo: v.costo,
    }));
}

type Busqueda =
  | { kind: "buscando" }
  | { kind: "listo"; texto: string; opciones: RepuestoDelStock[] }
  | { kind: "error"; mensaje: string };

/**
 * Buscador de repuestos del stock para un ítem del presupuesto: busca en la sección Repuestos por nombre, modelo o SKU
 * y muestra cada variante con lo disponible. Elegir una la pasa a `onElegir`.
 */
export function BuscadorDeRepuestoDelStock({
  obtenerToken,
  onElegir,
  disabled,
  idCampo,
}: {
  obtenerToken: () => Promise<string>;
  onElegir: (repuesto: RepuestoDelStock) => void;
  disabled?: boolean;
  idCampo: string;
}) {
  const [texto, setTexto] = useState("");
  const [busqueda, setBusqueda] = useState<Busqueda | null>(null);

  async function buscar(evento?: FormEvent) {
    evento?.preventDefault();
    const consulta = texto.trim();
    if (!consulta) return;
    setBusqueda({ kind: "buscando" });
    try {
      const token = await obtenerToken();
      const pagina = await listarAccesorios(
        token,
        { buscar: consulta, tipo: "", estado: "", stockBajo: false, page: 1 },
        undefined,
        RUTA_REPUESTOS,
        PRODUCTOS_POR_BUSQUEDA,
      );
      const productos = await Promise.all(pagina.items.map((p) => obtenerAccesorio(token, p.id, undefined, RUTA_REPUESTOS)));
      setBusqueda({ kind: "listo", texto: consulta, opciones: productos.flatMap(opcionesDe) });
    } catch (error) {
      setBusqueda({
        kind: "error",
        mensaje:
          error instanceof ApiError && error.status === 403
            ? "Tu rol no permite ver los repuestos del stock."
            : "No se pudo buscar. Verificá la conexión e intentá de nuevo.",
      });
    }
  }

  return (
    <div className="presupuesto-buscador">
      {/* No es un <form>: el buscador vive dentro del formulario del presupuesto. Enter busca igual. */}
      <div className="search" role="search">
        <label htmlFor={idCampo} className="sr-only">
          Buscar repuesto del stock
        </label>
        <input
          id={idCampo}
          type="search"
          value={texto}
          disabled={disabled}
          placeholder="Repuesto del stock: nombre, modelo o SKU"
          onChange={(e) => setTexto(e.target.value)}
          onKeyDown={(e) => {
            if (e.key === "Enter") {
              e.preventDefault();
              void buscar();
            }
          }}
        />
        <button type="button" className="btn btn-quiet" disabled={disabled || !texto.trim()} onClick={() => void buscar()}>
          Buscar
        </button>
      </div>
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
            Ningún repuesto coincide con &quot;{busqueda.texto}&quot;.
          </p>
        ) : (
          <ul className="client-list" aria-label="Repuestos del stock encontrados">
            {busqueda.opciones.map((o) => (
              <li key={o.varianteId} className="client-row">
                <span className="client-name">
                  {o.nombre}{" "}
                  <span className="client-meta">
                    ({o.sku}) — {o.disponible === 0 ? "sin stock" : `disponible ${o.disponible}`}
                  </span>
                </span>
                <span className="client-phone">
                  <button
                    type="button"
                    className="btn btn-quiet btn-small"
                    aria-label={`Elegir ${o.nombre}`}
                    disabled={disabled}
                    onClick={() => {
                      onElegir(o);
                      setBusqueda(null);
                      setTexto("");
                    }}
                  >
                    Elegir
                  </button>
                </span>
              </li>
            ))}
          </ul>
        ))}
    </div>
  );
}

/** Estado visual de una reserva: el LED es rojo si falta stock aunque siga reservada. */
const estadoVisual = (reserva: ReservaDeRepuesto) =>
  reserva.estado === "reservada" && reserva.faltante ? "faltante" : reserva.estado;

function textoDeReserva(reserva: ReservaDeRepuesto): string {
  if (reserva.estado === "reservada" && reserva.faltante) {
    return `Falta stock: hay ${reserva.cantidadReservada} de ${reserva.cantidad}`;
  }
  return nombreDeEstadoDeReserva(reserva.estado);
}

/**
 * Bloque "Repuestos reservados" de la ficha de la orden: un LED por estado (reservada ámbar, faltante rojo, consumida
 * verde, liberada gris). No se muestra si la orden no tiene reservas.
 */
export function RepuestosReservados({ reservas }: { reservas: ReservaDeRepuesto[] }) {
  if (reservas.length === 0) return null;
  const hayFaltantes = reservas.some((r) => r.estado === "reservada" && r.faltante);
  return (
    <div className="repuestos-reservados" role="group" aria-label="Repuestos reservados">
      <h3 className="client-form-title">Repuestos reservados</h3>
      <ul className="checklist-resultado">
        {reservas.map((r) => (
          <li key={r.id}>
            {r.descripcion} × {r.cantidad}{" "}
            <span className="estado-chip reserva-chip" data-estado={estadoVisual(r)}>
              {textoDeReserva(r)}
            </span>
          </li>
        ))}
      </ul>
      {hayFaltantes && (
        <p className="presupuesto-aviso">
          Falta stock de algún repuesto: cargá la compra (o ajustá el stock) antes de marcar la reparación terminada.
        </p>
      )}
    </div>
  );
}

function mensajeDeErrorDeAjustes(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite cambiar estos ajustes.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudieron guardar los ajustes. Verificá la conexión e intentá de nuevo.";
}

/**
 * Ajustes del precio de los presupuestos (S30a-bis): multiplicador de los repuestos, mano de obra base y, para quien
 * puede bloquear, "Regular yo los montos". Con los montos regulados, quien no puede bloquear los ve pero no los cambia.
 */
export function AjustesDePrecio({
  obtenerToken,
  puedeBloquear,
}: {
  obtenerToken: () => Promise<string>;
  puedeBloquear: boolean;
}) {
  const puedeGuardar = usePuedeGuardar();
  const [ajustes, setAjustes] = useState<AjustesDePresupuesto | null>(null);
  const [multiplicador, setMultiplicador] = useState("");
  const [manoDeObra, setManoDeObra] = useState("");
  const [bloqueado, setBloqueado] = useState(false);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [guardado, setGuardado] = useState(false);

  useEffect(() => {
    let vigente = true;
    obtenerToken()
      .then((t) => obtenerAjustesDePresupuesto(t))
      .then((a) => {
        if (!vigente) return;
        setAjustes(a);
        setMultiplicador(String(a.multiplicadorRepuesto));
        setManoDeObra(String(a.manoDeObraBase));
        setBloqueado(a.bloqueado);
      })
      .catch(() => {
        if (vigente) setError("No se pudieron cargar los ajustes del presupuesto.");
      });
    return () => {
      vigente = false;
    };
  }, [obtenerToken]);

  const soloLectura = ajustes !== null && ajustes.bloqueado && !puedeBloquear;
  const multiplicadorNumero = Number(multiplicador);
  const manoDeObraNumero = parsearMonto(manoDeObra);
  const multiplicadorValido =
    multiplicador.trim() !== "" && Number.isFinite(multiplicadorNumero) && multiplicadorNumero >= 1 && multiplicadorNumero <= 10;
  const manoDeObraValida = manoDeObraNumero !== undefined && !Number.isNaN(manoDeObraNumero) && manoDeObraNumero >= 0;

  async function guardar(evento: FormEvent) {
    evento.preventDefault();
    if (!multiplicadorValido || !manoDeObraValida || soloLectura) return;
    setError(null);
    setGuardado(false);
    setGuardando(true);
    try {
      const t = await obtenerToken();
      const nuevos = await actualizarAjustesDePresupuesto(t, {
        multiplicadorRepuesto: multiplicadorNumero,
        manoDeObraBase: manoDeObraNumero!,
        bloqueado: puedeBloquear ? bloqueado : undefined,
      });
      setAjustes(nuevos);
      setGuardado(true);
    } catch (e) {
      setError(mensajeDeErrorDeAjustes(e));
    } finally {
      setGuardando(false);
    }
  }

  const ejemplo = ajustes ?? AJUSTES_POR_DEFECTO;
  return (
    <section aria-label="Ajustes del presupuesto" className="client-form">
      <h2 className="client-form-title">Precio del presupuesto</h2>
      <p className="client-meta">
        Cada repuesto se cobra a su costo × el multiplicador (incluye el envío), más la mano de obra. Ejemplo: un repuesto
        de {formatearMonto(10000)} queda en {formatearMonto(10000 * ejemplo.multiplicadorRepuesto)} +{" "}
        {formatearMonto(ejemplo.manoDeObraBase)} de mano de obra.
      </p>
      {ajustes === null && !error ? (
        <p className="gate-message" role="status">
          Cargando…
        </p>
      ) : (
        <form onSubmit={guardar}>
          <div className="client-form-grid">
            <div className="field">
              <label htmlFor="ajustes-multiplicador">Multiplicador de los repuestos</label>
              <input
                id="ajustes-multiplicador"
                type="number"
                min="1"
                max="10"
                step="0.01"
                inputMode="decimal"
                value={multiplicador}
                disabled={guardando || soloLectura}
                aria-invalid={!multiplicadorValido || undefined}
                onChange={(e) => setMultiplicador(e.target.value)}
              />
            </div>
            <div className="field">
              <label htmlFor="ajustes-mano-de-obra">Mano de obra base ($)</label>
              <input
                id="ajustes-mano-de-obra"
                inputMode="decimal"
                value={manoDeObra}
                disabled={guardando || soloLectura}
                aria-invalid={!manoDeObraValida || undefined}
                onChange={(e) => setManoDeObra(e.target.value)}
              />
            </div>
          </div>
          {puedeBloquear ? (
            <label className="checkbox-field">
              <input
                type="checkbox"
                checked={bloqueado}
                disabled={guardando}
                onChange={(e) => setBloqueado(e.target.checked)}
              />{" "}
              Regular yo los montos
              <span className="client-meta">
                {" "}
                — los técnicos ven estos montos en el presupuesto pero no los pueden cambiar.
              </span>
            </label>
          ) : (
            ajustes?.bloqueado && (
              <p className="presupuesto-aviso">Los montos están regulados: solo un administrador puede cambiarlos.</p>
            )
          )}
          {!soloLectura && (
            <div className="form-actions">
              <button
                type="submit"
                className="btn"
                disabled={guardando || !multiplicadorValido || !manoDeObraValida || !puedeGuardar}
                title={tituloSinConexion(puedeGuardar)}
              >
                {guardando ? "Guardando…" : "Guardar ajustes"}
              </button>
            </div>
          )}
          {guardado && (
            <p className="client-meta" role="status">
              Ajustes guardados.
            </p>
          )}
        </form>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
