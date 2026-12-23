import Link from "next/link";
import { formatearMonto } from "@/features/reparaciones/api";
import type { ResumenFinanciero } from "./api";
import { sinCostoDe } from "./cuenta";

/** Lo que quedó aparte por no tener el costo cargado: cuánto es y cómo se arregla. Sin nada, no aparece. */
export function FaltaElCosto({ resumen, permisos }: { resumen: ResumenFinanciero; permisos: string[] }) {
  const { cantidad, monto, porFuente } = sinCostoDe(resumen);
  if (!(monto > 0)) return null;
  const enReparaciones = porFuente.reparaciones > 0;
  const enVentas = monto > porFuente.reparaciones;
  const sinArreglo = [enVentas && "accesorios", enReparaciones && "repuestos"].filter(Boolean).join(" o ");
  const puedeCargarlo = ["celulares.ver", "celulares.gestionar", "celulares.ver_costos"].every((p) => permisos.includes(p));

  return (
    <section className="fin-advertencia plata-falta" aria-labelledby="plata-falta-titulo">
      <h2 id="plata-falta-titulo">{cantidad === 1 ? "A 1 producto le falta el costo" : `A ${cantidad} productos les falta el costo`}</h2>
      <p>
        Son <span className="fin-nowrap">{formatearMonto(monto)}</span> que cobraste, pero no sabemos cuánto te dejaron. Por eso
        no suman en lo que te quedó.
      </p>
      {enVentas && (
        <p>
          <strong>Si es un celular:</strong> cargá el costo en su ficha y tocá “Recalcular ganancia”. Ahí ya suma.
        </p>
      )}
      <p>
        <strong>{enVentas ? `Si son ${sinArreglo}:` : "Son repuestos:"}</strong> lo ya cobrado queda así. Cargales el costo para
        la próxima vez.
      </p>
      {enVentas && puedeCargarlo && (
        <Link href="/celulares?pendiente=costo" className="btn btn-quiet ven-enlace">
          Ver celulares sin costo
        </Link>
      )}
    </section>
  );
}
