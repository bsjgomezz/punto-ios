"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { useAlSalir } from "@/lib/pantalla-conservada";
import {
  LIMITES_PERFIL,
  MENSAJES_DE_CAMPO,
  errorDeGuardado,
  guardarPerfil,
  obtenerProvincias,
  type CampoPerfil,
  type PerfilDto,
  type Provincia,
} from "./api";

type Formulario = Record<CampoPerfil, string>;

function formularioDe(perfil: PerfilDto): Formulario {
  return {
    nombre: perfil.nombre ?? "",
    apellido: perfil.apellido ?? "",
    telefono: perfil.telefono ?? "",
    localidad: perfil.localidad ?? "",
    provincia: perfil.provincia ?? "",
  };
}

const CAMPOS: CampoPerfil[] = ["nombre", "apellido", "telefono", "localidad", "provincia"];

function hayCambios(formulario: Formulario, perfil: PerfilDto): boolean {
  const original = formularioDe(perfil);
  return CAMPOS.some((campo) => formulario[campo].trim() !== original[campo].trim());
}

type Errores = Partial<Record<CampoPerfil, string>>;

function validar(formulario: Formulario): Errores {
  const errores: Errores = {};
  if (!formulario.nombre.trim()) errores.nombre = MENSAJES_DE_CAMPO.nombre;
  if (!formulario.apellido.trim()) errores.apellido = MENSAJES_DE_CAMPO.apellido;
  return errores;
}

function Obligatorio() {
  return (
    <span className="cuenta-obligatorio" aria-hidden="true">
      {" *"}
    </span>
  );
}

