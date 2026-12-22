"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { hoyEnArgentina } from "@/features/compras/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import {
  PERMISOS_FINANZAS,
  descargarMovimientosCsv,
  mensajeDeError,
  obtenerResumenFinanciero,
  type MontosPorFuente,
  type ResumenFinanciero,
} from "./api";
import { GraficoSerieDiaria } from "./grafico-serie-diaria";
import {
  PERIODOS,
  describirRango,
  rangoDePeriodo,
  validarRango,
  type Periodo,
  type Rango,
} from "./periodo";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";

type Resultado =
  | { clave: string; kind: "listo"; resumen: ResumenFinanciero }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error"; mensaje: string };

const FUENTES: { clave: Exclude<keyof MontosPorFuente, "total">; nombre: string }[] = [
  { clave: "reparaciones", nombre: "Reparaciones" },
  { clave: "celulares", nombre: "Celulares" },
  { clave: "mostrador", nombre: "Mostrador" },
  { clave: "pedidosWeb", nombre: "Pedidos web" },
];

const ERROR_CARGA = "No se pudo cargar el resumen. Verificá que el backend esté corriendo e intentá de nuevo.";

/** Un período sin ventas, gastos, retiros, ajustes, anulaciones ni movimientos en ninguna cuenta. */
export function periodoSinMovimientos(r: ResumenFinanciero): boolean {
  return (
    r.ventas.total === 0 &&
    r.costoDeLoVendido.total === 0 &&
    r.gastosOperativos.total === 0 &&
    r.retiros === 0 &&
    r.ajustesDeCaja === 0 &&
    r.ventasAnuladas.cantidad === 0 &&
    r.cuentas.every((c) => c.ingresos === 0 && c.egresos === 0)
  );
}

/** Ítems vendidos sin costo cargado, sumando todas las fuentes. */
export const ventasSinCosto = (r: ResumenFinanciero) =>
  r.advertencias.filter((a) => a.codigo === "costo_faltante").reduce((total, a) => total + a.cantidad, 0);

