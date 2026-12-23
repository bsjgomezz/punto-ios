"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { nombreDePermiso } from "@/features/auth/permisos";
import {
  actualizarRol,
  crearRol,
  esConflictoDeRol,
  MENSAJE_ROL_MODIFICADO,
  mensajeDeErrorDeRoles,
  type GrupoPermisos,
  type RolGestion,
} from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Props = {
  /** null = rol nuevo. */
  rol: RolGestion | null;
  grupos: GrupoPermisos[];
  /** Quien edita tiene ese permiso: no puede dar uno que no tiene. */
  loTengo: (codigo: string) => boolean;
  onCambios: (hayCambios: boolean) => void;
  onGuardado: (rol: RolGestion) => void;
  onDescartar: () => void;
  onConflicto: () => void;
};

function mismosPermisos(a: string[], b: string[]): boolean {
  return a.length === b.length && a.every((codigo) => b.includes(codigo));
}

/** Editor del rol: datos basicos y casillas agrupadas por seccion del catalogo. */
export function EditorRol({ rol, grupos, loTengo, onCambios, onGuardado, onDescartar, onConflicto }: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const codigosDelCatalogo = useMemo(
    () => grupos.flatMap((grupo) => grupo.permisos.map((permiso) => permiso.codigo)),
    [grupos],
  );
  const permisosIniciales = rol?.esAdministrador ? codigosDelCatalogo : (rol?.permisos ?? []);

  // La versión con la que se abrió: al volver a la pantalla la lista se lee de nuevo, y guardar con la nueva pisaría sin aviso
  // lo que cambió otra persona.
  const [version] = useState(rol?.version);
  const [nombre, setNombre] = useState(rol?.nombre ?? "");
  const [descripcion, setDescripcion] = useState(rol?.descripcion ?? "");
  const [seleccionados, setSeleccionados] = useState<string[]>(permisosIniciales);
  const [error, setError] = useState<string | null>(null);
  const [conflicto, setConflicto] = useState(false);
  const [guardando, setGuardando] = useState(false);

  const hayCambios =
    nombre.trim() !== (rol?.nombre ?? "") ||
    descripcion.trim() !== (rol?.descripcion ?? "") ||
    !mismosPermisos(seleccionados, permisosIniciales);

  useEffect(() => {
    onCambios(hayCambios);
  }, [hayCambios, onCambios]);

  useEffect(
    () => () => {
      onCambios(false);
    },
    [onCambios],
  );

  useEffect(() => {
    if (!hayCambios) return;
    function antesDeSalir(event: BeforeUnloadEvent) {
      event.preventDefault();
      event.returnValue = "";
    }
    window.addEventListener("beforeunload", antesDeSalir);
    return () => window.removeEventListener("beforeunload", antesDeSalir);
  }, [hayCambios]);

  /** El servidor rechaza agregar un permiso que no se tiene; sacarlo, o dejar el que el rol ya tenía, sí se puede. */
  const puedeTildar = (codigo: string) =>
    loTengo(codigo) || permisosIniciales.includes(codigo) || seleccionados.includes(codigo);

  function marcarGrupo(grupo: GrupoPermisos, marcar: boolean) {
    if (rol?.esAdministrador) return;
    const codigos = grupo.permisos.map((permiso) => permiso.codigo).filter((codigo) => !marcar || puedeTildar(codigo));
    setSeleccionados((actuales) =>
      marcar
        ? Array.from(new Set([...actuales, ...codigos]))
        : actuales.filter((codigo) => !codigos.includes(codigo)),
    );
  }

  function alternarPermiso(codigo: string) {
    if (rol?.esAdministrador) return;
    setSeleccionados((actuales) =>
      actuales.includes(codigo) ? actuales.filter((c) => c !== codigo) : [...actuales, codigo],
    );
  }

  async function guardar(evento: FormEvent) {
    evento.preventDefault();
    if (!user || guardando) return;
    setError(null);
    setConflicto(false);
    setGuardando(true);
    try {
      const token = await user.getIdToken();
      const permisos = rol?.esAdministrador ? codigosDelCatalogo : seleccionados;
      const datos = { nombre: nombre.trim(), descripcion: descripcion.trim(), permisos };
      const guardado = rol
        ? await actualizarRol(token, rol.id, { ...datos, version: version ?? rol.version })
        : await crearRol(token, datos);
      onGuardado(guardado);
    } catch (fallo: unknown) {
      if (esConflictoDeRol(fallo)) {
        setConflicto(true);
      } else {
        setError(mensajeDeErrorDeRoles(fallo));
      }
    } finally {
      setGuardando(false);
    }
  }

  return (
    <form className="client-form rol-editor" onSubmit={(evento) => void guardar(evento)}>
      <h2 className="client-form-title">{rol ? `Editar rol: ${rol.nombre}` : "Crear rol"}</h2>
      {rol?.esDeSistema && !rol.esAdministrador && (
        <p className="usuarios-ayuda">Este rol es del sistema: podés renombrarlo y cambiar sus permisos.</p>
      )}

      <div className="form-grid">
        <div className="field">
          <label htmlFor="rol-nombre">Nombre</label>
          <input
            id="rol-nombre"
            value={nombre}
            onChange={(evento) => setNombre(evento.target.value)}
            disabled={!!rol?.esAdministrador}
            maxLength={50}
            autoComplete="off"
          />
        </div>
        <div className="field field-wide">
          <label htmlFor="rol-descripcion">Descripción</label>
          <textarea
            id="rol-descripcion"
            value={descripcion}
            onChange={(evento) => setDescripcion(evento.target.value)}
            maxLength={200}
            rows={2}
          />
        </div>
      </div>

      {rol?.esAdministrador && (
        <p className="dup-warning" role="note">
          El rol Administrador siempre tiene todos los permisos.
        </p>
      )}

      <div className="rol-grupos">
        {grupos.map((grupo) => (
          <fieldset key={grupo.nombre} className="rol-grupo">
            <legend>{grupo.nombre}</legend>
            <div className="rol-grupo-acciones">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={!!rol?.esAdministrador}
                onClick={() => marcarGrupo(grupo, true)}
              >
                Marcar todos
              </button>
              <button
                type="button"
                className="btn btn-quiet"
                disabled={!!rol?.esAdministrador}
                onClick={() => marcarGrupo(grupo, false)}
              >
                Ninguno
              </button>
            </div>
            <div className="rol-permisos">
              {grupo.permisos.map((permiso) => {
                // Uno que la pantalla todavía no conoce: su nombre es lo que dice el servidor, que no se repite abajo.
                const sinNombre = nombreDePermiso(permiso.codigo) === permiso.codigo;
                const ajeno = !rol?.esAdministrador && !puedeTildar(permiso.codigo);
                const idAyuda = `permiso-${permiso.codigo}-ayuda`;
                return (
                  <div className="rol-permiso" key={permiso.codigo}>
                    <label htmlFor={`permiso-${permiso.codigo}`}>
                      <input
                        id={`permiso-${permiso.codigo}`}
                        type="checkbox"
                        checked={rol?.esAdministrador ? true : seleccionados.includes(permiso.codigo)}
                        disabled={!!rol?.esAdministrador || ajeno}
                        aria-describedby={ajeno ? idAyuda : undefined}
                        onChange={() => alternarPermiso(permiso.codigo)}
                      />
                      <span>{nombreDePermiso(permiso.codigo, permiso.descripcion)}</span>
                    </label>
                    {!sinNombre && <p className="permiso-descripcion">{permiso.descripcion}</p>}
                    {ajeno && (
                      <p id={idAyuda} className="permiso-descripcion">
                        No lo tenés vos: lo puede dar un Administrador.
                      </p>
                    )}
                  </div>
                );
              })}
            </div>
          </fieldset>
        ))}
      </div>

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {conflicto && (
        <div className="dup-warning" role="alert">
          <p>{MENSAJE_ROL_MODIFICADO}</p>
          <button type="button" className="btn" onClick={onConflicto}>
            Recargar
          </button>
        </div>
      )}

      <div className="form-actions">
        <button type="submit" className="btn" disabled={guardando || conflicto || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {guardando ? "Guardando…" : "Guardar cambios"}
        </button>
        <button type="button" className="btn btn-quiet" onClick={onDescartar} disabled={guardando}>
          Descartar
        </button>
      </div>
    </form>
  );
}
