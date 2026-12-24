"use client";

import Link from "next/link";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import type { Pagina } from "@/features/clientes/api";
import { textoDeEstadoDePago } from "@/features/cuenta/pestana-compras";
import { formatearMonto } from "@/features/reparaciones/api";
import type { CelularDePedidoDto } from "@/features/tienda/carrito/api";
import { CelularDePedido } from "@/features/tienda/carrito/celular-de-pedido";
import { faltaPagar } from "@/features/tienda/carrito/pago";
import { ApiError } from "@/lib/api/client";
import {
  FILTROS_DE_ESTADO,
  FILTROS_DE_PAGO,
  FILTRO_POR_DEFECTO,
  avisoDeIphone,
  listarPedidos,
  nombreDeEstadoPedido,
  obtenerFotoDeCelularDePedido,
  textoDeVencimiento,
  type FiltrosPedidos,
  type PedidoPanelResumen,
} from "./api";
import { Marca } from "@/components/marca";
import { AvisoDeFiltro } from "@/features/panel/aviso-de-filtro";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { useLlegadaFiltrada } from "@/features/panel/use-llegada-filtrada";
// `CelularDePedido` usa las clases de "Mis compras" (todas con prefijo cuenta-).
import "@/features/cuenta/cuenta.css";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<PedidoPanelResumen>; ahora: number }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

/** Lo que abre "Para hacer hoy". Los desplegables quedan diciendo lo mismo que el aviso. */
const LLEGADAS = {
  "pago=informado": {
    filtros: { estado: "", pago: "informado" },
    aviso: "Estás viendo solo los pedidos con un comprobante para revisar.",
    vacio: "No hay comprobantes para revisar.",
  },
  "pago=a_devolver": {
    filtros: { estado: "", pago: "a_devolver" },
    aviso: "Estás viendo solo los pedidos con un pago para devolver.",
    vacio: "No hay pagos para devolver.",
  },
  "pendiente=entregar": {
    filtros: { estado: "activos", pago: "pagado", pendiente: "entregar" },
    aviso: "Estás viendo solo los pedidos pagados para entregar.",
    vacio: "No hay pedidos pagados para entregar.",
  },
};
const CLAVES_DE_LLEGADA = Object.keys(LLEGADAS) as (keyof typeof LLEGADAS)[];

const unidades = (n: number) => `${n} ${n === 1 ? "unidad" : "unidades"}`;

/** Alto mínimo de 44 px para el dedo. */
const ALTO_TACTIL = { minHeight: "2.75rem" };

/**
 * Chip del estado del pago, con los textos de "Mis compras" salvo el de la devolución, que allá le habla al cliente
 * ("Te lo devolvemos"). Sin nada que destacar (`sin_pagar`) no se muestra.
 */
export function ChipDePago({ estado }: { estado: string }) {
  const texto = estado === "a_devolver" ? "A devolver" : textoDeEstadoDePago(estado);
  if (!texto) return null;
  return (
    <span className="estado-chip pago-estado" data-estado={estado}>
      {texto}
    </span>
  );
}

/** Descarga las fotos de los iPhones de un pedido. Estable: si cambia, `CelularDePedido` las vuelve a pedir. */
export function useFotosDePedido(pedidoId: string) {
  const { user } = useAuth();
  return useCallback(
    async (celularId: string, signal: AbortSignal) => {
      if (!user) throw new Error("Sin sesión");
      return obtenerFotoDeCelularDePedido(await user.getIdToken(), pedidoId, celularId, signal);
    },
    [user, pedidoId],
  );
}

/** Los iPhones de un pedido en su fila de la lista. */
function CelularesDeLaFila({ pedidoId, celulares }: { pedidoId: string; celulares: CelularDePedidoDto[] }) {
  const cargarFoto = useFotosDePedido(pedidoId);
  return (
    <span style={{ display: "grid", gap: "0.5rem", marginTop: "0.5rem" }}>
      {celulares.map((celular) => (
        <CelularDePedido key={celular.celularId} celular={celular} cargarFoto={cargarFoto} />
      ))}
    </span>
  );
}