/** Reportes de F11 (S33/S34): ganancia del período explicada, ventas por fuente, gastos, cuentas, serie diaria y CSV. */
export function FinanzasPage() {
  const { user } = useAuth();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeVer = permisos.includes(PERMISOS_FINANZAS.ver);
  const puedeCaja = permisos.includes(PERMISOS_FINANZAS.caja);

  const [hoy] = useState(() => hoyEnArgentina());
  const [periodo, setPeriodo] = useState<Periodo>("este_mes");
  const [personalizado, setPersonalizado] = useState<Rango>(() => rangoDePeriodo("este_mes", hoyEnArgentina()));
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [descargando, setDescargando] = useState(false);
  const [errorDescarga, setErrorDescarga] = useState<string | null>(null);

  const rango: Rango = periodo === "personalizado" ? personalizado : rangoDePeriodo(periodo, hoy);
  const errorRango = periodo === "personalizado" ? validarRango(personalizado.desde, personalizado.hasta) : null;
  const { desde, hasta } = rango;
  const clave = errorRango ? null : `${desde}|${hasta}|${recarga}`;
  const actualizando = clave !== null && resultado?.clave !== clave;

  useEffect(() => {
    if (!user || !puedeVer || clave === null) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerResumenFinanciero(t, desde, hasta, controller.signal))
      .then((resumen) => setResultado({ clave, kind: "listo", resumen }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        if (e instanceof ApiError && e.status === 403) return setResultado({ clave, kind: "sinPermiso" });
        setResultado({ clave, kind: "error", mensaje: mensajeDeError(e, ERROR_CARGA) });
      });
    return () => controller.abort();
  }, [user, puedeVer, clave, desde, hasta]);

  function elegirPeriodo(nuevo: Periodo) {
    setErrorDescarga(null);
    // Al pasar a "personalizado" se arranca desde el período que se estaba viendo.
    if (nuevo === "personalizado" && periodo !== "personalizado") setPersonalizado(rango);
    setPeriodo(nuevo);
  }

  async function descargar() {
    if (!user || errorRango || descargando) return;
    setDescargando(true);
    setErrorDescarga(null);
    try {
      const { archivo, nombre } = await descargarMovimientosCsv(await user.getIdToken(), desde, hasta);
      const url = URL.createObjectURL(archivo);
      const enlace = document.createElement("a");
      enlace.href = url;
      enlace.download = nombre;
      document.body.appendChild(enlace);
      enlace.click();
      enlace.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (e) {
      setErrorDescarga(mensajeDeError(e, "No se pudo descargar el CSV. Intentá de nuevo."));
    } finally {
      setDescargando(false);
    }
  }

  const encabezado = (
    <>
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>
      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/finanzas" />
    </>
  );

  if (me.kind === "cargando") {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <p className="gate-message" role="status">
          Cargando…
        </p>
      </main>
    );
  }
  if (!puedeVer || resultado?.kind === "sinPermiso") {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <h1 className="page-title">Finanzas</h1>
        <p className="form-error" role="alert">
          Tu rol no permite ver las finanzas.
        </p>
      </main>
    );
  }

  const resumen = resultado?.kind === "listo" ? resultado.resumen : null;

  return (
    <main className="shell shell-wide fin-pagina">
      {encabezado}

      <div className="section-head">
        <h1 className="page-title">Finanzas</h1>
        <nav className="form-actions fin-acciones" aria-label="Otras pantallas de finanzas">
          {puedeCaja && (
            <Link href="/caja" className="btn btn-quiet">
              Caja del día
            </Link>
          )}
          <Link href="/finanzas/gastos" className="btn btn-quiet">
            Gastos y retiros
          </Link>
        </nav>
      </div>
      <p className="hero-lead">Cuánto ganó el negocio en el período y de dónde salió.</p>

      <div className="toolbar control-filtros fin-filtros">
        <div className="field fin-campo-periodo">
          <label htmlFor="fin-periodo">Período</label>
          <select id="fin-periodo" value={periodo} onChange={(e) => elegirPeriodo(e.target.value as Periodo)}>
            {PERIODOS.map((p) => (
              <option key={p.id} value={p.id}>
                {p.label}
              </option>
            ))}
          </select>
        </div>
        {periodo === "personalizado" && (
          <>
            <div className="field">
              <label htmlFor="fin-desde">Desde</label>
              <input
                id="fin-desde"
                type="date"
                value={personalizado.desde}
                aria-invalid={errorRango !== null || undefined}
                aria-describedby={errorRango ? "fin-error-rango" : undefined}
                onChange={(e) => setPersonalizado((r) => ({ ...r, desde: e.target.value }))}
              />
            </div>
            <div className="field">
              <label htmlFor="fin-hasta">Hasta</label>
              <input
                id="fin-hasta"
                type="date"
                value={personalizado.hasta}
                aria-invalid={errorRango !== null || undefined}
                aria-describedby={errorRango ? "fin-error-rango" : undefined}
                onChange={(e) => setPersonalizado((r) => ({ ...r, hasta: e.target.value }))}
              />
            </div>
          </>
        )}
        <button
          type="button"
          className="btn btn-quiet fin-descargar"
          disabled={errorRango !== null || descargando}
          onClick={() => void descargar()}
        >
          {descargando ? "Descargando…" : "Descargar movimientos (CSV)"}
        </button>
      </div>

      {errorRango && (
        <p id="fin-error-rango" className="form-error" role="alert">
          {errorRango}
        </p>
      )}
      {errorDescarga && (
        <p className="form-error" role="alert">
          {errorDescarga}
        </p>
      )}

      {!errorRango && (
        <>
          {resultado?.kind === "error" && (
            <div className="form-error" role="alert">
              <p>{resultado.mensaje}</p>
              <button type="button" className="btn btn-quiet" onClick={() => setRecarga((n) => n + 1)}>
                Reintentar
              </button>
            </div>
          )}
          {!resultado && (
            <p className="gate-message" role="status">
              Cargando…
            </p>
          )}
          {resumen && <Resumen resumen={resumen} actualizando={actualizando} />}
        </>
      )}
    </main>
  );
}