export function PestanaDatos({
  perfil,
  obtenerToken,
  onPerfil,
}: {
  perfil: PerfilDto;
  obtenerToken: () => Promise<string>;
  onPerfil: (perfil: PerfilDto) => void;
}) {
  const [formulario, setFormulario] = useState<Formulario>(() => formularioDe(perfil));
  const [errores, setErrores] = useState<Errores>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [guardado, setGuardado] = useState(false);
  const [provincias, setProvincias] = useState<Provincia[] | null>(null);
  useAlSalir(() => setGuardado(false));
  const campos = useRef<Partial<Record<CampoPerfil, HTMLInputElement | HTMLSelectElement | null>>>({});

  useEffect(() => {
    const control = new AbortController();
    obtenerToken()
      .then((token) => obtenerProvincias(token, control.signal))
      .then(
        (lista) => {
          if (!control.signal.aborted) setProvincias(lista);
        },
        // Sin la lista igual se puede guardar: queda la provincia actual como única opción.
        () => undefined,
      );
    return () => control.abort();
  }, [obtenerToken]);

  const opciones: Provincia[] =
    provincias ??
    (perfil.provincia ? [{ codigo: perfil.provincia, nombre: perfil.provinciaNombre ?? perfil.provincia }] : []);

  const cambiado = hayCambios(formulario, perfil);

  function cambiar(campo: CampoPerfil, valor: string) {
    setFormulario((previo) => ({ ...previo, [campo]: valor }));
    setGuardado(false);
    if (errores[campo]) setErrores((previos) => ({ ...previos, [campo]: undefined }));
  }

  function enfocarPrimerError(lista: Errores) {
    const campo = CAMPOS.find((c) => lista[c]);
    if (campo) campos.current[campo]?.focus();
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (guardando || !cambiado) return;
    const previos = validar(formulario);
    setErrorGeneral(null);
    setGuardado(false);
    if (Object.keys(previos).length > 0) {
      setErrores(previos);
      enfocarPrimerError(previos);
      return;
    }
    setErrores({});
    setGuardando(true);
    try {
      const nuevo = await guardarPerfil(await obtenerToken(), {
        nombre: formulario.nombre.trim(),
        apellido: formulario.apellido.trim(),
        telefono: formulario.telefono.trim() || null,
        localidad: formulario.localidad.trim() || null,
        provincia: formulario.provincia || null,
      });
      onPerfil(nuevo);
      setFormulario(formularioDe(nuevo));
      setGuardado(true);
    } catch (error) {
      const { campo, mensaje } = errorDeGuardado(error);
      if (campo) {
        const lista = { [campo]: mensaje };
        setErrores(lista);
        enfocarPrimerError(lista);
      } else {
        setErrorGeneral(mensaje);
      }
    } finally {
      setGuardando(false);
    }
  }

  function atributosDeError(campo: CampoPerfil) {
    return errores[campo]
      ? { "aria-invalid": true as const, "aria-describedby": `cuenta-${campo}-error` }
      : {};
  }

  function errorDe(campo: CampoPerfil) {
    const mensaje = errores[campo];
    return mensaje ? (
      <p id={`cuenta-${campo}-error`} className="form-error">
        {mensaje}
      </p>
    ) : null;
  }

  return (
    <form className="cuenta-form" onSubmit={enviar} noValidate>
      <div className="cuenta-form-grilla">
        <div className="field">
          <label htmlFor="cuenta-nombre">
            Nombre
            <Obligatorio />
          </label>
          <input
            id="cuenta-nombre"
            ref={(el) => {
              campos.current.nombre = el;
            }}
            autoComplete="given-name"
            required
            maxLength={LIMITES_PERFIL.nombre}
            value={formulario.nombre}
            onChange={(e) => cambiar("nombre", e.target.value)}
            {...atributosDeError("nombre")}
          />
          {errorDe("nombre")}
        </div>
        <div className="field">
          <label htmlFor="cuenta-apellido">
            Apellido
            <Obligatorio />
          </label>
          <input
            id="cuenta-apellido"
            ref={(el) => {
              campos.current.apellido = el;
            }}
            autoComplete="family-name"
            required
            maxLength={LIMITES_PERFIL.apellido}
            value={formulario.apellido}
            onChange={(e) => cambiar("apellido", e.target.value)}
            {...atributosDeError("apellido")}
          />
          {errorDe("apellido")}
        </div>
        <div className="field">
          <label htmlFor="cuenta-telefono">Teléfono (WhatsApp)</label>
          <input
            id="cuenta-telefono"
            ref={(el) => {
              campos.current.telefono = el;
            }}
            type="tel"
            inputMode="tel"
            autoComplete="tel"
            maxLength={LIMITES_PERFIL.telefono}
            value={formulario.telefono}
            onChange={(e) => cambiar("telefono", e.target.value)}
            {...atributosDeError("telefono")}
          />
          {errorDe("telefono")}
        </div>
        <div className="field">
          <label htmlFor="cuenta-localidad">Localidad</label>
          <input
            id="cuenta-localidad"
            ref={(el) => {
              campos.current.localidad = el;
            }}
            autoComplete="address-level2"
            maxLength={LIMITES_PERFIL.localidad}
            value={formulario.localidad}
            onChange={(e) => cambiar("localidad", e.target.value)}
            {...atributosDeError("localidad")}
          />
          {errorDe("localidad")}
        </div>
        <div className="field">
          <label htmlFor="cuenta-provincia">Provincia</label>
          <select
            id="cuenta-provincia"
            ref={(el) => {
              campos.current.provincia = el;
            }}
            value={formulario.provincia}
            onChange={(e) => cambiar("provincia", e.target.value)}
            {...atributosDeError("provincia")}
          >
            <option value="">Elegí tu provincia</option>
            {opciones.map((provincia) => (
              <option key={provincia.codigo} value={provincia.codigo}>
                {provincia.nombre}
              </option>
            ))}
          </select>
          {errorDe("provincia")}
        </div>
        <div className="field">
          <label htmlFor="cuenta-email">Email</label>
          <input
            id="cuenta-email"
            type="email"
            readOnly
            value={perfil.email}
            aria-describedby="cuenta-email-nota"
            className="cuenta-solo-lectura"
          />
          <p id="cuenta-email-nota" className="cuenta-nota">
            Lo cambiás desde tu cuenta de Google o de ingreso
          </p>
        </div>
      </div>

      {errorGeneral ? (
        <p className="form-error" role="alert">
          {errorGeneral}
        </p>
      ) : null}
      {guardado ? (
        <p className="identity cuenta-guardado" data-state="ok" role="status">
          Guardamos tus datos.
        </p>
      ) : null}

      <div className="form-actions">
        <button type="submit" className="btn" disabled={guardando || !cambiado}>
          {guardando ? "Guardando…" : "Guardar cambios"}
        </button>
      </div>
    </form>
  );
}
