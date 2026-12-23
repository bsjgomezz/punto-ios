"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { usePermisosDeSesion } from "@/features/auth/permisos-de-sesion";
import { SessionBar } from "@/features/auth/session-bar";
import { listarVentas as listarVentasDeCelulares, type VentaResumen } from "@/features/celulares/reservas-api";
import { hoyEnArgentina } from "@/features/compras/api";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { formatearMonto } from "@/features/reparaciones/api";
import { FormularioDeAnulacion, useAnulacion } from "./anulacion";
import { PERMISOS_MOSTRADOR, horaDe, listarVentasDeHoy, nombreDeMetodo, type ListadoDeVentas, type VentaDeMostrador } from "./api";
import { Comprobante, mostrarComprobante } from "./comprobante";

type Ventas =
  | { kind: "cargando" }
  /** `desdeLaFicha`: null si no se pudieron leer; el resto igual se ve. */
  | { kind: "listo"; paginas: number; listado: ListadoDeVentas; desdeLaFicha: VentaResumen[] | null }
  | { kind: "error" };

/**
 * Celulares vendidos hoy desde su ficha (los que tenían seña). Los que se cobraron en Vender ya están en la lista de ventas
 * y los de un pedido, en Pedidos.
 */
async function vendidosDesdeLaFicha(token: string, signal: AbortSignal): Promise<VentaResumen[]> {
  const hoy = hoyEnArgentina();
  const pagina = await listarVentasDeCelulares(token, { desde: hoy, hasta: hoy, page: 1, pageSize: 100 }, signal);
  return pagina.items.filter((v) => !v.ventaMostradorId && !v.pedido);
}

const idDeVer = (venta: string) => `ver-${venta}`;

const contar = (n: number, singular: string, plural: string) => `${n} ${n === 1 ? singular : plural}`;

/** Qué se vendió, para reconocer la venta: "iPhone 13 128 GB + 2 accesorios" o "2 unidades". */
function resumenDe(venta: VentaDeMostrador): string {
  const celulares = venta.celulares ?? [];
  if (celulares.length === 0) return contar(venta.unidades, "unidad", "unidades");
  const accesorios = venta.items.reduce((suma, i) => suma + i.cantidad, 0);
  return [...celulares.map((c) => c.nombre), ...(accesorios > 0 ? [contar(accesorios, "accesorio", "accesorios")] : [])].join(" + ");
}

/** Ventas de hoy: el total por método de pago, cada venta con su comprobante y, con permiso, la anulación. */
export function VentasDeHoyPage() {
  const { user } = useAuth();
  const permisos = usePermisosDeSesion() ?? [];
  const puedeAnular = permisos.includes(PERMISOS_MOSTRADOR.anular);
  const veCelulares = permisos.includes("celulares.ver");

  const [ventas, setVentas] = useState<Ventas>({ kind: "cargando" });
  const [recarga, setRecarga] = useState(0);
  const [paginas, setPaginas] = useState(1);
  const [comprobante, setComprobante] = useState<VentaDeMostrador | null>(null);
  const titulo = useRef<HTMLHeadingElement>(null);
  const anulacion = useAnulacion((anulada) => {
    setComprobante((actual) => (actual?.id === anulada.id ? anulada : actual));
    setRecarga((n) => n + 1);
  });

  // Al volver a esta pantalla Next repite el efecto: aparecen las ventas nuevas.
  useEffect(() => {
    if (!user) return;
    const control = new AbortController();
    user
      .getIdToken()
      .then((token) =>
        Promise.all([
          listarVentasDeHoy(token, paginas, control.signal),
          veCelulares ? vendidosDesdeLaFicha(token, control.signal).catch(() => null) : [],
        ]),
      )
      .then(([listado, desdeLaFicha]) => {
        if (!control.signal.aborted) setVentas({ kind: "listo", paginas, listado, desdeLaFicha });
      })
      .catch(() => {
        if (!control.signal.aborted) setVentas({ kind: "error" });
      });
    return () => control.abort();
  }, [user, veCelulares, recarga, paginas]);

  const idDelComprobante = comprobante?.id;
  useEffect(() => {
    if (idDelComprobante) mostrarComprobante(titulo.current);
  }, [idDelComprobante]);
  // Y se cierra al salir: al volver se ve la lista.
  useEffect(() => () => setComprobante(null), []);

  function cerrarComprobante(id: string) {
    setComprobante(null);
    document.getElementById(idDeVer(id))?.focus();
  }

  function reintentar() {
    setVentas({ kind: "cargando" });
    setRecarga((n) => n + 1);
  }

  return (
    <main className="shell shell-wide mostrador mostrador-angosto">
      <header className="panel-head no-imprimir">
        <Marca />
        <SessionBar />
      </header>

      <div className="no-imprimir">
        <BackLink href="/panel">Volver al panel</BackLink>
        <PestanasDeSeccion ruta="/mostrador/ventas" />
        <h1 className="page-title">Ventas de hoy</h1>
      </div>

      {comprobante && (
        <Comprobante
          venta={comprobante}
          tituloRef={titulo}
          cerrar={{ texto: "Cerrar", onCerrar: () => cerrarComprobante(comprobante.id) }}
        />
      )}

      {ventas.kind === "cargando" && (
        <p className="gate-message no-imprimir" role="status">
          Cargando ventas…
        </p>
      )}
      {ventas.kind === "error" && (
        <p className="form-error no-imprimir" role="alert">
          No se pudieron cargar las ventas de hoy.{" "}
          <button type="button" className="btn btn-quiet" onClick={reintentar}>
            Reintentar
          </button>
        </p>
      )}
      {ventas.kind === "listo" && (
        <>
          <Lista
            listado={ventas.listado}
            puedeAnular={puedeAnular}
            anulacion={anulacion}
            onVer={setComprobante}
            cargandoMas={ventas.paginas < paginas}
            onVerMas={() => setPaginas((n) => n + 1)}
          />
          <DesdeLaFicha ventas={ventas.desdeLaFicha} />
        </>
      )}
    </main>
  );
}