function Resumen({ resumen: r, actualizando }: { resumen: ResumenFinanciero; actualizando: boolean }) {
  const periodoTexto = describirRango(r);
  const sinCosto = ventasSinCosto(r);

  if (periodoSinMovimientos(r)) {
    return (
      <div className="fin-resumen-cuerpo" aria-busy={actualizando}>
        <p className="fin-vacio" role="status">
          No hubo movimientos en este período.
          <span className="muted"> {periodoTexto}.</span>
        </p>
        <Cuentas resumen={r} />
      </div>
    );
  }

  return (
    <div className="fin-resumen-cuerpo" aria-busy={actualizando}>
      {sinCosto > 0 && (
        <div className="fin-advertencia" role="note">
          <p>
            <strong>
              {sinCosto} {sinCosto === 1 ? "producto vendido" : "productos vendidos"} sin costo cargado:
            </strong>{" "}
            la ganancia puede estar sobrestimada.
          </p>
          <details>
            <summary>Ver detalle</summary>
            <ul>
              {r.advertencias.map((a) => (
                <li key={`${a.codigo}-${a.fuente}`}>{a.mensaje}</li>
              ))}
            </ul>
          </details>
        </div>
      )}

      <section className="fin-bloque fin-hero" aria-labelledby="fin-neta-titulo">
        <p id="fin-neta-titulo" className="fin-etiqueta">
          Ganancia neta
        </p>
        <p className="fin-cifra fin-cifra-neta">{formatearMonto(r.gananciaNeta)}</p>
        <p className="fin-texto">{periodoTexto}</p>

        <ol className="fin-tira" aria-label="Cómo se calcula la ganancia neta">
          <TerminoTira nombre="Ventas" monto={r.ventas.total} />
          <TerminoTira operador="−" operadorLeido="menos" nombre="Costo de lo vendido" monto={r.costoDeLoVendido.total} />
          <TerminoTira operador="=" operadorLeido="igual a" nombre="Ganancia bruta" monto={r.gananciaBruta} resultado />
          <TerminoTira operador="−" operadorLeido="menos" nombre="Gastos operativos" monto={r.gastosOperativos.total} />
          <TerminoTira operador="=" operadorLeido="igual a" nombre="Ganancia neta" monto={r.gananciaNeta} resultado final />
        </ol>
      </section>

      <section className="fin-bloque" aria-labelledby="fin-serie-titulo">
        <h2 id="fin-serie-titulo" className="fin-bloque-titulo">
          Ventas y gastos por día
        </h2>
        <GraficoSerieDiaria serie={r.serieDiaria} />
      </section>

      <section className="fin-bloque" aria-labelledby="fin-fuentes-titulo">
        <h2 id="fin-fuentes-titulo" className="fin-bloque-titulo">
          Ventas por fuente
        </h2>
        <table className="tabla-variantes fin-tabla-resumen">
          <thead>
            <tr>
              <th scope="col">Fuente</th>
              <th scope="col" className="num">
                Ventas
              </th>
              <th scope="col" className="num">
                Costo
              </th>
              <th scope="col" className="num">
                Bruta
              </th>
            </tr>
          </thead>
          <tbody>
            {FUENTES.map((f) => (
              <tr key={f.clave}>
                <th scope="row">{f.nombre}</th>
                <td className="num" data-etiqueta="Ventas">
                  {formatearMonto(r.ventas[f.clave])}
                </td>
                <td className="num" data-etiqueta="Costo">
                  {formatearMonto(r.costoDeLoVendido[f.clave])}
                </td>
                <td className="num" data-etiqueta="Bruta">
                  {formatearMonto(r.ventas[f.clave] - r.costoDeLoVendido[f.clave])}
                </td>
              </tr>
            ))}
          </tbody>
          <tfoot>
            <tr>
              <th scope="row">Total</th>
              <td className="num" data-etiqueta="Ventas">
                {formatearMonto(r.ventas.total)}
              </td>
              <td className="num" data-etiqueta="Costo">
                {formatearMonto(r.costoDeLoVendido.total)}
              </td>
              <td className="num" data-etiqueta="Bruta">
                {formatearMonto(r.gananciaBruta)}
              </td>
            </tr>
          </tfoot>
        </table>
        <p className="fin-nota">
          {r.ventasAnuladas.cantidad > 0 ? (
            <>
              Aparte: {r.ventasAnuladas.cantidad}{" "}
              {r.ventasAnuladas.cantidad === 1 ? "venta anulada" : "ventas anuladas"} de mostrador por{" "}
              <span className="fin-nowrap">{formatearMonto(r.ventasAnuladas.monto)}</span>. No cuentan como venta ni
              como costo.
            </>
          ) : (
            "No hubo ventas anuladas en el período."
          )}
        </p>
      </section>

      <div className="fin-dos-columnas">
        <section className="fin-bloque" aria-labelledby="fin-gastos-titulo">
          <h2 id="fin-gastos-titulo" className="fin-bloque-titulo">
            Gastos operativos por categoría
          </h2>
          <GastosPorCategoria gastos={r.gastosOperativos.porCategoria} total={r.gastosOperativos.total} />
        </section>
        <section className="fin-bloque" aria-labelledby="fin-aparte-titulo">
          <h2 id="fin-aparte-titulo" className="fin-bloque-titulo">
            Fuera de la ganancia
          </h2>
          <dl className="fin-aparte">
            <div>
              <dt>Retiros</dt>
              <dd className="fin-aparte-monto">{formatearMonto(r.retiros)}</dd>
              <dd className="fin-aparte-texto">
                Lo que retiraste para gastos personales. No restan ganancia: salen del saldo de las cuentas.
              </dd>
            </div>
            <div>
              <dt>Ajustes de caja</dt>
              <dd className="fin-aparte-monto">
                {r.ajustesDeCaja === 0
                  ? formatearMonto(0)
                  : `${r.ajustesDeCaja > 0 ? "+" : "−"}${formatearMonto(Math.abs(r.ajustesDeCaja))}`}
                <span className="muted fin-aparte-signo">
                  {r.ajustesDeCaja > 0 ? " sobró" : r.ajustesDeCaja < 0 ? " faltó" : ""}
                </span>
              </dd>
              <dd className="fin-aparte-texto">
                Sobrantes y faltantes al cerrar la caja, netos. No son ventas ni gastos: corrigen el efectivo contado.
              </dd>
            </div>
          </dl>
        </section>
      </div>

      <Cuentas resumen={r} />
    </div>
  );
}

