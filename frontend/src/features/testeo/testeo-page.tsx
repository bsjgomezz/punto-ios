"use client";

import { useEffect, useRef, useState, useSyncExternalStore, type FormEvent } from "react";
import { abrirTesteo, codigoDeError, guardarTesteo } from "./api";
import { PRUEBAS, NOMBRE_DE_RESULTADO, resumenDeResultados, type Resultado, type Resultados } from "./pruebas";
import { PRUEBA_EN_PANTALLA } from "./pruebas-en-pantalla";

const MENSAJE_NO_DISPONIBLE = "El código no existe o ya venció. Pedí uno nuevo desde la ficha del equipo.";

function suscribirseAlHash(avisar: () => void) {
  window.addEventListener("hashchange", avisar);
  return () => window.removeEventListener("hashchange", avisar);
}

/** Código de la dirección; null mientras no se sabe (el HTML del servidor nunca lo recibe). */
const useCodigo = () =>
  useSyncExternalStore<string | null>(suscribirseAlHash, () => window.location.hash.slice(1), () => null);

export function TesteoPage() {
  const codigo = useCodigo();
  const [intento, setIntento] = useState(0);

  function usarCodigo(nuevo: string) {
    // replaceState y no location.hash: sin una entrada de más en el historial, deslizar desde el borde no saca del testeo.
    window.history.replaceState(null, "", `#${encodeURIComponent(nuevo)}`);
    window.dispatchEvent(new HashChangeEvent("hashchange"));
    setIntento((n) => n + 1);
  }

  return (
    <main className="testeo">
      <p className="brand">
        <span className="brand-mark" aria-hidden="true" />
        Punto iOS
      </p>
      {codigo === null ? (
        <p role="status">Cargando…</p>
      ) : codigo === "" ? (
        <EscribirCodigo onCodigo={usarCodigo} />
      ) : (
        <Testeo key={`${codigo} ${intento}`} codigo={codigo} onCodigo={usarCodigo} onReintentar={() => setIntento((n) => n + 1)} />
      )}
    </main>
  );
}

/** Para cuando no se puede escanear el QR (por ejemplo, si la cámara no anda). */
function EscribirCodigo({ aviso, onCodigo }: { aviso?: string; onCodigo: (codigo: string) => void }) {
  const [texto, setTexto] = useState("");
  const [error, setError] = useState(aviso);

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    const limpio = texto.replace(/[\s-]/g, "").toUpperCase();
    if (limpio.length === 10) onCodigo(limpio);
    else setError("El código tiene 10 letras y números. Está debajo del QR.");
  }

  return (
    <form className="client-form" onSubmit={enviar} noValidate>
      <h1 className="client-form-title">Testeo del equipo</h1>
      <div className="field">
        <label htmlFor="codigo-testeo">Código que aparece debajo del QR</label>
        <input
          id="codigo-testeo"
          autoComplete="off"
          autoCapitalize="characters"
          autoCorrect="off"
          spellCheck={false}
          value={texto}
          onChange={(e) => setTexto(e.target.value)}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "codigo-testeo-error" : undefined}
        />
      </div>
      {error && (
        <p id="codigo-testeo-error" className="form-error" role="alert">
          {error}
        </p>
      )}
      <button type="submit" className="btn">
        Empezar
      </button>
    </form>
  );
}

type Estado = { kind: "abriendo" } | { kind: "abierto"; equipo: string } | { kind: "guardado" } | { kind: "noDisponible" } | { kind: "error" };

