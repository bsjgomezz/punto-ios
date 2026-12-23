"use client";

import { useCallback, useRef, useState, type ReactNode } from "react";
import { ErrorConReintento } from "@/components/error-con-reintento";
import { Opciones } from "@/components/opciones";
import { diasDelRango } from "@/features/finanzas/periodo";
import { usePedido } from "@/features/finanzas/use-pedido";
import { formatearMonto } from "@/features/reparaciones/api";
import { animacionesActivas } from "@/lib/animaciones";
import {
  diaConVentasAnterior,
  diaConVentasSiguiente,
  obtenerVentasDelDia,
  obtenerVentasDelPeriodo,
  sinVentas,
  ultimoDiaConVentas,
  type Canal,
  type VentasDelPeriodo,
} from "./api";
import { GraficoVentas } from "./grafico-ventas";
import { MontoConSigno } from "./monto-con-signo";
import { VentasDelDia } from "./ventas-del-dia";

const CANALES: { id: Canal; label: string }[] = [
  { id: "todas", label: "Todas" },
  { id: "locales", label: "En el local" },
  { id: "web", label: "Por la web" },
];

const ERROR_PERIODO = "No se pudieron cargar las ventas. Revisá la conexión e intentá de nuevo.";
const ERROR_DIA = "No se pudieron cargar las ventas de este día. Revisá la conexión e intentá de nuevo.";
const SIN_PERMISO = "Tu rol no permite ver las ventas.";

/**
 * Las ventas de celulares y accesorios del período (sin reparaciones): cuánto por día, y las de un día una por una. El
 * período viene de la pantalla; el canal y el día se eligen acá.
 */
export function VentaPorVenta({
  desde,
  hasta,
  hoy,
  permisos,
}: {
  desde: string;
  hasta: string;
  hoy: string;
  permisos: string[];
}) {
  const rango = `${desde}|${hasta}`;
  const [canal, setCanal] = useState<Canal>("todas");
  /** Día elegido a mano, o fijado al cambiar de canal. null = el último con ventas del período. */
  const [elegido, setElegido] = useState<string | null>(null);
  const [rangoDelElegido, setRangoDelElegido] = useState(rango);
  if (rangoDelElegido !== rango) {
    // El día sale del período: al cambiarlo, el de antes no puede quedar elegido ni un instante.
    setRangoDelElegido(rango);
    setElegido(null);
  }
  const cabezaDelDia = useRef<HTMLDivElement>(null);
  const dias = diasDelRango(desde, hasta);

  const pedirPeriodo = useCallback(
    (token: string, signal: AbortSignal) => obtenerVentasDelPeriodo(token, desde, hasta, canal, signal),
    [desde, hasta, canal],
  );
  const periodo = usePedido(`${rango}|${canal}`, pedirPeriodo, ERROR_PERIODO);
  const datos = periodo.datos;

  const dia = elegido ?? (datos ? ultimoDiaConVentas(datos.serieDiaria) : null);
  const pedirDia = useCallback(
    (token: string, signal: AbortSignal) => obtenerVentasDelDia(token, dia ?? "", canal, signal),
    [dia, canal],
  );
  const delDia = usePedido(dia === null ? null : `${dia}|${canal}`, pedirDia, ERROR_DIA);

  function elegirCanal(nuevo: Canal) {
    // Se conserva el día que se está viendo, también el que se abrió solo.
    setElegido(dia);
    setCanal(nuevo);
  }

  function elegirEnElGrafico(fecha: string) {
    setElegido(fecha);
    // En el celular la lista puede haber quedado debajo de la pantalla: se acerca lo justo para que se vea que cambió.
    cabezaDelDia.current?.scrollIntoView?.({ block: "nearest", behavior: animacionesActivas() ? "smooth" : "auto" });
  }

  const error = periodo.error ?? (periodo.sinPermiso ? SIN_PERMISO : null);

  return (
    <section className="ven-seccion" aria-labelledby="ven-titulo">
      <header className="ven-seccion-cabeza">
        <div>
          <h2 id="ven-titulo">Venta por venta</h2>
          <p className="fin-texto">Celulares y accesorios. Las reparaciones no están en esta lista.</p>
        </div>
        <Opciones etiqueta="Dónde se vendió" opciones={CANALES} elegida={canal} onElegir={elegirCanal} />
      </header>

      {error ? (
        <ErrorConReintento mensaje={error} onReintentar={periodo.reintentar} />
      ) : datos?.cantidad === 0 ? (
        <p className="fin-vacio" role="status">
          {sinVentas(canal, "en este período")}
        </p>
      ) : (
        <div className="ven-cuerpo">
          <div className="fin-bloque">
            <Totales datos={datos} />
            {dias > 1 && (
              <GraficoVentas serie={datos?.serieDiaria ?? null} dias={dias} canal={canal} elegido={dia} onElegir={elegirEnElGrafico} />
            )}
          </div>

          {(dia !== null || delDia.ultimos !== null) && (
            <VentasDelDia
              dia={dia}
              hoy={hoy}
              canal={canal}
              lectura={{
                cargando: dia === null || delDia.cargando,
                datos: delDia.ultimos,
                error: delDia.error ?? (delDia.sinPermiso ? SIN_PERMISO : null),
              }}
              vecinos={
                dias > 1 && dia !== null
                  ? {
                      anterior: datos ? diaConVentasAnterior(datos.serieDiaria, dia) : null,
                      siguiente: datos ? diaConVentasSiguiente(datos.serieDiaria, dia) : null,
                    }
                  : null
              }
              permisos={permisos}
              cabezaRef={cabezaDelDia}
              onElegir={setElegido}
              onReintentar={delDia.reintentar}
            />
          )}
        </div>
      )}
    </section>
  );
}

/** Lo que suman las ventas del período en el canal elegido. Sin datos (cargando) no queda ningún número de antes. */
function Totales({ datos }: { datos: VentasDelPeriodo | null }) {
  return (
    <p className="ven-dia-resumen ven-totales" aria-label="Totales de estas ventas" role="group">
      {datos === null ? (
        <span>Calculando…</span>
      ) : (
        <>
          <span>
            {datos.cantidad} {datos.cantidad === 1 ? "venta" : "ventas"}{" "}
          </span>
          <Total nombre="Vendiste">{formatearMonto(datos.vendido)}</Total>
          <Total nombre="Te costó">{formatearMonto(datos.costo)}</Total>
          {datos.sinCosto.monto > 0 && <Total nombre="Sin costo">{formatearMonto(datos.sinCosto.monto)}</Total>}
          <Total nombre="Te dejó">
            <MontoConSigno valor={datos.ganancia} />
          </Total>
        </>
      )}
    </p>
  );
}

function Total({ nombre, children }: { nombre: string; children: ReactNode }) {
  return (
    <span>
      {nombre} <strong>{children}</strong>{" "}
    </span>
  );
}