function TerminoTira({
  operador,
  operadorLeido,
  nombre,
  monto,
  resultado,
  final,
}: {
  operador?: string;
  operadorLeido?: string;
  nombre: string;
  monto: number;
  resultado?: boolean;
  final?: boolean;
}) {
  return (
    <li className="fin-tira-termino" data-resultado={resultado || undefined} data-final={final || undefined}>
      {operador && (
        <span className="fin-tira-op">
          <span aria-hidden="true">{operador}</span>
          <span className="sr-only">{operadorLeido}</span>
        </span>
      )}
      <span className="fin-tira-nombre">{nombre}</span>
      <span className="fin-tira-monto">{formatearMonto(monto)}</span>
    </li>
  );
}

/** Barras horizontales de una sola tinta (naranja = gastos, como en el gráfico), de mayor a menor como manda el backend. */
function GastosPorCategoria({ gastos, total }: { gastos: { categoria: string; monto: number }[]; total: number }) {
  if (gastos.length === 0) return <p className="muted">No hubo gastos operativos en el período.</p>;
  const maximo = Math.max(...gastos.map((g) => g.monto));
  return (
    <>
      <ul className="fin-barras">
        {gastos.map((g) => {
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
        Total: <strong className="fin-nowrap">{formatearMonto(total)}</strong>. Las compras de mercadería no son gasto:
        entran como costo cuando se vende.
      </p>
    </>
  );
}

function Cuentas({ resumen: r }: { resumen: ResumenFinanciero }) {
  return (
    <section className="fin-bloque" aria-labelledby="fin-cuentas-titulo">
      <h2 id="fin-cuentas-titulo" className="fin-bloque-titulo">
        Cuentas
      </h2>
      {r.cuentas.length === 0 ? (
        <p className="muted">No hay cuentas de dinero cargadas.</p>
      ) : (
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
                Saldo actual
              </th>
            </tr>
          </thead>
          <tbody>
            {r.cuentas.map((c) => (
              <tr key={c.cuentaId}>
                <th scope="row">{c.nombre}</th>
                <td className="num" data-etiqueta="Entró">
                  {formatearMonto(c.ingresos)}
                </td>
                <td className="num" data-etiqueta="Salió">
                  {formatearMonto(c.egresos)}
                </td>
                <td className="num fin-saldo" data-etiqueta="Saldo actual">
                  {formatearMonto(c.saldoActual)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      <p className="fin-nota">Entró y salió: en el período, incluye compras y retiros. Saldo actual: hoy.</p>
    </section>
  );
}
