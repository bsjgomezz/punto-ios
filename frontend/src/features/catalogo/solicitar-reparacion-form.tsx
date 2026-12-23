"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { ApiError, apiPostPublico, rechazoDelEnvio, type ProblemDetails } from "@/lib/api/client";
import { useEmpezarDeNuevo } from "@/lib/pantalla-conservada";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { BotonWhatsApp } from "./boton-whatsapp";

type Campo = "nombre" | "apellido" | "telefono" | "modelo" | "problema";
type Datos = { nombre: string; apellido: string; telefono: string; marca: string; modelo: string; problema: string; sitioWeb: string };
type Errores = Partial<Record<Campo, string>>;

const RUTA_PEDIDO = "/api/v1/publico/solicitudes-reparacion";
const LIMITE_PROBLEMA = 1000;

const CAMPOS_DEL_BACKEND: Record<string, Campo> = {
  nombre: "nombre",
  apellido: "apellido",
  telefono: "telefono",
  modelo: "modelo",
  problema: "problema",
};

const CODIGOS_DE_CAMPO: Record<string, Campo> = {
  nombre_invalido: "nombre",
  apellido_invalido: "apellido",
  telefono_invalido: "telefono",
  modelo_invalido: "modelo",
  problema_invalido: "problema",
};

function textoDelProblem(problem?: ProblemDetails): string | null {
  for (const valor of [problem?.detail, problem?.title]) {
    if (typeof valor === "string" && valor.trim()) return valor;
  }
  return null;
}

function erroresDelBackend(problem?: ProblemDetails): Errores {
  const resultado: Errores = {};
  if (!problem) return resultado;

  const texto = textoDelProblem(problem);
  const codigo = typeof problem.codigo === "string" ? problem.codigo : "";
  const campo = CODIGOS_DE_CAMPO[codigo];
  if (campo && texto) resultado[campo] = texto;

  const errores = problem.errors;
  if (errores && typeof errores === "object" && !Array.isArray(errores)) {
    for (const [clave, valor] of Object.entries(errores)) {
      const destino = CAMPOS_DEL_BACKEND[clave.toLowerCase()];
      if (!destino) continue;
      const mensaje = Array.isArray(valor)
        ? valor.filter((parte) => typeof parte === "string").join(" ")
        : typeof valor === "string"
          ? valor
          : null;
      if (mensaje) resultado[destino] = mensaje;
    }
  }
  return resultado;
}

function mensajeDeLimite(problem?: ProblemDetails): string {
  const texto = textoDelProblem(problem);
  if (texto) return texto;
  const segundos = problem?.reintentarEnSegundos;
  if (typeof segundos === "number" && Number.isFinite(segundos) && segundos > 0) {
    if (segundos < 60) return `Hiciste demasiados pedidos. Probá de nuevo en ${segundos} ${segundos === 1 ? "segundo" : "segundos"}.`;
    const minutos = Math.ceil(segundos / 60);
    return `Hiciste demasiados pedidos. Probá de nuevo en ${minutos} ${minutos === 1 ? "minuto" : "minutos"}.`;
  }
  return "Hiciste demasiados pedidos. Esperá un momento y volvé a intentar.";
}

function validar(datos: Datos): Errores {
  const errores: Errores = {};
  if (datos.nombre.trim().length < 1 || datos.nombre.trim().length > 60) {
    errores.nombre = "Escribí tu nombre (hasta 60 caracteres).";
  }
  if (datos.apellido.trim().length < 1 || datos.apellido.trim().length > 60) {
    errores.apellido = "Escribí tu apellido (hasta 60 caracteres).";
  }
  const digitos = datos.telefono.replace(/\D/g, "");
  if (digitos.length < 8 || digitos.length > 15) {
    errores.telefono = "Escribí un teléfono de WhatsApp válido (al menos 8 dígitos).";
  }
  if (datos.modelo.trim().length < 2 || datos.modelo.trim().length > 60) {
    errores.modelo = "Escribí el modelo (por ejemplo, iPhone 13 Pro).";
  }
  if (datos.problema.trim().length < 10 || datos.problema.trim().length > LIMITE_PROBLEMA) {
    errores.problema = "Contanos qué le pasa con 10 a 1000 caracteres.";
  }
  return errores;
}

