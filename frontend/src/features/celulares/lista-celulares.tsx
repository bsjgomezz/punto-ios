import Link from "next/link";
import { formatearMonto } from "@/features/reparaciones/api";
import { AvisoVentaCaida } from "./aviso-venta-caida";
import { nombreDeEstadoCelular, nombreDeEstadoFisico, type CelularResumen } from "./api";
import { MiniaturaCelular } from "./miniatura-celular";
import { textoDeVencimientoDeReserva } from "./reservas-api";

/**
 * Filas de celulares: portada, modelo con almacenamiento y color, estado físico, precio de venta y estado. Cada fila entera es un solo
 * enlace a la ficha (igual que el listado de reparaciones); su nombre accesible empieza con el modelo. Los reservados
 * suman al chip "vence en X h" si se conoce el vencimiento de su reserva (`vencimientos`: id del celular → venceEn,
 * contado contra `ahora`, en ms). Los ocultos por una venta caída llevan debajo el aviso para volver a publicarlos o
 * editarlos (fuera del enlace de la fila).
 */
export function ListaCelulares({
  celulares,
  token,
  vencimientos = {},
  ahora = 0,
  puedeGestionar,
  ocupado,
  errorAlPublicar,
  onPublicar,
}: {
  celulares: CelularResumen[];
  token: string | null;
  vencimientos?: Record<string, string>;
  ahora?: number;
  puedeGestionar: boolean;
  /** Se está publicando uno o actualizando la lista. */
  ocupado: boolean;
  errorAlPublicar: { id: string; mensaje: string } | null;
  onPublicar: (celular: CelularResumen) => void;
}) {
  return (
    <ul className="client-list">
      {celulares.map((c) => {
        const venceEn = c.estado === "reservado" ? vencimientos[c.id] : undefined;
        const vence = venceEn ? textoDeVencimientoDeReserva(venceEn, ahora) : null;
        return (
        <li key={c.id}>
          <Link className="orden-row" href={`/celulares/${c.id}`}>
            {c.portadaFotoId && token ? (
              <MiniaturaCelular token={token} celularId={c.id} fotoId={c.portadaFotoId} alt="" />
            ) : (
              <span className="foto-miniatura" aria-hidden="true" />
            )}{" "}
            {/* Los espacios entre partes separan las palabras en el nombre del enlace; en la grilla no ocupan lugar. */}
            <span className="orden-row-cuerpo">
              <span className="client-name">
                {c.marca} {c.modelo} {c.almacenamiento}
                {c.color && (
                  <>
                    {" "}
                    <span className="client-meta">· {c.color}</span>
                  </>
                )}
              </span>{" "}
              <span className="client-meta">
                Estado físico: {nombreDeEstadoFisico(c.estadoFisico)} ·{" "}
                {c.precioVenta === null ? "Sin precio" : formatearMonto(c.precioVenta)}
              </span>
            </span>{" "}
            <span className="estado-chip" data-estado={c.estado}>
              {nombreDeEstadoCelular(c.estado)}
              {vence && (
                <span className="reserva-vence" data-vencido={vence === "vencida" || undefined}>
                  {" · "}
                  {vence}
                </span>
              )}
            </span>
          </Link>
          {c.ventaCaida && (
            <AvisoVentaCaida
              celular={c}
              puedeGestionar={puedeGestionar}
              ocupado={ocupado}
              error={errorAlPublicar?.id === c.id ? errorAlPublicar.mensaje : null}
              onPublicar={() => onPublicar(c)}
              editar={`/celulares/${c.id}?editar=1`}
            />
          )}
        </li>
        );
      })}
    </ul>
  );
}
