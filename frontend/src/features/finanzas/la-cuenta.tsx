import Link from "next/link";
import { formatearMonto } from "@/features/reparaciones/api";
import type { ResumenFinanciero } from "./api";
import { sinCostoDe } from "./cuenta";

/**
 * La cuenta del período, como un ticket que se suma de arriba a abajo: vendiste, menos lo que te costó, menos lo que
 * gastaste (menos lo que no tiene costo cargado, si hay) y al pie lo que quedó. Todos los montos son los del servidor.
 * Con `resumen` null (cargando) queda el mismo ticket sin ningún número.
 */
export function LaCuenta({ resumen: r, fechas }: { resumen: ResumenFinanciero | null; fechas: string }) {
  const sinCosto = r ? sinCostoDe(r).monto : 0;
  const falto = r !== null && r.gananciaNeta < 0;
  const final = falto ? "Te faltó" : "Te quedó";
  const quedo = r && formatearMonto(Math.abs(r.gananciaNeta));

  return (
    <section className="plata-ticket" aria-labelledby="plata-cuenta-titulo" aria-busy={r === null}>
      <div className="plata-ticket-papel">
        <header className="plata-ticket-cabeza">
          <h2 id="plata-cuenta-titulo">La cuenta</h2>
          <p>{fechas}</p>
        </header>

        <ol className="plata-renglones">
          <li>
            <Renglon nombre="Vendiste" monto={r?.ventas.total} />
          </li>
          <li>
            <Renglon resta nombre="Te costó" monto={r?.costoDeLoVendido.total} explicacion="Lo que pagaste por lo que vendiste" />
          </li>
          <li>
            <Link href="/finanzas/gastos" className="plata-enlace">
              <Renglon resta nombre="Gastaste" monto={r?.gastosOperativos.total} explicacion="Alquiler, luz y otros gastos" />
            </Link>
          </li>
          {sinCosto > 0 && (
            <li>
              <Renglon resta nombre="Sin costo cargado" monto={sinCosto} explicacion="Va aparte: no sabemos cuánto te dejó" />
            </li>
          )}
          <li className="plata-final" data-falto={falto || undefined}>
            <span className="sr-only">igual a </span>
            <span className="plata-final-nombre">{final} </span>
            <span className="plata-final-monto">{quedo ?? <span className="plata-calculando">Calculando…</span>}</span>
          </li>
        </ol>
        <p className="sr-only" role="status">
          {quedo ? `${final} ${quedo}.` : "Calculando…"}
        </p>
      </div>
    </section>
  );
}

function Renglon({
  resta = false,
  nombre,
  monto,
  explicacion,
}: {
  resta?: boolean;
  nombre: string;
  monto: number | undefined;
  explicacion?: string;
}) {
  return (
    <span className="plata-renglon">
      {resta && (
        <span className="plata-op">
          <span aria-hidden="true">−</span>
          <span className="sr-only">menos </span>
        </span>
      )}
      <span className="plata-nombre">{nombre} </span>
      <span className="plata-puntos" aria-hidden="true" />
      <span className="plata-monto">{monto === undefined ? "…" : formatearMonto(monto)} </span>
      {explicacion && <span className="plata-explicacion">{explicacion}</span>}
    </span>
  );
}