function Testeo({ codigo, onCodigo, onReintentar }: { codigo: string; onCodigo: (codigo: string) => void; onReintentar: () => void }) {
  const [estado, setEstado] = useState<Estado>({ kind: "abriendo" });

  useEffect(() => {
    const control = new AbortController();
    abrirTesteo(codigo, control.signal).then(
      ({ equipo }) => setEstado({ kind: "abierto", equipo }),
      (error) => {
        if (control.signal.aborted) return;
        const motivo = codigoDeError(error);
        setEstado({
          kind: motivo === "testeo_ya_guardado" ? "guardado" : motivo === "testeo_no_disponible" ? "noDisponible" : "error",
        });
      },
    );
    return () => control.abort();
  }, [codigo]);

  switch (estado.kind) {
    case "abriendo":
      return <p role="status">Abriendo el testeo…</p>;
    case "abierto":
      return <Pruebas codigo={codigo} equipo={estado.equipo} onGuardado={() => setEstado({ kind: "guardado" })} />;
    case "guardado":
      return (
        <section className="client-form" role="status">
          <h1 className="client-form-title">Testeo guardado</h1>
          <p>El resultado ya está en la ficha del equipo. Podés cerrar esta pestaña.</p>
        </section>
      );
    case "noDisponible":
      return <EscribirCodigo aviso={MENSAJE_NO_DISPONIBLE} onCodigo={onCodigo} />;
    case "error":
      return (
        <section className="client-form">
          <h1 className="client-form-title">No se pudo abrir el testeo</h1>
          <p role="alert">Revisá que el iPhone tenga internet y probá de nuevo.</p>
          <button type="button" className="btn" onClick={onReintentar}>
            Reintentar
          </button>
        </section>
      );
  }
}

type Avance = { resultados: Resultados; notas: string };

const claveDeAvance = (codigo: string) => `testeo:${codigo}`;

/** Lo ya contestado, por si la página se recarga (Safari lo hace solo cuando le falta memoria). */
function leerAvance(codigo: string): Avance {
  try {
    const guardado = JSON.parse(sessionStorage.getItem(claveDeAvance(codigo)) ?? "null");
    if (guardado?.resultados) return { resultados: guardado.resultados, notas: String(guardado.notas ?? "") };
  } catch {
    // Sin almacenamiento o con datos rotos se empieza de cero.
  }
  return { resultados: {}, notas: "" };
}

function guardarAvance(codigo: string, avance: Avance | null) {
  try {
    if (avance) sessionStorage.setItem(claveDeAvance(codigo), JSON.stringify(avance));
    else sessionStorage.removeItem(claveDeAvance(codigo));
  } catch {
    // Solo se pierde el resguardo.
  }
}

const RESUMEN = PRUEBAS.length;

function Pruebas({ codigo, equipo, onGuardado }: { codigo: string; equipo: string; onGuardado: () => void }) {
  const [avance, setAvance] = useState(() => leerAvance(codigo));
  // Al recargar sigue en la primera sin contestar.
  const [paso, setPaso] = useState(() => {
    const primera = PRUEBAS.findIndex((p) => !avance.resultados[p.codigo]);
    return primera === -1 ? RESUMEN : primera;
  });
  const [desdeElResumen, setDesdeElResumen] = useState(false);
  const titulo = useRef<HTMLHeadingElement>(null);

  useEffect(() => {
    titulo.current?.focus({ preventScroll: true });
    window.scrollTo(0, 0);
  }, [paso]);

  function cambiar(nuevo: Avance) {
    setAvance(nuevo);
    guardarAvance(codigo, nuevo);
  }

  function irAlResumen() {
    setDesdeElResumen(true);
    setPaso(RESUMEN);
  }

  if (paso === RESUMEN) {
    return (
      <Resumen
        codigo={codigo}
        equipo={equipo}
        avance={avance}
        titulo={titulo}
        onCambio={cambiar}
        onIrA={(indice) => {
          setDesdeElResumen(true);
          setPaso(indice);
        }}
        onGuardado={() => {
          guardarAvance(codigo, null);
          onGuardado();
        }}
      />
    );
  }

  const prueba = PRUEBAS[paso];
  const Contenido = PRUEBA_EN_PANTALLA[prueba.codigo];
  const elegido = avance.resultados[prueba.codigo];

  function contestar(resultado: Resultado) {
    cambiar({ ...avance, resultados: { ...avance.resultados, [prueba.codigo]: resultado } });
    setPaso(desdeElResumen ? RESUMEN : paso + 1);
  }

  return (
    <>
      <div className="testeo-avance">
        <p>
          {equipo} · {paso + 1} de {PRUEBAS.length}
        </p>
        <progress max={PRUEBAS.length} value={paso + 1} aria-label="Avance del testeo" />
      </div>
      <section className="testeo-prueba" aria-labelledby="testeo-titulo">
        <h1 id="testeo-titulo" ref={titulo} tabIndex={-1}>
          {prueba.nombre}
        </h1>
        {/* La clave apaga la cámara o el micrófono de la prueba anterior al pasar a la siguiente. */}
        <Contenido key={prueba.codigo} />
      </section>
      <div className="testeo-botones">
        <button type="button" className="btn testeo-falla" aria-pressed={elegido === "falla"} onClick={() => contestar("falla")}>
          Falla
        </button>
        <button type="button" className="btn testeo-anda" aria-pressed={elegido === "anda"} onClick={() => contestar("anda")}>
          Anda
        </button>
        <button type="button" className="btn btn-quiet" disabled={paso === 0} onClick={() => setPaso(paso - 1)}>
          Volver
        </button>
        <button type="button" className="btn btn-quiet" onClick={() => contestar("sin_probar")}>
          Saltar
        </button>
        <button type="button" className="testeo-terminar" onClick={irAlResumen}>
          Ir al resumen
        </button>
      </div>
    </>
  );
}