/** Pedidos de la tienda: filtros por estado (activos de entrada) y por pago, búsqueda y listado paginado. */
export function PedidosPage() {
  const { user } = useAuth();

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<FiltrosPedidos>({ estado: FILTRO_POR_DEFECTO, pago: "", q: "", page: 1 });
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const { filtro, soltar } = useLlegadaFiltrada("/pedidos", CLAVES_DE_LLEGADA, (llegada) => {
    setTexto("");
    setConsulta({ ...LLEGADAS[llegada].filtros, q: "", page: 1 });
  });

  const clave = `${consulta.estado}|${consulta.pago}|${consulta.pendiente ?? ""}|${consulta.q}|${consulta.page}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => listarPedidos(t, consulta, controller.signal))
      .then((pagina) => setResultado({ clave, kind: "listo", pagina, ahora: Date.now() }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
  }, [user, consulta, clave]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta((c) => ({ ...c, q: texto, page: 1 }));
  }

  function limpiar() {
    setTexto("");
    setConsulta((c) => ({ ...c, q: "", page: 1 }));
  }

  function verTodo() {
    setTexto("");
    setConsulta({ estado: "", pago: "", q: "", page: 1 });
    soltar();
  }

  function filtrarPorEstado(estado: string) {
    setConsulta((c) => ({ ...c, estado, pendiente: undefined, page: 1 }));
    soltar();
  }

  function filtrarPorPago(pago: string) {
    setConsulta((c) => ({
      ...c,
      pago,
      pendiente: undefined,
      // Lo que hay que devolver siempre es de un pedido cancelado: con "Activos" la lista saldría vacía.
      estado: pago === "a_devolver" && c.estado !== "cancelado" ? "" : c.estado,
      page: 1,
    }));
    soltar();
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  // Momento de la respuesta: el "vence en X h" se calcula contra él (no contra cada render).
  const ahora = resultado?.kind === "listo" ? resultado.ahora : 0;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/pedidos" />

      <div className="section-head">
        <h1 className="page-title">Pedidos</h1>
      </div>

      {filtro && <AvisoDeFiltro texto={LLEGADAS[filtro].aviso} verTodo="Ver todos los pedidos" onVerTodo={verTodo} />}

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda-pedidos" className="sr-only">
            Buscar pedidos
          </label>
          <input
            id="busqueda-pedidos"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Número, nombre o teléfono"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.q && (
            <button type="button" className="btn btn-quiet" onClick={limpiar}>
              Quitar filtro
            </button>
          )}
        </form>

        <div className="field">
          <label htmlFor="filtro-estado-pedido">Estado</label>
          <select
            id="filtro-estado-pedido"
            style={ALTO_TACTIL}
            value={consulta.estado}
            onChange={(e) => filtrarPorEstado(e.target.value)}
          >
            {FILTROS_DE_ESTADO.map((f) => (
              <option key={f.valor} value={f.valor}>
                {f.nombre}
              </option>
            ))}
          </select>
        </div>

        <div className="field">
          <label htmlFor="filtro-pago-pedido">Pago</label>
          <select
            id="filtro-pago-pedido"
            style={ALTO_TACTIL}
            value={consulta.pago}
            onChange={(e) => filtrarPorPago(e.target.value)}
          >
            {FILTROS_DE_PAGO.map((f) => (
              <option key={f.valor} value={f.valor}>
                {f.nombre}
              </option>
            ))}
          </select>
        </div>
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los pedidos.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando pedidos…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? consulta.q
                ? "Ningún pedido coincide con la búsqueda."
                : filtro
                  ? LLEGADAS[filtro].vacio
                  : "No hay pedidos para mostrar."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "pedido" : "pedidos"}`}
          </p>

          <div aria-busy={actualizando}>
            <ul className="client-list">
              {pagina.items.map((p) => {
                // Con el pago informado o pagado la reserva ya no vence.
                const vence = p.estado === "pendiente" && faltaPagar(p) ? textoDeVencimiento(p.venceEn, ahora) : null;
                return (
                  <li key={p.id}>
                    <Link className="orden-row pedido-row" href={`/pedidos/${p.id}`}>
                      <span className="orden-row-cuerpo">
                        <span className="client-name">
                          <span className="sr-only">Pedido</span> {p.numero}{" "}
                          <span className="client-meta">· {p.cliente.nombre}</span>
                        </span>{" "}
                        <span className="client-meta">
                          {formatearMonto(p.total)} · {unidades(p.cantidadDeUnidades)}
                          {vence && (
                            <>
                              {" · "}
                              <span className="pedido-vence" data-vencido={vence === "venció" || undefined}>
                                {vence}
                              </span>
                            </>
                          )}
                        </span>
                        {avisoDeIphone(p) && (
                          <span className="client-meta pedido-vence" data-vencido style={{ display: "block", marginTop: "0.25rem" }}>
                            {avisoDeIphone(p)}
                          </span>
                        )}
                        {p.celulares.length > 0 && <CelularesDeLaFila pedidoId={p.id} celulares={p.celulares} />}
                      </span>{" "}
                      {/* Uno debajo del otro: en el celular no entran los dos al lado del número. */}
                      <span className="orden-row-estados" style={{ flexDirection: "column", alignItems: "flex-end" }}>
                        <span className="estado-chip pedido-estado" data-estado={p.estado}>
                          {nombreDeEstadoPedido(p.estado)}
                        </span>{" "}
                        <ChipDePago estado={p.estadoDePago} />
                      </span>
                    </Link>
                  </li>
                );
              })}
            </ul>
          </div>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de pedidos">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page <= 1 || actualizando}
                onClick={() => setConsulta((c) => ({ ...c, page: c.page - 1 }))}
              >
                Anterior
              </button>
              <span>
                Página {pagina.page} de {pagina.totalPages}
              </span>
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page >= pagina.totalPages || actualizando}
                onClick={() => setConsulta((c) => ({ ...c, page: c.page + 1 }))}
              >
                Siguiente
              </button>
            </nav>
          )}
        </>
      )}
    </main>
  );
}
