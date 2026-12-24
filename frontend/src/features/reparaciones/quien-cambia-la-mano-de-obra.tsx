"use client";

import { useEffect, useId, useState } from "react";
import { usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { actualizarRol, listarRolesGestion, mensajeDeErrorDeRoles, type RolGestion } from "@/features/roles/api";
import { quedoEnDuda } from "@/lib/envio-unico";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { PERMISO_ARMAR_PRESUPUESTOS, PERMISO_MANO_DE_OBRA } from "./api";

/** El Administrador siempre puede: no se lista. Los que no arman presupuestos no tienen nada que cambiar. */
const armaPresupuestos = (rol: RolGestion) => !rol.esAdministrador && rol.permisos.includes(PERMISO_ARMAR_PRESUPUESTOS);
const laCambia = (rol: RolGestion) => rol.permisos.includes(PERMISO_MANO_DE_OBRA);

/**
 * "Quién puede cambiar la mano de obra": una casilla por rol que arma presupuestos. Cada una se guarda al tocarla con la API de
 * roles, sobre el rol recién leído, así no pisa otro permiso que se haya cambiado mientras tanto.
 */
export function QuienCambiaLaManoDeObra({ obtenerToken }: { obtenerToken: () => Promise<string> }) {
  const puedeGuardar = usePuedeGuardar();
  const idTitulo = useId();
  const [roles, setRoles] = useState<RolGestion[] | null>(null);
  /** La casilla que se está guardando y cómo se la dejó. */
  const [guardando, setGuardando] = useState<{ rolId: string; puede: boolean } | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [guardado, setGuardado] = useState<string | null>(null);
  useAlSalir(() => {
    setGuardado(null);
    setError(null);
  });

  useEffect(() => {
    const controller = new AbortController();
    obtenerToken()
      .then((t) => listarRolesGestion(t, controller.signal))
      .then((lista) => {
        if (!controller.signal.aborted) setRoles(lista);
      })
      .catch(() => {
        if (!controller.signal.aborted) setError("No se pudieron cargar los roles. Verificá la conexión e intentá de nuevo.");
      });
    return () => controller.abort();
  }, [obtenerToken]);

  async function cambiar(rolId: string, puede: boolean) {
    if (guardando) return;
    setGuardando({ rolId, puede });
    setError(null);
    setGuardado(null);
    try {
      const token = await obtenerToken();
      const actuales = await listarRolesGestion(token);
      setRoles(actuales);
      const rol = actuales.find((r) => r.id === rolId);
      if (!rol || !armaPresupuestos(rol)) {
        setError("Ese rol cambió mientras tanto. Actualizamos la lista.");
        return;
      }
      if (laCambia(rol) !== puede) {
        const otros = rol.permisos.filter((codigo) => codigo !== PERMISO_MANO_DE_OBRA);
        const nuevo = await actualizarRol(token, rol.id, {
          nombre: rol.nombre,
          descripcion: rol.descripcion,
          permisos: puede ? [...otros, PERMISO_MANO_DE_OBRA] : otros,
          version: rol.version,
        });
        setRoles(actuales.map((r) => (r.id === nuevo.id ? nuevo : r)));
      }
      setGuardado(`Listo: ${rol.nombre} ${puede ? "puede" : "no puede"} cambiar la mano de obra. Vale desde ahora.`);
    } catch (e) {
      setError(
        quedoEnDuda(e)
          ? "No sabemos si llegó a guardarse. Fijate si hay internet y tocá la casilla de nuevo."
          : mensajeDeErrorDeRoles(e),
      );
    } finally {
      setGuardando(null);
    }
  }

  const queArman = roles?.filter(armaPresupuestos) ?? [];

  return (
    <div role="group" aria-labelledby={idTitulo} style={{ marginTop: "1.5rem" }}>
      <h3 id={idTitulo} className="ficha-subtitulo">
        Quién puede cambiar la mano de obra
      </h3>
      <p className="client-meta">
        Los demás usan la mano de obra base. El Administrador siempre puede. Cada casilla se guarda al tocarla.
      </p>
      {roles === null && !error && (
        <p className="gate-message" role="status">
          Cargando…
        </p>
      )}
      {roles !== null && queArman.length === 0 && <p className="client-meta">Ningún otro rol arma presupuestos.</p>}
      {queArman.length > 0 && (
        <div className="opciones-equipo">
          {queArman.map((rol) => (
            <label key={rol.id} className="opcion">
              <input
                type="checkbox"
                checked={guardando?.rolId === rol.id ? guardando.puede : laCambia(rol)}
                disabled={guardando !== null || !puedeGuardar}
                onChange={(e) => void cambiar(rol.id, e.target.checked)}
              />
              {rol.nombre}
            </label>
          ))}
        </div>
      )}
      {guardado && (
        <p className="client-meta" role="status">
          {guardado}
        </p>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </div>
  );
}
