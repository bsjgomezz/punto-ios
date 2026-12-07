"use client";

import { useId, useState, type KeyboardEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { buscarClientes, type Cliente } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import type { ClienteDeReserva } from "./reservas-api";

type Busqueda = { kind: "buscando" } | { kind: "listo"; clientes: Cliente[] } | { kind: "error"; mensaje: string };

/** Nombre para mostrar de una ficha: "Apellido, Nombre" (igual que en Clientes y en el alta de reparación). */
export const nombreDeFicha = (c: Pick<Cliente, "nombre" | "apellido">) => `${c.apellido}, ${c.nombre}`;

/**
 * Elige la ficha del cliente con la misma búsqueda que Clientes y el alta de reparación (nombre, apellido o teléfono).
 * Va dentro de otros formularios: no usa un `<form>` propio (Enter en el campo también busca). Con `opcional`, sin
 * ficha elegida queda "Consumidor final".
 */
export function BuscadorDeCliente({
  etiqueta,
  elegido,
  onElegir,
  opcional = false,
  deshabilitado = false,
}: {
  etiqueta: string;
  elegido: ClienteDeReserva | null;
  onElegir: (cliente: ClienteDeReserva | null) => void;
  opcional?: boolean;
  deshabilitado?: boolean;
}) {
  const { user } = useAuth();
  const idCampo = useId();
  const [texto, setTexto] = useState("");
  const [busqueda, setBusqueda] = useState<Busqueda | null>(null);
  // Con una ficha elegida, el buscador se abre solo para cambiarla.
  const [cambiando, setCambiando] = useState(false);

  async function buscar() {
    if (!user || !texto.trim()) return;
    setBusqueda({ kind: "buscando" });
    try {
      const pagina = await buscarClientes(await user.getIdToken(), { q: texto, page: 1 });
      setBusqueda({ kind: "listo", clientes: pagina.items });
    } catch (error) {
      setBusqueda({
        kind: "error",
        mensaje:
          error instanceof ApiError && error.status === 403
            ? "Tu rol no permite buscar clientes."
            : "No se pudieron buscar los clientes. Intentá de nuevo.",
      });
    }
  }

  function alTeclear(evento: KeyboardEvent<HTMLInputElement>) {
    if (evento.key !== "Enter") return;
    evento.preventDefault();
    void buscar();
  }

  function elegir(cliente: Cliente) {
    onElegir({ id: cliente.id, nombre: nombreDeFicha(cliente), telefono: cliente.telefono });
    setCambiando(false);
    setBusqueda(null);
    setTexto("");
  }

  const mostrarBuscador = !elegido || cambiando;

  return (
    <fieldset className="field buscador-cliente" disabled={deshabilitado}>
      <legend>{etiqueta}</legend>
      {elegido ? (
        <p className="buscador-cliente-elegido">
          <strong>{elegido.nombre}</strong> <span className="client-meta">· {elegido.telefono}</span>{" "}
          {!cambiando && (
            <button type="button" className="btn btn-quiet btn-small" onClick={() => setCambiando(true)}>
              Cambiar
            </button>
          )}
          {opcional && (
            <button type="button" className="btn btn-quiet btn-small" onClick={() => onElegir(null)}>
              Quitar (consumidor final)
            </button>
          )}
        </p>
      ) : (
        opcional && <p className="buscador-cliente-elegido">Consumidor final</p>
      )}

      {mostrarBuscador && (
        <>
          <div className="search">
            <label htmlFor={idCampo} className="sr-only">
              Buscar cliente
            </label>
            <input
              id={idCampo}
              type="search"
              value={texto}
              onChange={(e) => setTexto(e.target.value)}
              onKeyDown={alTeclear}
              placeholder="Nombre, apellido o teléfono"
            />
            <button type="button" className="btn btn-quiet" onClick={() => void buscar()}>
              Buscar
            </button>
            {elegido && cambiando && (
              <button type="button" className="btn btn-quiet" onClick={() => setCambiando(false)}>
                No cambiar
              </button>
            )}
          </div>
          {busqueda?.kind === "buscando" && (
            <p className="list-count" role="status">
              Buscando clientes…
            </p>
          )}
          {busqueda?.kind === "error" && (
            <p className="form-error" role="alert">
              {busqueda.mensaje}
            </p>
          )}
          {busqueda?.kind === "listo" && busqueda.clientes.length === 0 && (
            <p className="list-count" role="status">
              No hay clientes con esa búsqueda. Si es nuevo, registralo desde Clientes.
            </p>
          )}
          {busqueda?.kind === "listo" && busqueda.clientes.length > 0 && (
            <ul className="client-list" aria-label="Clientes encontrados">
              {busqueda.clientes.map((c) => (
                <li key={c.id} className="client-row">
                  <button type="button" className="link-button client-name" onClick={() => elegir(c)}>
                    {nombreDeFicha(c)}
                  </button>
                  <span className="client-phone">{c.telefono}</span>
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </fieldset>
  );
}
