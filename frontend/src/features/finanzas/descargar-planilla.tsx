"use client";

import { useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { descargarMovimientosCsv, mensajeDeError } from "./api";

/** Baja el archivo con todos los movimientos de plata del período, para abrirlo como planilla. */
export function DescargarPlanilla({ desde, hasta }: { desde: string; hasta: string }) {
  const { user } = useAuth();
  const [descargando, setDescargando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function descargar() {
    if (!user || descargando) return;
    setDescargando(true);
    setError(null);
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
      setError(mensajeDeError(e, "No se pudo descargar la planilla. Intentá de nuevo."));
    } finally {
      setDescargando(false);
    }
  }

  return (
    <div className="plata-planilla">
      <p className="fin-nota">Todo lo que entró y salió en estas fechas, para abrir en Excel.</p>
      <button type="button" className="btn btn-quiet" disabled={descargando} onClick={() => void descargar()}>
        {descargando ? "Descargando…" : "Descargar planilla"}
      </button>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </div>
  );
}
