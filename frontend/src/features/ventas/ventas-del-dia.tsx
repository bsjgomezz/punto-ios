"use client";

import Link from "next/link";
import { useId, useState, type Ref } from "react";
import { ErrorConReintento } from "@/components/error-con-reintento";
import { formatearMonto } from "@/features/reparaciones/api";
import {
  DONDE,
  enlaceDeVenta,
  enlacesDeCosto,
  horaDeVenta,
  leerMonto,
  sinVentas,
  tituloDelDia,
  type Canal,
  type VentaDelDia,
  type VentasDelDia as Datos,
} from "./api";
import { MontoConSigno } from "./monto-con-signo";

const EN_CUALES: Record<Canal, string> = { todas: "en todas", ...DONDE };

/** Estado de la lista: lo del día pedido, o lo anterior mientras llega (`cargando`), que guarda el lugar sin verse. */
export type LecturaDelDia = { cargando: boolean; datos: Datos | null; error: string | null };

/** El día anterior o siguiente con ventas; `null` en el período de un solo día, que no tiene a dónde ir. */
export type VecinosDelDia = { anterior: string | null; siguiente: string | null };

export function VentasDelDia({
  dia,
  hoy,
  canal,
  lectura,
  vecinos,
  permisos,
  cabezaRef,
  onElegir,
  onReintentar,
}: {
  /** null mientras se carga el período: todavía no se sabe qué día mostrar. */
  dia: string | null;
  hoy: string;
  canal: Canal;
  lectura: LecturaDelDia;
  vecinos: VecinosDelDia | null;
  permisos: string[];
  cabezaRef: Ref<HTMLDivElement>;
  onElegir: (fecha: string) => void;
  onReintentar: () => void;
}) {
  const { cargando, datos, error } = lectura;
  const titulo = dia ? tituloDelDia(dia, hoy) : null;
  const cantidad = datos ? `${datos.ventas.length} ${datos.ventas.length === 1 ? "venta" : "ventas"}` : "";
  const aviso = cargando
    ? "Cargando ventas…"
    : datos && datos.ventas.length > 0
      ? `${titulo}: ${cantidad}, vendiste ${leerMonto(datos.vendido)}, te dejó ${leerMonto(datos.ganancia)}.`
      : "";

  return (
    <section className="fin-bloque ven-dia" aria-labelledby={titulo ? "ven-dia-titulo" : undefined} aria-busy={cargando}>
      <div className="ven-dia-cabeza" ref={cabezaRef}>
        {titulo ? (
          <h3 id="ven-dia-titulo" className="ven-dia-titulo">
            {titulo}
          </h3>
        ) : (
          <p className="ven-dia-cargando" aria-hidden="true">
            Cargando ventas…
          </p>
        )}
        {vecinos && (
          <div className="ven-dia-nav">
            <BotonVecino etiqueta="Día anterior" destino={vecinos.anterior} onElegir={onElegir}>
              <Flecha hacia="atras" />
              Anterior
            </BotonVecino>
            <BotonVecino etiqueta="Día siguiente" destino={vecinos.siguiente} onElegir={onElegir}>
              Siguiente
              <Flecha hacia="adelante" />
            </BotonVecino>
          </div>
        )}
      </div>
      <p className="sr-only" role="status">
        {aviso}
      </p>

      {error && !cargando && <ErrorConReintento mensaje={error} onReintentar={onReintentar} />}

      <div className="ven-dia-cuerpo">
        {cargando && titulo && (
          <p className="ven-dia-cargando ven-dia-cargando-lista" aria-hidden="true">
            Cargando ventas…
          </p>
        )}
        {datos && (
          // Mientras llega lo nuevo, lo anterior solo guarda el lugar para que la página no salte: ni se ve ni se lee.
          <div style={cargando ? { visibility: "hidden" } : undefined}>
            {datos.ventas.length === 0 ? (
              <p className="ven-dia-vacio">{sinVentas(canal, "este día")}</p>
            ) : (
              <>
                <p className="ven-dia-resumen">
                  <span>{cantidad}</span>
                  <span>
                    Vendiste <strong>{formatearMonto(datos.vendido)}</strong>
                  </span>
                  <span>
                    Te dejó{" "}
                    <strong>
                      <MontoConSigno valor={datos.ganancia} />
                    </strong>
                  </span>
                </p>
                <div className="ven-columnas ven-encabezado" aria-hidden="true">
                  <span>Hora</span>
                  <span>Venta</span>
                  <span>Dónde</span>
                  <span>Vendiste</span>
                  <span>Te dejó</span>
                </div>
                <ul className="ven-lista" aria-label={`Ventas del ${titulo ?? "día"}`}>
                  {datos.ventas.map((v) => (
                    <FilaDeVenta key={`${v.fuente}-${v.id}`} venta={v} canal={canal} permisos={permisos} />
                  ))}
                </ul>
              </>
            )}
          </div>
        )}
      </div>
    </section>
  );
}

