"use client";

import { useEffect, useId, useRef, useState, type FormEvent, type InputHTMLAttributes } from "react";
import { BackLink } from "@/components/back-link";
import { Marca } from "@/components/marca";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { PestanasDeSeccion } from "@/features/panel/pestanas-de-seccion";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { ApiError } from "@/lib/api/client";
import { conservarLoEscrito, useAlSalir } from "@/lib/pantalla-conservada";
import { SIN_DATOS, guardarDatosParaTransferir, obtenerDatosParaTransferir, type DatosParaTransferir } from "./api";
import {
  CAMPOS,
  LIMITES_DATOS,
  erroresDeDatos,
  limpiarTexto,
  mensajesDe,
  normalizarDigitos,
  type Campo,
  type ErroresDeDatos,
  type ValoresDeDatos,
} from "./validaciones";

const SIN_PERMISO = "Tu rol no permite configurar la tienda.";

type Carga = "cargando" | "listo" | "sinPermiso" | "error";

const ETIQUETAS: Record<Campo, string> = {
  alias: "Alias",
  cbu: "CBU",
  titular: "Titular de la cuenta",
  banco: "Banco",
  cuit: "CUIT (opcional)",
};

const SIN_CORRECTOR = { autoCapitalize: "none", autoCorrect: "off", spellCheck: false } as const;

const ATRIBUTOS: Record<Campo, InputHTMLAttributes<HTMLInputElement>> = {
  alias: SIN_CORRECTOR,
  cbu: { inputMode: "numeric" },
  titular: { maxLength: LIMITES_DATOS.titularMax },
  banco: { maxLength: LIMITES_DATOS.bancoMax },
  cuit: { inputMode: "numeric" },
};

const aValores = (datos: DatosParaTransferir): ValoresDeDatos => ({
  alias: datos.alias ?? "",
  cbu: datos.cbu ?? "",
  titular: datos.titular ?? "",
  banco: datos.banco ?? "",
  cuit: datos.cuit ?? "",
});

/** Los campos que marcó el servidor en un 400 `datos_para_transferir_invalidos` (vacío con cualquier otro error). */
function camposDelServidor(error: unknown): Campo[] {
  if (!(error instanceof ApiError) || error.problem?.codigo !== "datos_para_transferir_invalidos") return [];
  const { campos } = error.problem;
  return Array.isArray(campos) ? CAMPOS.filter((campo) => campos.includes(campo)) : [];
}

function mensajeDeError(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return SIN_PERMISO;
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return error.message;
  return "No se pudieron guardar los datos. Intentá de nuevo.";
}

