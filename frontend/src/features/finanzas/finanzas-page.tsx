"use client";

import { useCallback, useState } from "react";
import { BackLink } from "@/components/back-link";
import { ErrorConReintento } from "@/components/error-con-reintento";
import { Marca } from "@/components/marca";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { hoyEnArgentina } from "@/features/compras/api";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { rangoEnPalabras } from "@/features/ventas/api";
import { VentaPorVenta } from "@/features/ventas/venta-por-venta";
import { PERMISOS_FINANZAS, obtenerResumenFinanciero } from "./api";
import { periodoSinMovimientos } from "./cuenta";
import { DeDondeSalio } from "./de-donde-salio";
import { FaltaElCosto } from "./falta-el-costo";
import { LaCuenta } from "./la-cuenta";
import { MasDetalle } from "./mas-detalle";
import { rangoDePeriodo, validarRango, type Periodo, type Rango } from "./periodo";
import { SelectorDePeriodo } from "./selector-de-periodo";
import { usePedido } from "./use-pedido";

const ERROR_CUENTA = "No se pudo hacer la cuenta. Revisá la conexión e intentá de nuevo.";

/**
 * Cuánto quedó: vendiste, te costó, gastaste, te quedó. Un solo período para toda la pantalla, con dos pedidos que no
 * dependen uno del otro: el resumen (la cuenta, los orígenes y el detalle) y las ventas (`VentaPorVenta`).
 */
export function FinanzasPage() {
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeVer = permisos.includes(PERMISOS_FINANZAS.ver);

  const [hoy, setHoy] = useState(() => hoyEnArgentina());
  const [periodo, setPeriodo] = useState<Periodo>("este_mes");
  const [personalizado, setPersonalizado] = useState<Rango>(() => rangoDePeriodo("este_mes", hoyEnArgentina()));

  const { desde, hasta } = periodo === "personalizado" ? personalizado : rangoDePeriodo(periodo, hoy);
  const errorFechas = periodo === "personalizado" ? validarRango(desde, hasta) : null;

  const pedirResumen = useCallback(
    (token: string, signal: AbortSignal) => obtenerResumenFinanciero(token, desde, hasta, signal),
    [desde, hasta],
  );
  const cuenta = usePedido(puedeVer && !errorFechas ? `${desde}|${hasta}` : null, pedirResumen, ERROR_CUENTA);
  const resumen = cuenta.datos;

  function elegirPeriodo(nuevo: Periodo) {
    // "Elegir fechas" arranca desde el período que se estaba viendo.
    if (nuevo === "personalizado" && periodo !== "personalizado") setPersonalizado({ desde, hasta });
    // La app puede quedar abierta de un día para el otro.
    setHoy(hoyEnArgentina());
    setPeriodo(nuevo);
  }

  const encabezado = (
    <>
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>
      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/finanzas" />
      <h1 className="page-title">Cuánto quedó</h1>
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
  if (!puedeVer || cuenta.sinPermiso) {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <p className="form-error" role="alert">
          {me.kind === "error"
            ? "No se pudo verificar tu rol. Revisá la conexión y volvé a abrir la página."
            : "Tu rol no permite ver las cuentas del negocio."}
        </p>
      </main>
    );
  }

  return (
    <main className="shell shell-wide fin-pagina plata">
      {encabezado}
      <SelectorDePeriodo
        periodo={periodo}
        fechas={personalizado}
        error={errorFechas}
        onElegir={elegirPeriodo}
        onCambiarFecha={(cual, dia) => setPersonalizado((r) => ({ ...r, [cual]: dia }))}
      />

      {!errorFechas && (
        <div className="plata-cuerpo">
          {cuenta.error ? (
            <ErrorConReintento mensaje={cuenta.error} onReintentar={cuenta.reintentar} />
          ) : resumen && periodoSinMovimientos(resumen) ? (
            <p className="fin-vacio" role="status">
              No hubo movimientos en este período.
              <span className="muted"> {rangoEnPalabras({ desde, hasta }, hoy)}.</span>
            </p>
          ) : (
            <div className="plata-arriba">
              <LaCuenta resumen={resumen} fechas={rangoEnPalabras({ desde, hasta }, hoy)} />
              <div className="plata-costado">
                {resumen && <FaltaElCosto resumen={resumen} permisos={permisos} />}
                <DeDondeSalio resumen={resumen} />
              </div>
            </div>
          )}

          <VentaPorVenta desde={desde} hasta={hasta} hoy={hoy} permisos={permisos} />
          <MasDetalle resumen={resumen} desde={desde} hasta={hasta} />
        </div>
      )}
    </main>
  );
}