/** "Funda × 2" no se parte antes del número al cambiar de renglón. */
const sinCortarCantidades = (descripcion: string) => descripcion.replace(/ × (?=\d)/g, "\u00a0×\u00a0");

/** En la punta queda apagado con aria-disabled, no con disabled: así el foco del teclado no se pierde al llegar. */
function BotonVecino({
  etiqueta,
  destino,
  onElegir,
  children,
}: {
  etiqueta: string;
  destino: string | null;
  onElegir: (fecha: string) => void;
  children: React.ReactNode;
}) {
  return (
    <button
      type="button"
      className="btn btn-quiet ven-vecino"
      aria-label={etiqueta}
      aria-disabled={destino === null || undefined}
      onClick={() => {
        if (destino) onElegir(destino);
      }}
    >
      {children}
    </button>
  );
}

function FilaDeVenta({ venta: v, canal, permisos }: { venta: VentaDelDia; canal: Canal; permisos: string[] }) {
  const id = useId();
  const [abierta, setAbierta] = useState(false);
  const enlace = enlaceDeVenta(v, permisos);
  const enlacesCosto = enlacesDeCosto(v, permisos);
  /** De la parte con costo cargado; null si no se conoce nada. */
  const ganancia = v.ganancia;

  return (
    <li className="ven-venta">
      <button
        type="button"
        className="ven-columnas ven-fila"
        aria-expanded={abierta}
        aria-controls={id}
        onClick={() => setAbierta((a) => !a)}
      >
        <span className="ven-hora">{horaDeVenta(v.fecha)} </span>
        <span className="ven-descripcion">{sinCortarCantidades(v.descripcion)} </span>
        <span className="ven-canal">
          <span className="ven-clave" data-serie={v.canal} />
          {v.canal === "web" ? "Web" : "Local"}{" "}
        </span>
        <span className="ven-dato ven-dato-vendido">
          <span className="ven-dato-nombre">Vendiste </span>
          {formatearMonto(v.monto)}{" "}
        </span>
        <span className="ven-dato ven-dato-ganancia">
          {ganancia === null ? (
            <span className="ven-sin-costo">Sin costo cargado</span>
          ) : (
            <>
              <span className="ven-dato-nombre">Te dejó </span>
              <MontoConSigno valor={ganancia} mas />{" "}
              {v.costoFaltante && <span className="ven-sin-costo ven-incompleta">Falta un costo</span>}
            </>
          )}
        </span>
        <svg className="ven-flecha" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true" focusable="false">
          <path d="m4 6 4 4 4-4" />
        </svg>
      </button>

      <div id={id} className="ven-cuenta" hidden={!abierta}>
        <dl>
          <div>
            <dt>
              Antes de esta venta llevabas <span className="muted">({EN_CUALES[canal]})</span>
            </dt>
            <dd>
              <MontoConSigno valor={v.gananciaAntes} />
            </dd>
          </div>
          {ganancia !== null && (
            <div>
              <dt>{ganancia < 0 ? "Esta venta dejó pérdida" : "Esta venta dejó"}</dt>
              <dd>
                <MontoConSigno valor={ganancia} />
              </dd>
            </div>
          )}
          <div className="ven-cuenta-final">
            <dt>Quedaste en</dt>
            <dd>
              <MontoConSigno valor={v.gananciaDespues} />
            </dd>
          </div>
        </dl>
        {(ganancia === null || v.costoFaltante) && (
          <p className="ven-cuenta-aviso">
            {ganancia === null ? (
              "No suma porque no tiene el costo cargado."
            ) : (
              <>
                Aparte quedan <span className="fin-nowrap">{formatearMonto(v.montoSinCosto ?? 0)}</span> de algo que no tiene
                el costo cargado.
              </>
            )}
            {enlacesCosto.length > 0 && " Cargalo en la ficha y tocá “Recalcular ganancia”."}
          </p>
        )}
        {enlacesCosto.map(({ href, texto }) => (
          <Link key={href} href={href} className="btn ven-enlace">
            {texto}
          </Link>
        ))}
        {enlace && (
          <Link href={enlace.href} className="btn btn-quiet ven-enlace">
            {enlace.texto}
          </Link>
        )}
      </div>
    </li>
  );
}

function Flecha({ hacia }: { hacia: "atras" | "adelante" }) {
  return (
    <svg className="ven-flecha" viewBox="0 0 16 16" width="16" height="16" aria-hidden="true" focusable="false">
      <path d={hacia === "atras" ? "m10 4-4 4 4 4" : "m6 4 4 4-4 4"} />
    </svg>
  );
}