/** Formulario público de S23.4: el backend valida y decide; acá solo se guía a la persona y se evita el doble envío. */
export function SolicitarReparacionForm() {
  const { vuelta, terminar } = useEmpezarDeNuevo();
  return <Formulario key={vuelta} onEnviado={terminar} />;
}

/** `onEnviado`: el pedido ya salió; al volver a la pantalla (Next la conserva) se puede hacer otro. */
function Formulario({ onEnviado }: { onEnviado: () => void }) {
  const abiertoEn = useRef<number | null>(null);
  useEffect(() => {
    // Volver a la pantalla no es abrirla de nuevo: con el reloj en cero el servidor tomaría el envío por uno de un robot.
    abiertoEn.current ??= Date.now();
  }, []);
  const [datos, setDatos] = useState<Datos>({
    nombre: "",
    apellido: "",
    telefono: "",
    marca: "",
    modelo: "",
    problema: "",
    sitioWeb: "",
  });
  const [errores, setErrores] = useState<Errores>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [numeroOrden, setNumeroOrden] = useState<number | null>(null);

  function cambiar(campo: keyof Datos, valor: string) {
    setDatos((actual) => ({ ...actual, [campo]: valor }));
    if (campo in errores) setErrores((actual) => ({ ...actual, [campo]: undefined }));
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enviando) return;

    const nuevosErrores = validar(datos);
    setErrores(nuevosErrores);
    if (Object.values(nuevosErrores).some(Boolean)) return;

    setErrorGeneral(null);
    setEnviando(true);
    try {
      const respuesta = await apiPostPublico<{ numeroOrden: number }>(RUTA_PEDIDO, {
        nombre: datos.nombre.trim(),
        apellido: datos.apellido.trim(),
        telefono: datos.telefono.trim(),
        marca: datos.marca.trim() || undefined,
        modelo: datos.modelo.trim(),
        problema: datos.problema.trim(),
        sitioWeb: datos.sitioWeb,
        abiertoHaceMs: Math.max(0, Date.now() - (abiertoEn.current ?? Date.now())),
      });
      setNumeroOrden(respuesta.numeroOrden);
      onEnviado();
    } catch (error: unknown) {
      if (error instanceof ApiError && error.status === 400) {
        const porCampo = erroresDelBackend(error.problem);
        if (Object.values(porCampo).some(Boolean)) {
          setErrores(porCampo);
          return;
        }
      }
      if (error instanceof ApiError && error.status === 409) {
        setErrorGeneral(textoDelProblem(error.problem) ?? "Ya tenemos pedidos tuyos pendientes. Escribinos por WhatsApp.");
      } else if (error instanceof ApiError && error.status === 429) {
        setErrorGeneral(mensajeDeLimite(error.problem));
      } else {
        setErrorGeneral(rechazoDelEnvio(error) ?? "No pudimos enviar el pedido. Verificá tu conexión e intentá de nuevo.");
      }
    } finally {
      setEnviando(false);
    }
  }

  if (numeroOrden !== null) {
    const whatsapp = linkDeWhatsApp(`Hola, hice el pedido de reparación N° ${numeroOrden} desde la web.`);
    return (
      <div className="cat-aviso cat-form-exito" role="status">
        <p className="cat-aviso-titulo">
          ¡Listo! Recibimos tu pedido N° {numeroOrden}. Te vamos a escribir por WhatsApp para coordinar cuándo traer el equipo.
        </p>
        {whatsapp && <BotonWhatsApp href={whatsapp} texto="Escribinos por WhatsApp" grande />}
      </div>
    );
  }

  return (
    <form className="cat-formulario" onSubmit={(evento) => void enviar(evento)} noValidate>
      <div className="cat-campos">
        <div className="cat-campo">
          <label htmlFor="rep-nombre">Nombre</label>
          <input
            id="rep-nombre"
            name="nombre"
            value={datos.nombre}
            maxLength={60}
            autoComplete="given-name"
            aria-invalid={errores.nombre ? true : undefined}
            aria-describedby={errores.nombre ? "rep-nombre-error" : undefined}
            onChange={(e) => cambiar("nombre", e.target.value)}
          />
          {errores.nombre && <span className="cat-campo-error" id="rep-nombre-error" role="alert">{errores.nombre}</span>}
        </div>

        <div className="cat-campo">
          <label htmlFor="rep-apellido">Apellido</label>
          <input
            id="rep-apellido"
            name="apellido"
            value={datos.apellido}
            maxLength={60}
            autoComplete="family-name"
            aria-invalid={errores.apellido ? true : undefined}
            aria-describedby={errores.apellido ? "rep-apellido-error" : undefined}
            onChange={(e) => cambiar("apellido", e.target.value)}
          />
          {errores.apellido && <span className="cat-campo-error" id="rep-apellido-error" role="alert">{errores.apellido}</span>}
        </div>

        <div className="cat-campo">
          <label htmlFor="rep-telefono">Teléfono (WhatsApp)</label>
          <input
            id="rep-telefono"
            name="telefono"
            type="tel"
            value={datos.telefono}
            autoComplete="tel"
            aria-invalid={errores.telefono ? true : undefined}
            aria-describedby={errores.telefono ? "rep-telefono-error" : undefined}
            onChange={(e) => cambiar("telefono", e.target.value)}
          />
          {errores.telefono && <span className="cat-campo-error" id="rep-telefono-error" role="alert">{errores.telefono}</span>}
        </div>

        <div className="cat-campo">
          <label htmlFor="rep-modelo">Modelo del equipo</label>
          <input
            id="rep-modelo"
            name="modelo"
            value={datos.modelo}
            maxLength={60}
            placeholder="iPhone 13 Pro"
            aria-invalid={errores.modelo ? true : undefined}
            aria-describedby={errores.modelo ? "rep-modelo-error" : undefined}
            onChange={(e) => cambiar("modelo", e.target.value)}
          />
          {errores.modelo && <span className="cat-campo-error" id="rep-modelo-error" role="alert">{errores.modelo}</span>}
        </div>

        <div className="cat-campo cat-campo-ancho">
          <label htmlFor="rep-problema">¿Qué le pasa?</label>
          <textarea
            id="rep-problema"
            name="problema"
            value={datos.problema}
            maxLength={LIMITE_PROBLEMA}
            rows={5}
            aria-describedby={`rep-problema-hint rep-problema-contador${errores.problema ? " rep-problema-error" : ""}`}
            aria-invalid={errores.problema ? true : undefined}
            onChange={(e) => cambiar("problema", e.target.value)}
          />
          <span className="cat-campo-hint" id="rep-problema-hint">Entre 10 y 1000 caracteres.</span>
          {errores.problema && <span className="cat-campo-error" id="rep-problema-error" role="alert">{errores.problema}</span>}
          <span className="cat-contador" id="rep-problema-contador" aria-live="polite">
            {datos.problema.length}/{LIMITE_PROBLEMA}
          </span>
        </div>
      </div>

      {/* Campo trampa: los bots lo llenan, las personas no lo ven ni pueden enfocarlo. */}
      <div className="cat-trampa" aria-hidden="true">
        <label htmlFor="rep-sitio-web">Sitio web</label>
        <input
          id="rep-sitio-web"
          name="sitioWeb"
          type="text"
          tabIndex={-1}
          autoComplete="off"
          aria-hidden="true"
          value={datos.sitioWeb}
          onChange={(e) => cambiar("sitioWeb", e.target.value)}
        />
      </div>

      {errorGeneral && <p className="cat-campo-error cat-error-general" role="alert">{errorGeneral}</p>}

      <div className="cat-form-acciones">
        <button type="submit" className="cat-boton" disabled={enviando}>
          {enviando ? "Enviando…" : "Enviar pedido"}
        </button>
        <span className="cat-campo-hint">Te vamos a escribir por WhatsApp; no necesitás crear una cuenta.</span>
      </div>
    </form>
  );
}
