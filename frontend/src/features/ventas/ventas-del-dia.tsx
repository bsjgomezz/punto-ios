"use client";

import Link from "next/link";
import { useId, useState, type Ref } from "react";
import { formatearMonto } from "@/features/reparaciones/api";
import {
  enlaceDeVenta,
  enlacesDeCosto,
  horaDeVenta,
  leerMonto,
  tituloDelDia,
  type Canal,
  type VentaDelDia,
  type VentasDelDia as Datos,
} from "./api";
import { MontoConSigno } from "./monto-con-signo";

const NOMBRE_DE_CANAL: Record<Canal, string> = { todas: "Todas", locales: "Locales", web: "Web" };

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
      ? `${titulo}: ${cantidad}, vendido ${leerMonto(datos.vendido)}, ganancia ${leerMonto(datos.ganancia)}.`
      : "";

  return (
    <section className="fin-bloque ven-dia" aria-labelledby={titulo ? "ven-dia-titulo" : undefined} aria-busy={cargando}>
      <div className="ven-dia-cabeza" ref={cabezaRef}>
        {titulo ? (
          <h2 id="ven-dia-titulo" className="ven-dia-titulo">
            {titulo}
          </h2>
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

      {error && !cargando && (
        <div className="form-error" role="alert">
          <p>{error}</p>
          <button type="button" className="btn btn-quiet" onClick={onReintentar}>
            Reintentar
          </button>
        </div>
      )}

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
              <p className="ven-dia-vacio">
                {canal === "todas" ? "No hubo ventas este día." : `No hubo ventas ${canal} este día.`}
              </p>
            ) : (
              <>
                <p className="ven-dia-resumen">
                  <span>{cantidad}</span>
                  <span>
                    Vendido <strong>{formatearMonto(datos.vendido)}</strong>
                  </span>
                  <span>
                    Ganancia{" "}
                    <strong>
                      <MontoConSigno valor={datos.ganancia} />
                    </strong>
                  </span>
                </p>
                <div className="ven-columnas ven-encabezado" aria-hidden="true">
                  <span>Hora</span>
                  <span>Venta</span>
                  <span>Canal</span>
                  <span>Vendido</span>
                  <span>Ganancia</span>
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
  const ganancia = v.costoFaltante ? null : v.ganancia;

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
          <span className="ven-dato-nombre">Vendido </span>
          {formatearMonto(v.monto)}{" "}
        </span>
        <span className="ven-dato ven-dato-ganancia">
          {ganancia === null ? (
            <span className="ven-sin-costo">Sin costo cargado</span>
          ) : (
            <>
              <span className="ven-dato-nombre">Ganancia </span>
              <MontoConSigno valor={ganancia} mas />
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
              Antes de esta venta llevabas <span className="muted">(en {NOMBRE_DE_CANAL[canal]})</span>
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
        {ganancia === null && (
          <p className="ven-cuenta-aviso">
            No suma a la ganancia porque no tiene costo cargado.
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
