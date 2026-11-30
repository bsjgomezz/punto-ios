import Link from "next/link";
import { formatearFecha, nombreDeEstado, type OrdenResumen } from "./api";

/**
 * Filas de órdenes: número, estado, cliente, equipo, técnico y entrega estimada. Cada fila entera es un solo enlace a
 * la orden (sin otros elementos interactivos adentro); su nombre accesible empieza con "Orden N".
 */
export function ListaOrdenes({ ordenes, mostrarCliente = true }: { ordenes: OrdenResumen[]; mostrarCliente?: boolean }) {
  return (
    <ul className="client-list">
      {ordenes.map((o) => (
        <li key={o.id}>
          <Link className="orden-row" href={`/reparaciones/${o.id}`}>
            <span className="orden-row-numero">
              <span className="sr-only">Orden</span> {o.numero}
            </span>{" "}
            {/* Los espacios entre partes separan las palabras en el nombre del enlace; en la grilla no ocupan lugar. */}
            <span className="orden-row-cuerpo">
              <span className="client-name">
                {o.equipo}
                {mostrarCliente && (
                  <>
                    {" "}
                    <span className="client-meta">· {o.cliente}</span>
                  </>
                )}
              </span>{" "}
              <span className="client-meta">
                {o.tecnico ?? "Sin técnico"}
                {o.fechaEstimadaEntrega ? ` · entrega estimada ${formatearFecha(o.fechaEstimadaEntrega)}` : ""}
              </span>
            </span>{" "}
            <span className="orden-row-estados">
              <span className="estado-chip" data-estado={o.estado}>
                {nombreDeEstado(o.estado)}
              </span>
              {o.esPedidoWeb && <span className="estado-chip orden-etiqueta">Pedido web</span>}
              {o.plazoVencido && (
                <span className="estado-chip orden-etiqueta" data-alerta="plazo-vencido">
                  Plazo vencido
                </span>
              )}
            </span>
          </Link>
        </li>
      ))}
    </ul>
  );
}
