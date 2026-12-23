import { formatearMonto } from "@/features/reparaciones/api";
import { horaDeVenta } from "@/features/ventas/api";
import { HAY_MOVIMIENTOS_OCULTOS, esIngreso, nombreDeOrigen, type MovimientoDeDinero } from "./api";
import { conMayuscula, diaEnPalabras } from "./conteo";
import type { EfectivoLeido } from "./use-contar";

/** Lo que entró y salió en efectivo desde la última cuenta, lo más nuevo primero. */
export function MovimientosDelEfectivo({ efectivo }: { efectivo: EfectivoLeido | null }) {
  return (
    <section className="fin-bloque" aria-labelledby="caja-movimientos-titulo" aria-busy={efectivo === null}>
      <div className="plata-origenes-cabeza">
        <h2 id="caja-movimientos-titulo" className="fin-bloque-titulo">
          Lo que entró y salió
        </h2>
        {efectivo && efectivo.cantidadDeMovimientos > 0 && <span className="fin-nowrap">{cuantos(efectivo)}</span>}
      </div>
      {!efectivo ? (
        <p className="fin-texto">Cargando…</p>
      ) : efectivo.movimientos.length === 0 && efectivo.hayMovimientosOcultos ? null : efectivo.movimientos.length === 0 ? (
        <p className="fin-texto">
          {efectivo.ultimoConteo
            ? "Desde la última cuenta no entró ni salió plata en efectivo."
            : "Acá vas a ver lo que cobres y pagues en efectivo."}
        </p>
      ) : (
        <ul className="plata-origenes">
          {efectivo.movimientos.map((m) => (
            <Fila key={m.id} movimiento={m} hoy={efectivo.hoy} />
          ))}
        </ul>
      )}
      {efectivo?.hayMovimientosOcultos && <p className="fin-texto">{HAY_MOVIMIENTOS_OCULTOS}</p>}
    </section>
  );
}

const cuantos = ({ movimientos, cantidadDeMovimientos: total }: EfectivoLeido) =>
  total > movimientos.length ? `Los últimos ${movimientos.length} de ${total}` : `${total} ${total === 1 ? "movimiento" : "movimientos"}`;

function Fila({ movimiento: m, hoy }: { movimiento: MovimientoDeDinero; hoy: string }) {
  const entro = esIngreso(m);
  const dia = diaEnPalabras(m.fecha, hoy);
  const origen = nombreDeOrigen(m.origen);
  const titulo = m.descripcion || m.categoria || origen;
  const detalle = [origen, m.categoria].filter((x, i, todos) => x && x !== titulo && todos.indexOf(x) === i).join(" · ");
  return (
    <li className="caja-movimiento">
      <span className="caja-hora">
        {dia !== "hoy" && <span>{conMayuscula(dia)} </span>}
        {horaDeVenta(m.fecha)}{" "}
      </span>
      <span className="caja-que">
        <span className="plata-origen-nombre">{titulo} </span>
        {detalle && <span className="caja-detalle">{detalle} </span>}
      </span>
      <span className="plata-origen-dejo caja-dif" data-resultado={entro ? "sobra" : "falta"}>
        <span className="sr-only">{entro ? "Entró" : "Salió"} </span>
        {entro ? "+" : "−"} {formatearMonto(m.monto)}
      </span>
    </li>
  );
}