/** Configuración de la tienda: los datos bancarios que ve el cliente que paga su pedido por transferencia. */
export function DatosParaTransferirPage() {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const idBase = useId();

  const [carga, setCarga] = useState<Carga>("cargando");
  const [intento, setIntento] = useState(0);
  const [valores, setValores] = useState<ValoresDeDatos>(aValores(SIN_DATOS));
  /** Lo último que mandó el servidor: lo que difiera es lo que se escribió sin guardar, y al volver a la pantalla queda. */
  const delServidor = useRef<ValoresDeDatos | null>(null);
  const [hayDatos, setHayDatos] = useState(false);
  const [errores, setErrores] = useState<ErroresDeDatos>({});
  const [errorGeneral, setErrorGeneral] = useState<string | null>(null);
  const [mensaje, setMensaje] = useState<string | null>(null);
  const [enviando, setEnviando] = useState<"guardar" | "quitar" | null>(null);
  const [confirmando, setConfirmando] = useState(false);

  const entradas = useRef<Partial<Record<Campo, HTMLInputElement | null>>>({});
  const campoPorEnfocar = useRef<Campo | null>(null);
  useAlSalir(() => setMensaje(null));

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerDatosParaTransferir(t, controller.signal))
      .then((datos) => {
        if (controller.signal.aborted) return;
        const anterior = delServidor.current;
        delServidor.current = aValores(datos);
        setValores((escrito) => conservarLoEscrito(escrito, anterior, aValores(datos)));
        setHayDatos(datos.cbu !== null);
        setCarga("listo");
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 403) setCarga("sinPermiso");
        else setCarga((previa) => (previa === "listo" ? previa : "error"));
      });
    return () => controller.abort();
  }, [user, intento]);

  // El foco va al primer campo con error recién cuando los campos vuelven a estar activos.
  useEffect(() => {
    if (enviando || !campoPorEnfocar.current) return;
    entradas.current[campoPorEnfocar.current]?.focus();
    campoPorEnfocar.current = null;
  }, [errores, enviando]);

  /** Lo que quedó guardado. */
  function mostrar(datos: DatosParaTransferir) {
    delServidor.current = aValores(datos);
    setValores(delServidor.current);
    setHayDatos(datos.cbu !== null);
  }

  function reintentar() {
    setCarga("cargando");
    setIntento((n) => n + 1);
  }

  function cambiar(campo: Campo, valor: string) {
    setValores((actual) => ({ ...actual, [campo]: valor }));
    setErrores((actual) => ({ ...actual, [campo]: undefined }));
    setMensaje(null);
  }

  function marcar(nuevos: ErroresDeDatos) {
    campoPorEnfocar.current = CAMPOS.find((campo) => nuevos[campo]) ?? null;
    setErrores(nuevos);
  }

  async function enviar(accion: "guardar" | "quitar", datos: DatosParaTransferir, exito: string) {
    if (!user) return;
    setEnviando(accion);
    try {
      mostrar(await guardarDatosParaTransferir(await user.getIdToken(), datos));
      setErrores({});
      setMensaje(exito);
    } catch (error) {
      const campos = camposDelServidor(error);
      if (campos.length > 0) marcar(mensajesDe(campos));
      else setErrorGeneral(mensajeDeError(error));
    } finally {
      setEnviando(null);
      setConfirmando(false);
    }
  }

  function guardar(evento: FormEvent) {
    evento.preventDefault();
    setMensaje(null);
    setErrorGeneral(null);
    const invalidos = erroresDeDatos(valores);
    marcar(invalidos);
    if (Object.keys(invalidos).length > 0) return;
    void enviar(
      "guardar",
      {
        alias: valores.alias.trim(),
        cbu: normalizarDigitos(valores.cbu),
        titular: limpiarTexto(valores.titular),
        banco: limpiarTexto(valores.banco),
        cuit: normalizarDigitos(valores.cuit) || null,
      },
      "Datos guardados.",
    );
  }

  function pedirQuitar() {
    setMensaje(null);
    setErrorGeneral(null);
    setConfirmando(true);
  }

  const bloqueado = enviando !== null || confirmando;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <PestanasDeSeccion ruta="/configuracion-tienda" />

      <div className="section-head">
        <h1 className="page-title">Configuración de la tienda</h1>
      </div>

      {carga === "sinPermiso" ? (
        <p className="form-error" role="alert">
          {SIN_PERMISO}
        </p>
      ) : (
        // Los botones de esta tarjeta miden 44 px de alto (los .btn comunes, 40) para tocarlos cómodo.
        <section aria-labelledby={`${idBase}-titulo`} className="client-form [&_.btn]:min-h-11!">
          <h2 id={`${idBase}-titulo`} className="client-form-title">
            Datos para cobrar por transferencia
          </h2>
          <p className="client-meta">
            Los ve el cliente que elige pagar su pedido por transferencia. Sin estos datos, la opción no aparece en la tienda.
          </p>

          {carga === "cargando" && (
            <p className="gate-message" role="status">
              Cargando…
            </p>
          )}

          {carga === "error" && (
            <>
              <p className="form-error" role="alert">
                No se pudo cargar la configuración. Intentá de nuevo.
              </p>
              <div className="form-actions">
                <button type="button" className="btn btn-quiet" onClick={reintentar}>
                  Reintentar
                </button>
              </div>
            </>
          )}

          {carga === "listo" && (
            <form className="contents" onSubmit={guardar} noValidate>
              <div className="form-grid items-start">
                {CAMPOS.map((campo) => {
                  const id = `${idBase}-${campo}`;
                  const error = errores[campo];
                  const descripcion = [campo === "cbu" && `${id}-ayuda`, error && `${id}-error`].filter(Boolean).join(" ");
                  return (
                    <div key={campo} className="field">
                      <label htmlFor={id}>{ETIQUETAS[campo]}</label>
                      <input
                        ref={(entrada) => {
                          entradas.current[campo] = entrada;
                        }}
                        id={id}
                        type="text"
                        autoComplete="off"
                        {...ATRIBUTOS[campo]}
                        value={valores[campo]}
                        disabled={bloqueado}
                        aria-invalid={error ? true : undefined}
                        aria-describedby={descripcion || undefined}
                        onChange={(e) => cambiar(campo, e.target.value)}
                      />
                      {campo === "cbu" && (
                        <p id={`${id}-ayuda`} className="monto-ayuda">
                          22 números
                        </p>
                      )}
                      {error && (
                        <p id={`${id}-error`} className="monto-ayuda" data-error>
                          {error}
                        </p>
                      )}
                    </div>
                  );
                })}
              </div>

              {errorGeneral && (
                <p className="form-error" role="alert">
                  {errorGeneral}
                </p>
              )}
              {mensaje && (
                <p className="identity" data-state="ok" role="status">
                  {mensaje}
                </p>
              )}

              {confirmando ? (
                <DialogoConfirmacion
                  titulo="¿Quitar los datos bancarios?"
                  textoConfirmar="Sí, quitar"
                  ocupado={enviando === "quitar"}
                  textoOcupado="Quitando…"
                  onConfirmar={() =>
                    void enviar("quitar", SIN_DATOS, "Datos quitados: la tienda ya no ofrece pagar por transferencia.")
                  }
                  onVolver={() => setConfirmando(false)}
                >
                  <p>Los clientes ya no van a poder elegir pagar por transferencia.</p>
                </DialogoConfirmacion>
              ) : (
                <div className="form-actions">
                  <button
                    type="submit"
                    className="btn"
                    disabled={bloqueado || !puedeGuardar}
                    title={tituloSinConexion(puedeGuardar)}
                  >
                    {enviando === "guardar" ? "Guardando…" : "Guardar"}
                  </button>
                  {hayDatos && (
                    <button
                      type="button"
                      className="btn btn-quiet"
                      disabled={bloqueado || !puedeGuardar}
                      title={tituloSinConexion(puedeGuardar)}
                      onClick={pedirQuitar}
                    >
                      Quitar datos
                    </button>
                  )}
                </div>
              )}
            </form>
          )}
        </section>
      )}
    </main>
  );
}
