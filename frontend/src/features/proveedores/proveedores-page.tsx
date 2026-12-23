"use client";

import { useEffect, useState, type FormEvent } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { Pagina } from "@/features/clientes/api";
import { ApiError } from "@/lib/api/client";
import { useAlSalir } from "@/lib/pantalla-conservada";
import {
  LIMITES_PROVEEDOR,
  actualizarProveedor,
  darDeAltaProveedor,
  darDeBajaProveedor,
  limpiarNombreDeProveedor,
  listarProveedores,
  reactivarProveedor,
  type DatosProveedor,
  type ProveedorCompleto,
} from "./api";
import { Marca } from "@/components/marca";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Consulta = { buscar: string; incluirInactivos: boolean; page: number };

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<ProveedorCompleto> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

function mensajeDeError(error: unknown, sinPermiso: string, porDefecto: string): string {
  if (error instanceof ApiError && error.status === 403) return sinPermiso;
  if (error instanceof ApiError && error.problem?.codigo === "proveedor_existente") {
    return "Ya hay un proveedor con ese nombre. Buscalo en la lista (puede estar dado de baja).";
  }
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return error.message;
  return porDefecto;
}

/** Proveedores del local: búsqueda, dados de baja a pedido, alta, edición en el lugar y baja lógica. */
export function ProveedoresPage() {
  const { user } = useAuth();
  const me = useMe();
  const puedeGestionar = me.kind === "listo" && me.me.permisos.includes("compras.gestionar");
  const puedeGuardar = usePuedeGuardar();

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState<Consulta>({ buscar: "", incluirInactivos: false, page: 1 });
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [creando, setCreando] = useState(false);
  const [editandoId, setEditandoId] = useState<string | null>(null);
  const [ocupadoId, setOcupadoId] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));
  const [error, setError] = useState<string | null>(null);

  const clave = `${consulta.buscar}|${consulta.incluirInactivos}|${consulta.page}|${recarga}`;
  const actualizando = resultado?.clave !== clave;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => listarProveedores(t, consulta, controller.signal))
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((e: unknown) => {
        if (controller.signal.aborted) return;
        const sinPermiso = e instanceof ApiError && e.status === 403;
        // Al volver a la pantalla se lee de nuevo: si falla, queda la lista, con el proveedor que se estaba editando.
        setResultado((previo) =>
          !sinPermiso && previo?.kind === "listo" && previo.clave === clave ? previo : { clave, kind: sinPermiso ? "sinPermiso" : "error" },
        );
      });
    return () => controller.abort();
  }, [user, consulta, clave]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta((c) => ({ ...c, buscar: texto, page: 1 }));
  }

  function limpiar() {
    setTexto("");
    setConsulta((c) => ({ ...c, buscar: "", page: 1 }));
  }

  function avisar(texto: string) {
    setError(null);
    setMensaje(texto);
    setRecarga((n) => n + 1);
  }

  async function cambiarActividad(proveedor: ProveedorCompleto) {
    if (!user) return;
    setMensaje(null);
    setError(null);
    setOcupadoId(proveedor.id);
    try {
      const token = await user.getIdToken();
      if (proveedor.activo) {
        await darDeBajaProveedor(token, proveedor.id);
        avisar(`${proveedor.nombre} quedó dado de baja.`);
      } else {
        await reactivarProveedor(token, proveedor.id);
        avisar(`${proveedor.nombre} volvió a estar dado de alta.`);
      }
    } catch (e) {
      setError(mensajeDeError(e, "Tu rol no permite dar de baja proveedores.", "No se pudo cambiar el proveedor. Intentá de nuevo."));
      setRecarga((n) => n + 1);
    } finally {
      setOcupadoId(null);
    }
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const filtrando = consulta.buscar !== "";

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/proveedores" />

      <div className="section-head">
        <h1 className="page-title">Proveedores</h1>
        {puedeGestionar && !creando && (
          <button
            type="button"
            className="btn"
            onClick={() => {
              setMensaje(null);
              setCreando(true);
            }}
          >
            Nuevo proveedor
          </button>
        )}
      </div>

      {creando && (
        <ProveedorForm
          titulo="Nuevo proveedor"
          etiquetaGuardar="Guardar proveedor"
          guardar={(t, datos) => darDeAltaProveedor(t, datos)}
          onGuardado={(p) => {
            setCreando(false);
            avisar(`Proveedor agregado: ${p.nombre}.`);
          }}
          onCancelar={() => setCreando(false)}
        />
      )}

      {mensaje && (
        <p className="identity" data-state="ok" role="status">
          {mensaje}
        </p>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda-proveedores" className="sr-only">
            Buscar proveedores
          </label>
          <input
            id="busqueda-proveedores"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Nombre del proveedor"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.buscar && (
            <button type="button" className="btn btn-quiet" onClick={limpiar}>
              Quitar filtro
            </button>
          )}
        </form>

        <div className="chips">
          <label className="chip">
            <input
              type="checkbox"
              checked={consulta.incluirInactivos}
              onChange={(e) => setConsulta((c) => ({ ...c, incluirInactivos: e.target.checked, page: 1 }))}
            />
            <span>Mostrar dados de baja</span>
          </label>
        </div>
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los proveedores.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!resultado && (
        <p className="gate-message" role="status">
          Cargando proveedores…
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? filtrando
                ? "Ningún proveedor coincide con la búsqueda."
                : "Todavía no hay proveedores cargados."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "proveedor" : "proveedores"}`}
          </p>

          <ul className="client-list" aria-busy={actualizando}>
            {pagina.items.map((p) =>
              editandoId === p.id ? (
                <li key={p.id}>
                  <ProveedorForm
                    titulo={`Editar ${p.nombre}`}
                    etiquetaGuardar="Guardar cambios"
                    inicial={p}
                    guardar={(t, datos) => actualizarProveedor(t, p.id, datos)}
                    onGuardado={(actualizado) => {
                      setEditandoId(null);
                      avisar(`Cambios guardados: ${actualizado.nombre}.`);
                    }}
                    onCancelar={() => setEditandoId(null)}
                  />
                </li>
              ) : (
                <li key={p.id} className="client-row" aria-label={p.nombre}>
                  <span className="client-name">
                    {p.nombre}{" "}
                    <span className="estado-chip" data-estado={p.activo ? "activo" : "inactivo"}>
                      {p.activo ? "Activo" : "Dado de baja"}
                    </span>
                  </span>
                  <span className="client-phone">{p.telefono ?? "—"}</span>
                  {p.nota && <span className="client-meta texto-largo">{p.nota}</span>}
                  {puedeGestionar && (
                    <span className="client-meta form-actions">
                      <button
                        type="button"
                        className="btn btn-quiet btn-small"
                        aria-label={`Editar ${p.nombre}`}
                        disabled={ocupadoId !== null}
                        onClick={() => {
                          setMensaje(null);
                          setError(null);
                          setEditandoId(p.id);
                        }}
                      >
                        Editar
                      </button>
                      <button
                        type="button"
                        className="btn btn-quiet btn-small"
                        aria-label={`${p.activo ? "Dar de baja" : "Volver a dar de alta"} a ${p.nombre}`}
                        disabled={ocupadoId !== null || !puedeGuardar}
                        title={tituloSinConexion(puedeGuardar)}
                        onClick={() => void cambiarActividad(p)}
                      >
                        {ocupadoId === p.id ? "Guardando…" : p.activo ? "Dar de baja" : "Volver a dar de alta"}
                      </button>
                    </span>
                  )}
                </li>
              ),
            )}
          </ul>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de proveedores">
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

/** Alta o edición de un proveedor: nombre obligatorio, teléfono y nota opcionales. */
function ProveedorForm({
  titulo,
  etiquetaGuardar,
  inicial,
  guardar,
  onGuardado,
  onCancelar,
}: {
  titulo: string;
  etiquetaGuardar: string;
  inicial?: ProveedorCompleto;
  guardar: (token: string, datos: DatosProveedor) => Promise<ProveedorCompleto>;
  onGuardado: (proveedor: ProveedorCompleto) => void;
  onCancelar: () => void;
}) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const editando = inicial !== undefined;
  const prefijo = editando ? `proveedor-${inicial.id}` : "proveedor-nuevo";
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function onSubmit(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const datos = new FormData(evento.currentTarget);
    const texto = (campo: string) => String(datos.get(campo) ?? "").trim();
    const nombre = limpiarNombreDeProveedor(texto("nombre"));
    if (!nombre) return setError("Escribí el nombre del proveedor.");

    setEnviando(true);
    setError(null);
    try {
      const proveedor = await guardar(await user.getIdToken(), {
        nombre,
        telefono: texto("telefono") || undefined,
        nota: texto("nota") || undefined,
      });
      onGuardado(proveedor);
    } catch (e) {
      setError(
        mensajeDeError(
          e,
          editando ? "Tu rol no permite editar proveedores." : "Tu rol no permite agregar proveedores.",
          "No se pudo guardar el proveedor. Verificá la conexión e intentá de nuevo.",
        ),
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" onSubmit={(e) => void onSubmit(e)} aria-label={titulo}>
      <h2 className="client-form-title">{titulo}</h2>
      <div className="form-grid">
        <div className="field">
          <label htmlFor={`${prefijo}-nombre`}>Nombre</label>
          <input
            id={`${prefijo}-nombre`}
            name="nombre"
            required
            maxLength={LIMITES_PROVEEDOR.nombreMax}
            defaultValue={inicial?.nombre}
            placeholder="Ej.: Repuestos Rosario"
          />
        </div>
        <div className="field">
          <label htmlFor={`${prefijo}-telefono`}>Teléfono (opcional)</label>
          <input
            id={`${prefijo}-telefono`}
            name="telefono"
            type="tel"
            inputMode="tel"
            maxLength={LIMITES_PROVEEDOR.telefonoMax}
            defaultValue={inicial?.telefono ?? ""}
          />
        </div>
        <div className="field field-wide">
          <label htmlFor={`${prefijo}-nota`}>Nota (opcional)</label>
          <textarea
            id={`${prefijo}-nota`}
            name="nota"
            rows={2}
            maxLength={LIMITES_PROVEEDOR.notaMax}
            defaultValue={inicial?.nota ?? ""}
            placeholder="Ej.: entrega los martes, pide seña"
          />
        </div>
      </div>

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando ? "Guardando…" : etiquetaGuardar}
        </button>
        <button type="button" className="btn btn-quiet" onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}