function Lista({
  listado: { resumen, ventas },
  puedeAnular,
  anulacion,
  onVer,
  cargandoMas,
  onVerMas,
}: {
  listado: ListadoDeVentas;
  puedeAnular: boolean;
  anulacion: ReturnType<typeof useAnulacion>;
  onVer: (venta: VentaDeMostrador) => void;
  cargandoMas: boolean;
  onVerMas: () => void;
}) {
  return (
    <section aria-label="Ventas del mostrador" className="client-form no-imprimir">
      <p className="mostrador-total">
        <span>{contar(resumen.ventas, "venta", "ventas")}</span> <strong>{formatearMonto(resumen.total)}</strong>
      </p>
      {resumen.porMetodo.length > 0 && (
        <ul className="mostrador-por-metodo" aria-label="Total por método de pago">
          {resumen.porMetodo.map((m) => (
            <li key={m.metodo}>
              <span>{m.nombre}</span> <span className="num">{formatearMonto(m.total)}</span>
            </li>
          ))}
        </ul>
      )}
      {resumen.anuladas > 0 && (
        <p className="client-meta">{contar(resumen.anuladas, "anulada (no suma)", "anuladas (no suman)")}.</p>
      )}
      {ventas.items.length === 0 ? (
        <p className="list-count">Todavía no hay ventas hoy.</p>
      ) : (
        <ul className="client-list" aria-label="Ventas del día" aria-busy={cargandoMas}>
          {ventas.items.map((v) => {
            const anulada = v.estado === "anulada";
            return (
              <li key={v.id} className="mostrador-venta">
                <div className="mostrador-venta-datos">
                  <span className="client-name">
                    {v.numero} <span className="client-meta fin-nowrap">{horaDe(v.registradaEn)}</span>
                    {anulada && (
                      <>
                        {" "}
                        <span className="mostrador-anulada fin-nowrap">· Anulada</span>
                      </>
                    )}
                  </span>
                  <span className="client-meta">
                    {resumenDe(v)} · {nombreDeMetodo(v.metodoPago)}
                  </span>
                </div>
                <strong className={`num ${anulada ? "mostrador-tachado" : ""}`}>{formatearMonto(v.total)}</strong>
                <div className="mostrador-venta-acciones">
                  <button
                    id={idDeVer(v.id)}
                    type="button"
                    className="btn btn-quiet"
                    aria-label={`Ver ${v.numero}`}
                    onClick={() => onVer(v)}
                  >
                    Ver
                  </button>
                  {puedeAnular && !anulada && anulacion.id !== v.id && (
                    <button
                      type="button"
                      className="btn btn-quiet"
                      aria-label={`Anular ${v.numero}`}
                      onClick={() => anulacion.abrir(v.id)}
                    >
                      Anular
                    </button>
                  )}
                </div>
                <FormularioDeAnulacion venta={v} anulacion={anulacion} />
              </li>
            );
          })}
        </ul>
      )}
      {ventas.items.length < ventas.totalCount && (
        <button type="button" className="btn btn-quiet vender-ver-mas" disabled={cargandoMas} onClick={onVerMas}>
          {cargandoMas ? "Cargando…" : "Ver más"}
        </button>
      )}
    </section>
  );
}

function DesdeLaFicha({ ventas }: { ventas: VentaResumen[] | null }) {
  if (ventas === null) {
    return (
      <p className="form-error no-imprimir" role="alert">
        No se pudieron cargar los celulares vendidos hoy desde su ficha.
      </p>
    );
  }
  if (ventas.length === 0) return null;
  return (
    <section aria-labelledby="ventas-desde-la-ficha" className="client-form no-imprimir">
      <h2 id="ventas-desde-la-ficha" className="client-form-title">
        Celulares vendidos desde su ficha
      </h2>
      <p className="client-meta">Se cobraron aparte: no suman en el total de arriba.</p>
      <ul className="client-list" aria-label="Celulares vendidos desde su ficha">
        {ventas.map((v) => (
          <li key={v.id}>
            <Link className="orden-row pedido-row" href={`/celulares/${v.celularId}`}>
              <span className="orden-row-cuerpo">
                <span className="client-name">
                  {v.marca} {v.modelo} {v.almacenamiento}
                  {v.color && <span className="client-meta"> · {v.color}</span>}
                </span>{" "}
                <span className="client-meta">
                  {horaDe(v.vendidaEn)} · {v.cliente?.nombre ?? "Consumidor final"}
                  {v.senaAplicada > 0 && ` · Seña ${formatearMonto(v.senaAplicada)}`}
                  {v.saldo > 0 &&
                    ` · Cobrado hoy ${formatearMonto(v.saldo)}${v.metodoPagoSaldo ? ` (${nombreDeMetodo(v.metodoPagoSaldo)})` : ""}`}
                </span>
              </span>{" "}
              <strong className="num">{formatearMonto(v.precioFinal)}</strong>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
