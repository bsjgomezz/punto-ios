"use client";

import { useState } from "react";
import { BackLink } from "@/components/back-link";
import { ErrorConReintento } from "@/components/error-con-reintento";
import { Marca } from "@/components/marca";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { PERMISOS_FINANZAS } from "./api";
import { ContarLaPlata } from "./contar-la-plata";
import { ConteoGuardado } from "./conteo-guardado";
import { CuentasAnteriores } from "./cuentas-anteriores";
import { EnElCajon } from "./en-el-cajon";
import { MovimientosDelEfectivo } from "./movimientos-del-efectivo";
import { useContar } from "./use-contar";

/** Caja: cuánta plata tiene que haber en el cajón, contarla, y lo que entró y salió desde la última vez. */
export function CajaPage() {
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeOperar = permisos.includes(PERMISOS_FINANZAS.caja);
  const puedeCargarGastos = [PERMISOS_FINANZAS.ver, PERMISOS_FINANZAS.gastos].every((p) => permisos.includes(p));
  const caja = useContar(puedeOperar);
  const { lectura, conocido, contando } = caja;
  /** Al salir de contar sin guardar, el foco vuelve al botón que lo abrió. */
  const [volvio, setVolvio] = useState(false);

  const encabezado = (
    <>
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>
      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/caja" />
      <h1 className="page-title">Caja</h1>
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
  if (!puedeOperar || lectura.sinPermiso) {
    return (
      <main className="shell shell-wide">
        {encabezado}
        <p className="form-error" role="alert">
          {me.kind === "error"
            ? "No se pudo verificar tu rol. Revisá la conexión y volvé a abrir la página."
            : "Tu rol no permite ver el efectivo del local."}
        </p>
      </main>
    );
  }

  // Con la cuenta en duda, el error y su Reintentar van al lado de Guardar.
  const error = caja.enDuda && contando ? null : lectura.error;

  return (
    <main className="shell shell-wide fin-pagina plata">
      {encabezado}
      <div className="plata-cuerpo">
        <div className="plata-arriba">
          <div className="plata-costado">
            {caja.guardado && <ConteoGuardado conteo={caja.guardado} />}
            {error && <ErrorConReintento mensaje={error} onReintentar={lectura.reintentar} />}
            {(!error || contando) && (
              <section className="fin-bloque caja-cajon" aria-labelledby="caja-titulo">
                <EnElCajon
                  idTitulo="caja-titulo"
                  conocido={conocido}
                  efectivo={lectura.datos}
                  leyendo={lectura.cargando}
                  usuarioId={me.kind === "listo" ? me.me.usuarioId : null}
                />
                {contando && conocido ? (
                  <ContarLaPlata
                    conocido={conocido}
                    efectivo={lectura.datos}
                    errorDeLectura={lectura.error}
                    guardando={caja.guardando}
                    aviso={caja.aviso}
                    enDuda={caja.enDuda}
                    puedeCargarGastos={puedeCargarGastos}
                    onEscribir={caja.alEscribir}
                    onGuardar={(contado, nota) => {
                      setVolvio(false);
                      void caja.guardar(contado, nota);
                    }}
                    onVolver={() => {
                      setVolvio(true);
                      caja.volver();
                    }}
                    onReintentar={lectura.reintentar}
                  />
                ) : (
                  <button type="button" className="btn caja-boton" disabled={!conocido} autoFocus={volvio} onClick={caja.empezar}>
                    Contar la plata
                  </button>
                )}
              </section>
            )}
          </div>
          {!lectura.error && <MovimientosDelEfectivo efectivo={lectura.datos} />}
        </div>
        {conocido !== null && conocido.ultimoId !== null && <CuentasAnteriores guardadas={caja.guardadas} />}
      </div>
    </main>
  );
}
