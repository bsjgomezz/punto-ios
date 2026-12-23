import { formatearMonto } from "@/features/reparaciones/api";
import { MontoConSigno } from "@/features/ventas/monto-con-signo";
import type { ResumenFinanciero } from "./api";
import { ORIGENES, origenesDe } from "./cuenta";

/**
 * Qué dejó cada parte del negocio. Las tres suman exactamente la cuenta antes de los gastos. Con `resumen` null (cargando)
 * queda la misma lista sin ningún número.
 */
export function DeDondeSalio({ resumen }: { resumen: ResumenFinanciero | null }) {
  const origenes = resumen && origenesDe(resumen);
  return (
    <section className="fin-bloque" aria-labelledby="plata-origenes-titulo" aria-busy={resumen === null}>
      <div className="plata-origenes-cabeza">
        <h2 id="plata-origenes-titulo" className="fin-bloque-titulo">
          De dónde salió
        </h2>
        {/* Encabeza la columna de montos; al lector de pantalla se lo dice cada renglón. */}
        <span aria-hidden="true">Te dejó</span>
      </div>
      <ul className="plata-origenes">
        {ORIGENES.map(({ clave, nombre }, i) => {
          const o = origenes?.[i];
          return (
            <li key={clave}>
              <span className="plata-origen-nombre">{nombre} </span>
              <span className="plata-origen-dejo">
                <span className="sr-only">te dejó </span>
                {o ? <MontoConSigno valor={o.dejo} /> : "…"}{" "}
              </span>
              <span className="plata-origen-cuenta">
                <Dato nombre="Vendiste" monto={o?.vendido} />
                <Dato nombre="Te costó" monto={o?.costo} />
                {o && o.sinCosto > 0 && <Dato nombre="Sin costo" monto={o.sinCosto} />}
              </span>
            </li>
          );
        })}
        <li className="plata-origen-total">
          <span className="plata-origen-nombre">Antes de los gastos </span>
          <span className="plata-origen-dejo">{resumen ? <MontoConSigno valor={resumen.gananciaBruta} /> : "…"}</span>
        </li>
      </ul>
    </section>
  );
}

function Dato({ nombre, monto }: { nombre: string; monto: number | undefined }) {
  return (
    <span>
      {nombre} <span className="plata-cifra">{monto === undefined ? "…" : formatearMonto(monto)}</span>{" "}
    </span>
  );
}