function Resumen({
  codigo,
  equipo,
  avance,
  titulo,
  onCambio,
  onIrA,
  onGuardado,
}: {
  codigo: string;
  equipo: string;
  avance: Avance;
  titulo: React.RefObject<HTMLHeadingElement | null>;
  onCambio: (avance: Avance) => void;
  onIrA: (indice: number) => void;
  onGuardado: () => void;
}) {
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const resultados = PRUEBAS.map((p) => avance.resultados[p.codigo] ?? "sin_probar");
  const nadaProbado = resultados.every((r) => r === "sin_probar");

  async function guardar() {
    setGuardando(true);
    setError(null);
    try {
      await guardarTesteo(codigo, avance.resultados, avance.notas);
      onGuardado();
    } catch (e) {
      const motivo = codigoDeError(e);
      // Un reintento de un envío que sí había llegado.
      if (motivo === "testeo_ya_guardado") return onGuardado();
      setError(
        motivo === "testeo_no_disponible"
          ? "El código venció y el testeo no se guardó. Anotá el resultado y pedí un código nuevo desde la ficha."
          : "No se pudo guardar. Revisá que el iPhone tenga internet y tocá Guardar otra vez.",
      );
      setGuardando(false);
    }
  }

  return (
    <section className="testeo-prueba" aria-labelledby="testeo-titulo">
      <h1 id="testeo-titulo" ref={titulo} tabIndex={-1}>
        Resumen
      </h1>
      <p className="client-meta">
        {equipo} · {resumenDeResultados(resultados)}
      </p>
      <ul className="testeo-lista">
        {PRUEBAS.map((p, i) => (
          <li key={p.codigo}>
            <button type="button" onClick={() => onIrA(i)} disabled={guardando}>
              <span>{p.nombre}</span>
              <span className={`testeo-resultado testeo-resultado-${resultados[i]}`}>{NOMBRE_DE_RESULTADO[resultados[i]]}</span>
            </button>
          </li>
        ))}
      </ul>
      <div className="field">
        <label htmlFor="testeo-notas">Notas (opcional)</label>
        <textarea
          id="testeo-notas"
          rows={3}
          maxLength={500}
          value={avance.notas}
          disabled={guardando}
          onChange={(e) => onCambio({ ...avance, notas: e.target.value })}
        />
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {nadaProbado && <p className="client-meta">Hacé por lo menos una prueba para poder guardar.</p>}
      <button type="button" className="btn testeo-guardar" disabled={guardando || nadaProbado} onClick={guardar}>
        {guardando ? "Guardando…" : "Guardar"}
      </button>
    </section>
  );
}
