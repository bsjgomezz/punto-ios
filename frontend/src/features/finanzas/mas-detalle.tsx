import type { ReactNode } from "react";
import { formatearMonto } from "@/features/reparaciones/api";
import { MontoConSigno } from "@/features/ventas/monto-con-signo";
import { HAY_MOVIMIENTOS_OCULTOS, type ResumenFinanciero } from "./api";
import { DescargarPlanilla } from "./descargar-planilla";

/**
 * Lo que no hace falta para saber cuánto quedó: cerrado al entrar. Con `resumen` null (cargando o con error) sigue estando
 * la planilla, que no depende de él, y queda abierto si estaba abierto.
 */
export function MasDetalle({ resumen, desde, hasta }: { resumen: ResumenFinanciero | null; desde: string; hasta: string }) {
  return (
    <details className="fin-bloque plata-detalle">
      <summary>
        <h2>Más detalle</h2>
        <span>Dónde está la plata, en qué gastaste, lo que va aparte y la planilla</span>
      </summary>
      <div className="plata-detalle-cuerpo">
        {resumen && (
          <>
            <Parte id="cuentas" titulo="Dónde está la plata">
              <Cuentas resumen={resumen} />
            </Parte>
            <div className="plata-detalle-columnas">
              <Parte id="gastos" titulo="En qué gastaste">
                <Gastos gastos={resumen.gastosOperativos} />
              </Parte>
              <Parte id="aparte" titulo="No entra en la cuenta">
                <Aparte resumen={resumen} />
              </Parte>
            </div>
          </>
        )}
        <Parte id="planilla" titulo="Planilla">
          {/* Otras fechas, otra descarga: el error de la anterior no queda colgado. */}
          <DescargarPlanilla key={`${desde}|${hasta}`} desde={desde} hasta={hasta} />
        </Parte>
      </div>
    </details>
  );
}

function Parte({ id, titulo, children }: { id: string; titulo: string; children: ReactNode }) {
  return (
    <section aria-labelledby={`plata-${id}-titulo`}>
      <h3 id={`plata-${id}-titulo`} className="fin-bloque-titulo">
        {titulo}
      </h3>
      {children}
    </section>
  );
}

function Cuentas({ resumen: { cuentas, retiros, hayMovimientosOcultos } }: { resumen: ResumenFinanciero }) {
  if (cuentas.length === 0) return <p className="muted">No hay cuentas de dinero cargadas.</p>;
  return (
    <>
      <table className="tabla-variantes fin-tabla-resumen">
        <thead>
          <tr>
            <th scope="col">Cuenta</th>
            <th scope="col" className="num">
              Entró
            </th>
            <th scope="col" className="num">
              Salió
            </th>
            <th scope="col" className="num">
              Hay ahora
            </th>
          </tr>
        </thead>
        <tbody>
          {cuentas.map((c) => (
            <tr key={c.cuentaId}>
              <th scope="row">{c.nombre}</th>
              <td className="num" data-etiqueta="Entró">
                {formatearMonto(c.ingresos)}
              </td>
              <td className="num" data-etiqueta="Salió">
                {formatearMonto(c.egresos)}
              </td>
              <td className="num fin-saldo" data-etiqueta="Hay ahora">
                <MontoConSigno valor={c.saldoActual} />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      <p className="fin-nota">
        Entró y salió: en estas fechas, contando compras{retiros === null ? "" : " y retiros"}. Hay ahora: el saldo de hoy.
      </p>
      {hayMovimientosOcultos && <p className="fin-nota">{HAY_MOVIMIENTOS_OCULTOS}</p>}
    </>
  );
}

/** Barras horizontales de una sola tinta, de mayor a menor como manda el servidor. */
function Gastos({ gastos }: { gastos: ResumenFinanciero["gastosOperativos"] }) {
  if (gastos.porCategoria.length === 0) return <p className="muted">No hubo gastos en este período.</p>;
  const maximo = Math.max(...gastos.porCategoria.map((g) => g.monto));
  return (
    <>
      <ul className="fin-barras">
        {gastos.porCategoria.map((g) => {
          const ancho = maximo > 0 ? (g.monto / maximo) * 100 : 0;
          return (
            <li key={g.categoria} className="fin-barra-fila">
              <span className="fin-barra-nombre">{g.categoria}</span>
              <svg className="fin-barra" aria-hidden="true" focusable="false" height="12" width="100%">
                {ancho > 0 && (
                  // Punta redondeada y base recta: el rectángulo de 4 px tapa la curva del lado del eje (y el svg
                  // interno lo recorta si la barra es más corta).
                  <svg width={`${ancho}%`} height="12">
                    <rect className="fin-barra-relleno" width="100%" height="12" rx="4" />
                    <rect className="fin-barra-relleno" width="4" height="12" />
                  </svg>
                )}
              </svg>
              <span className="fin-barra-monto">{formatearMonto(g.monto)}</span>
            </li>
          );
        })}
      </ul>
      <p className="fin-nota">
        Total: <strong className="fin-nowrap">{formatearMonto(gastos.total)}</strong>. Lo que comprás para vender no va acá:
        cuenta como costo cuando se vende.
      </p>
    </>
  );
}

/** Plata que se movió pero no cambia lo que quedó, cada cosa con su explicación. */
function Aparte({ resumen: r }: { resumen: ResumenFinanciero }) {
  const { cantidad, monto } = r.ventasAnuladas;
  return (
    <dl className="fin-aparte">
      {typeof r.pusisteEnEquipos === "number" && (
        <div>
          <dt>Pusiste en equipos</dt>
          <dd className="fin-aparte-monto">{formatearMonto(r.pusisteEnEquipos)}</dd>
          <dd className="fin-aparte-texto">
            Lo que pagaste por celulares y arreglos. No es un gasto: cuenta como costo cuando el celular se vende.
          </dd>
        </div>
      )}
      {r.retiros !== null && (
        <div>
          <dt>Retiros</dt>
          <dd className="fin-aparte-monto">{formatearMonto(r.retiros)}</dd>
          <dd className="fin-aparte-texto">Lo que sacaste para vos. Sale de las cuentas, pero no es un gasto del negocio.</dd>
        </div>
      )}
      <div>
        <dt>Al contar la plata</dt>
        <dd className="fin-aparte-monto">
          <MontoConSigno valor={r.ajustesDeCaja} mas />
          <span className="muted fin-aparte-signo">{r.ajustesDeCaja > 0 ? " sobró" : r.ajustesDeCaja < 0 ? " faltó" : ""}</span>
        </dd>
        <dd className="fin-aparte-texto">Lo que sobró o faltó de efectivo. No cambia lo que te quedó.</dd>
      </div>
      <div>
        <dt>Ventas anuladas</dt>
        <dd className="fin-aparte-monto">{formatearMonto(monto)}</dd>
        <dd className="fin-aparte-texto">
          {cantidad === 0 ? "No hubo ninguna." : `${cantidad === 1 ? "Fue 1" : `Fueron ${cantidad}`} en el mostrador.`}
        </dd>
      </div>
    </dl>
  );
}
