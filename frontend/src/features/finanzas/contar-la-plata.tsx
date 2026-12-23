"use client";

import Link from "next/link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { CampoMonto } from "@/components/campo-monto";
import { ErrorConReintento } from "@/components/error-con-reintento";
import { parsearMonto } from "@/features/accesorios/monto";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { formatearMonto } from "@/features/reparaciones/api";
import { LIMITES_FINANZAS } from "./api";
import { cuandoFue, diferenciaDe } from "./conteo";
import { ResultadoDelConteo } from "./resultado-del-conteo";
import type { Aviso, Conocido, EfectivoLeido } from "./use-contar";

/**
 * Escribir cuánta plata hay y ver en el momento si está justo, sobra o falta. No es un diálogo: con diferencia hay que poder
 * mirar lo que entró y salió sin perder lo escrito. Lo que tiene que haber puede cambiar mientras se cuenta: se recalcula.
 */
export function ContarLaPlata({
  conocido,
  efectivo,
  errorDeLectura,
  guardando,
  aviso,
  enDuda,
  puedeCargarGastos,
  onEscribir,
  onGuardar,
  onVolver,
  onReintentar,
}: {
  conocido: Conocido;
  efectivo: EfectivoLeido | null;
  errorDeLectura: string | null;
  guardando: boolean;
  aviso: Aviso | null;
  /** Se mandó y no se sabe si llegó: hay que volver a leer antes de guardar otra. */
  enDuda: boolean;
  puedeCargarGastos: boolean;
  onEscribir: () => void;
  onGuardar: (contado: number, nota: string | null) => void;
  onVolver: () => void;
  onReintentar: () => void;
}) {
  const puedeGuardar = usePuedeGuardar();
  const formulario = useRef<HTMLFormElement>(null);
  const botonGuardar = useRef<HTMLButtonElement>(null);
  const [cuanto, setCuanto] = useState("");
  const [nota, setNota] = useState("");
  const [error, setError] = useState<string | null>(null);

  const irAlCampo = () => formulario.current?.querySelector("input")?.focus();
  useEffect(irAlCampo, []);

  const monto = parsearMonto(cuanto);
  const contado = monto === undefined || Number.isNaN(monto) || monto > LIMITES_FINANZAS.montoMax ? null : monto;
  const primeraVez = conocido.ultimoId === null;
  const diferencia = contado === null || primeraVez ? null : diferenciaDe(contado, conocido.tieneQueHaber);
  const ocupado = guardando || enDuda;

  function enviar(event: FormEvent) {
    event.preventDefault();
    if (ocupado || !puedeGuardar) return;
    if (contado === null) {
      setError(
        monto !== undefined && monto > LIMITES_FINANZAS.montoMax
          ? `Es demasiado: el máximo es ${formatearMonto(LIMITES_FINANZAS.montoMax)}.`
          : 'Escribí cuánta plata hay, como "40.000". Si no hay nada, "0".',
      );
      irAlCampo();
      return;
    }
    // El campo se apaga mientras se guarda: el foco espera en el botón, que es lo que hay que tocar si algo falla.
    botonGuardar.current?.focus();
    onGuardar(contado, nota.trim() || null);
  }

  return (
    <form ref={formulario} onSubmit={enviar} noValidate className="caja-contar" aria-label="Contar la plata">
      <CampoMonto
        id="caja-cuanto"
        etiqueta="¿Cuánta plata hay?"
        valor={cuanto}
        onCambio={(valor) => {
          setError(null);
          onEscribir();
          setCuanto(valor);
        }}
        requerido
        deshabilitado={ocupado}
      />
      <p className="caja-resultado" aria-live="polite">
        {diferencia !== null && <ResultadoDelConteo diferencia={diferencia} />}
      </p>
      {diferencia !== null && diferencia !== 0 && (
        <div className="caja-sugerencia">
          <p>Fijate si falta cargar algún gasto o un cobro.</p>
          {puedeCargarGastos && (
            <Link href="/finanzas/gastos" className="btn btn-quiet">
              Ir a Gastos
            </Link>
          )}
        </div>
      )}
      <div className="field">
        <label htmlFor="caja-nota">Nota (opcional)</label>
        <textarea
          id="caja-nota"
          rows={2}
          value={nota}
          maxLength={LIMITES_FINANZAS.notaMax}
          disabled={ocupado}
          onChange={(e) => {
            onEscribir();
            setNota(e.target.value);
          }}
        />
      </div>

      {enDuda ? (
        errorDeLectura ? (
          <ErrorConReintento
            mensaje="Se cortó la conexión y no sabemos si quedó guardado. Cuando vuelva, tocá Reintentar para ver qué figura."
            onReintentar={onReintentar}
          />
        ) : (
          <p className="fin-advertencia" role="status">
            Se cortó la conexión al guardar. Estamos mirando si quedó…
          </p>
        )
      ) : error ? (
        <p className="form-error" role="alert">
          {error}
        </p>
      ) : (
        aviso && <AvisoDelConteo aviso={aviso} conocido={conocido} efectivo={efectivo} />
      )}

      <div className="caja-botones">
        <button
          ref={botonGuardar}
          type="submit"
          className="btn"
          disabled={!puedeGuardar}
          aria-disabled={ocupado || undefined}
          title={tituloSinConexion(puedeGuardar)}
        >
          {guardando ? "Guardando…" : "Guardar"}
        </button>
        <button type="button" className="btn btn-quiet" disabled={guardando} onClick={onVolver}>
          Volver
        </button>
      </div>
      {!puedeGuardar && <p className="fin-nota">{tituloSinConexion(puedeGuardar)}</p>}
    </form>
  );
}

function AvisoDelConteo({ aviso, conocido, efectivo }: { aviso: Aviso; conocido: Conocido; efectivo: EfectivoLeido | null }) {
  if (aviso.tipo === "rechazo") {
    return (
      <p className="form-error" role="alert">
        {aviso.mensaje}
      </p>
    );
  }
  if (aviso.tipo === "no-figura") {
    const ultimo = efectivo?.ultimoConteo;
    return (
      <p className="fin-advertencia" role="alert">
        Se cortó la conexión al guardar.{" "}
        {ultimo
          ? `La última cuenta que figura es de ${cuandoFue(ultimo.fecha, efectivo.hoy)}, con ${formatearMonto(ultimo.contado)}. Si no es la que acabás de hacer, tocá Guardar otra vez.`
          : "Todavía no figura ninguna cuenta: tocá Guardar otra vez."}
      </p>
    );
  }
  return (
    <p className="fin-advertencia" role="alert">
      {conocido.ultimoId === null ? (
        "Mientras contabas entró o salió plata."
      ) : conocido.tieneQueHaber < 0 ? (
        "Mientras contabas cambió lo que tiene que haber."
      ) : (
        <>
          Mientras contabas cambió lo que tiene que haber: ahora son{" "}
          <strong className="fin-nowrap">{formatearMonto(conocido.tieneQueHaber)}</strong>.
        </>
      )}{" "}
      Fijate si lo que contaste sigue bien y tocá Guardar.
    </p>
  );
}
