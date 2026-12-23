"use client";

import { useRef, useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { ApiError } from "@/lib/api/client";
import { AvisoImeiDuplicado } from "@/features/dispositivos/aviso-imei-duplicado";
import { CamposEquipo } from "@/features/dispositivos/campos-equipo";
import type { Cliente, Coincidencia, DatosCliente, EquipoNuevo, ValoresCliente } from "./api";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/** Opciones ante un teléfono duplicado en el alta: usar la ficha que ya existe o anularla y crear la nueva. */
export type OpcionesDuplicado = {
  /** "Usar esta ficha": lo que haga (abrirla, unirla con la cuenta web) lo decide quien usa el formulario. */
  usarFicha: (token: string, ficha: Coincidencia) => Promise<void>;
  /** Muestra "Anular esta ficha y crear la nueva" (permiso `clientes.anular`). */
  puedeAnular: boolean;
};

type Props = {
  titulo: string;
  etiqueta: string;
  etiquetaGuardar: string;
  inicial?: ValoresCliente;
  mensajeSinPermiso: string;
  /** Muestra la sección opcional para cargar el equipo que trae el cliente (solo en el alta). */
  conEquipo?: boolean;
  /** Solo en el alta: ante un teléfono duplicado ofrece usar la ficha existente o anularla, además de guardar igual. */
  duplicado?: OpcionesDuplicado;
  /** Texto de ayuda bajo el título. */
  ayuda?: string;
  guardar: (token: string, datos: DatosCliente) => Promise<Cliente>;
  onGuardado: (cliente: Cliente) => void;
  onCancelar: () => void;
};

type Aviso =
  | { kind: "error"; mensaje: string }
  | { kind: "duplicado"; coincidencias: Coincidencia[] }
  | { kind: "imei"; duenio: Coincidencia | null };

/** Arma el equipo solo si se completó algo más que la marca (que viene con "Apple" por defecto). */
function leerEquipo(texto: (campo: string) => string): EquipoNuevo | undefined {
  const equipo = {
    marca: texto("equipo_marca"),
    modelo: texto("equipo_modelo"),
    almacenamiento: texto("equipo_almacenamiento") || undefined,
    color: texto("equipo_color") || undefined,
    imeiSerie: texto("equipo_imeiSerie") || undefined,
  };
  const cargado = equipo.modelo || equipo.almacenamiento || equipo.color || equipo.imeiSerie;
  return cargado ? equipo : undefined;
}

function mensajeDeError(error: unknown, mensajeSinPermiso: string): string {
  if (error instanceof ApiError && error.status === 403) return mensajeSinPermiso;
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return error.message;
  return "No se pudo guardar el cliente. Verificá la conexión e intentá de nuevo.";
}

/**
 * Formulario de cliente para alta y edición. Si el teléfono ya existe muestra quién lo tiene y deja guardarlo igual;
 * en el alta además deja usar esa ficha o anularla y crear la nueva.
 */
export function ClienteForm({
  titulo,
  etiqueta,
  etiquetaGuardar,
  inicial,
  mensajeSinPermiso,
  conEquipo = false,
  duplicado,
  ayuda,
  guardar,
  onGuardado,
  onCancelar,
}: Props) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);
  const [enviando, setEnviando] = useState(false);
  const [aviso, setAviso] = useState<Aviso | null>(null);
  const [anulando, setAnulando] = useState<Coincidencia | null>(null);
  /** Error al usar o anular una de las fichas duplicadas: se muestra sin perder la lista de opciones. */
  const [errorOpcion, setErrorOpcion] = useState<string | null>(null);
  const formulario = useRef<HTMLFormElement>(null);

  async function enviar(permitirDuplicado: boolean, anularClienteId?: string) {
    if (!user || !formulario.current) return;
    const datos = new FormData(formulario.current);
    const texto = (campo: string) => String(datos.get(campo) ?? "").trim();

    setEnviando(true);
    setErrorOpcion(null);
    if (!anularClienteId) setAviso(null);
    try {
      const token = await user.getIdToken();
      const cliente = await guardar(token, {
        nombre: texto("nombre"),
        apellido: texto("apellido"),
        telefono: texto("telefono"),
        email: texto("email") || undefined,
        direccion: texto("direccion") || undefined,
        observaciones: texto("observaciones") || undefined,
        permitirDuplicado,
        ...(anularClienteId ? { anularClienteId } : {}),
        equipo: conEquipo ? leerEquipo(texto) : undefined,
      });
      setAnulando(null);
      onGuardado(cliente);
    } catch (error) {
      if (error instanceof ApiError && error.problem?.codigo === "imei_duplicado") {
        setAviso({ kind: "imei", duenio: (error.problem.cliente as Coincidencia | null) ?? null });
      } else if (error instanceof ApiError && error.problem?.codigo === "telefono_duplicado") {
        setAviso({ kind: "duplicado", coincidencias: (error.problem.coincidencias as Coincidencia[]) ?? [] });
      } else if (anularClienteId) {
        setErrorOpcion(mensajeDeError(error, "Tu rol no permite anular fichas."));
      } else {
        setAviso({ kind: "error", mensaje: mensajeDeError(error, mensajeSinPermiso) });
      }
      setAnulando(null);
      // Si salió bien, el formulario se cierra o se va a la ficha: el botón queda apagado hasta entonces.
      setEnviando(false);
    }
  }

  async function usarFicha(ficha: Coincidencia) {
    if (!user || !duplicado) return;
    setEnviando(true);
    setErrorOpcion(null);
    try {
      const token = await user.getIdToken();
      await duplicado.usarFicha(token, ficha);
    } catch (error) {
      setErrorOpcion(mensajeDeError(error, "Tu rol no permite unir la cuenta con una ficha."));
      setEnviando(false);
    }
  }

  function onSubmit(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    void enviar(false);
  }

  const opcionesDeAlta = aviso?.kind === "duplicado" && duplicado ? duplicado : null;

  return (
    <form ref={formulario} className="client-form" onSubmit={onSubmit} aria-label={etiqueta}>
      <h2 className="client-form-title">{titulo}</h2>
      {ayuda && <p className="usuarios-ayuda">{ayuda}</p>}

      <div className="form-grid">
        <div className="field">
          <label htmlFor="cliente-nombre">Nombre</label>
          <input id="cliente-nombre" name="nombre" autoComplete="given-name" required maxLength={100} defaultValue={inicial?.nombre ?? ""} />
        </div>
        <div className="field">
          <label htmlFor="cliente-apellido">Apellido</label>
          <input id="cliente-apellido" name="apellido" autoComplete="family-name" required maxLength={100} defaultValue={inicial?.apellido ?? ""} />
        </div>
        <div className="field">
          <label htmlFor="cliente-telefono">Teléfono</label>
          <input id="cliente-telefono" name="telefono" type="tel" inputMode="tel" autoComplete="tel" required maxLength={50} defaultValue={inicial?.telefono ?? ""} />
        </div>
        <div className="field">
          <label htmlFor="cliente-email">Email (opcional)</label>
          <input id="cliente-email" name="email" type="email" autoComplete="email" maxLength={254} defaultValue={inicial?.email ?? ""} />
        </div>
        <div className="field field-wide">
          <label htmlFor="cliente-direccion">Dirección (opcional)</label>
          <input id="cliente-direccion" name="direccion" autoComplete="street-address" maxLength={200} defaultValue={inicial?.direccion ?? ""} />
        </div>
        <div className="field field-wide">
          <label htmlFor="cliente-observaciones">Observaciones (opcional)</label>
          <textarea id="cliente-observaciones" name="observaciones" rows={3} maxLength={1000} defaultValue={inicial?.observaciones ?? ""} />
        </div>
      </div>

      {conEquipo && (
        <fieldset className="equipo-fieldset">
          <legend>Equipo que trae (opcional)</legend>
          <p className="fieldset-hint">Si lo completás, se guarda junto con el cliente. Podés agregar más equipos después desde su ficha.</p>
          <CamposEquipo prefijo="alta-equipo" nombre="equipo_" />
        </fieldset>
      )}

      {aviso?.kind === "imei" && <AvisoImeiDuplicado duenio={aviso.duenio} />}

      {aviso?.kind === "error" && (
        <p className="form-error" role="alert">
          {aviso.mensaje}
        </p>
      )}

      {aviso?.kind === "duplicado" && opcionesDeAlta && (
        <div className="dup-warning" role="alert">
          <p>
            Ya hay {aviso.coincidencias.length === 1 ? "un cliente" : "clientes"} con ese teléfono:
          </p>
          <ul className="dup-opciones">
            {aviso.coincidencias.map((c) => (
              <li key={c.id}>
                {c.apellido}, {c.nombre} <span className="client-meta">{c.telefono}</span>
                <div className="form-actions">
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={enviando || !puedeGuardar}
                    title={sinConexion}
                    onClick={() => void usarFicha(c)}
                  >
                    Usar esta ficha
                  </button>
                  {opcionesDeAlta.puedeAnular && (
                    <button type="button" className="btn btn-quiet" disabled={enviando} onClick={() => setAnulando(c)}>
                      Anular esta ficha y crear la nueva
                    </button>
                  )}
                </div>
              </li>
            ))}
          </ul>
          {errorOpcion && <p className="form-error">{errorOpcion}</p>}
        </div>
      )}

      {anulando && opcionesDeAlta?.puedeAnular && (
        <DialogoConfirmacion
          titulo="Anular esta ficha y crear la nueva"
          textoConfirmar="Sí, anular y crear"
          ocupado={enviando}
          textoOcupado="Guardando…"
          onConfirmar={() => void enviar(false, anulando.id)}
          onVolver={() => setAnulando(null)}
        >
          <p>
            La ficha de {anulando.apellido}, {anulando.nombre} se va a anular. Sus equipos, reparaciones y código de
            seguimiento pasan a la ficha nueva.
          </p>
        </DialogoConfirmacion>
      )}

      {aviso?.kind === "duplicado" && !opcionesDeAlta && (
        <div className="dup-warning" role="alert">
          <p>
            Ya hay {aviso.coincidencias.length === 1 ? "un cliente" : "clientes"} con ese teléfono:
          </p>
          <ul>
            {aviso.coincidencias.map((c) => (
              <li key={c.id}>
                {c.apellido}, {c.nombre} <span className="client-meta">{c.telefono}</span>
              </li>
            ))}
          </ul>
          <p>Si es otra persona que comparte el número, podés guardarlo igual.</p>
        </div>
      )}

      <div className="form-actions">
        {aviso?.kind === "duplicado" && (
          <button type="button" className="btn" disabled={enviando || !puedeGuardar} title={sinConexion} onClick={() => void enviar(true)}>
            {opcionesDeAlta ? "Es otra persona: guardar igual" : "Guardar igual"}
          </button>
        )}
        {aviso?.kind !== "duplicado" && (
          <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={sinConexion}>
            {enviando ? "Guardando…" : etiquetaGuardar}
          </button>
        )}
        <button type="button" className="btn btn-quiet" onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}
