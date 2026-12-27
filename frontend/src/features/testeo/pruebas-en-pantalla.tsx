"use client";

import { useEffect, useRef, useState, type ComponentType, type PointerEvent, type ReactNode } from "react";
import { crearGrilla, cuadrosEntre, type Grilla, type Punto } from "./grilla";
import type { CodigoDePrueba } from "./pruebas";
import { crearSonidoDePrueba, sesionDeAudio } from "./sonido";

/** Que Safari no tenga permiso no quiere decir que la pieza no ande: se explica, para que nadie marque "Falla" por eso. */
const sinPermiso = (que: string) =>
  `Safari no tiene permiso para usar ${que}. No es una falla: recargá la página y tocá Permitir. Si no vuelve a preguntar, dalo desde el menú de la página, a la izquierda de la dirección.`;

const esFaltaDePermiso = (error: unknown) => error instanceof DOMException && error.name === "NotAllowedError";

const apagar = (stream: MediaStream | null) => stream?.getTracks().forEach((t) => t.stop());

/* ---------- Táctil ---------- */

function Tactil() {
  const [estado, setEstado] = useState<"inicio" | "pintando" | "completo" | "incompleto">("inicio");
  return (
    <>
      <p>Pasá el dedo por toda la pantalla hasta pintar todos los cuadros. Los que no se pintan son zonas que no responden.</p>
      <button type="button" className="btn btn-quiet" onClick={() => setEstado("pintando")}>
        {estado === "inicio" ? "Empezar" : "Repetir"}
      </button>
      {estado === "completo" && <p role="status">Se pintó toda la pantalla: el táctil respondió en todos lados.</p>}
      {estado === "incompleto" && <p role="status">Quedaron cuadros sin pintar. Si pasaste el dedo y no se pintaron, el táctil falla.</p>}
      {estado === "pintando" && <Lienzo onFin={(completo) => setEstado(completo ? "completo" : "incompleto")} />}
    </>
  );
}

function Lienzo({ onFin }: { onFin: (completo: boolean) => void }) {
  const caja = useRef<HTMLDivElement>(null);
  const dedos = useRef(new Map<number, Punto>());
  const [grilla, setGrilla] = useState<Grilla | null>(null);
  const [pintados, setPintados] = useState<ReadonlySet<number>>(new Set());

  useEffect(() => {
    const medir = () => {
      const { width, height } = caja.current!.getBoundingClientRect();
      setGrilla(crearGrilla(width, height));
      setPintados(new Set());
    };
    medir();
    window.addEventListener("resize", medir);
    return () => window.removeEventListener("resize", medir);
  }, []);

  function pintar(e: PointerEvent<HTMLDivElement>) {
    if (!grilla) return;
    const { left, top } = e.currentTarget.getBoundingClientRect();
    const hasta = { x: e.clientX - left, y: e.clientY - top };
    const nuevos = cuadrosEntre(grilla, dedos.current.get(e.pointerId) ?? hasta, hasta);
    dedos.current.set(e.pointerId, hasta);
    if (nuevos.every((c) => pintados.has(c))) return;
    const todos = new Set([...pintados, ...nuevos]);
    setPintados(todos);
    if (todos.size === grilla.columnas * grilla.filas) onFin(true);
  }

  const soltar = (e: PointerEvent) => dedos.current.delete(e.pointerId);

  return (
    <div
      ref={caja}
      className="testeo-lienzo"
      data-testid="lienzo"
      style={grilla ? { gridTemplateColumns: `repeat(${grilla.columnas}, 1fr)`, gridTemplateRows: `repeat(${grilla.filas}, 1fr)` } : undefined}
      onPointerDown={pintar}
      onPointerMove={(e) => {
        if (dedos.current.has(e.pointerId)) pintar(e);
      }}
      onPointerUp={soltar}
      onPointerCancel={soltar}
    >
      {grilla &&
        Array.from({ length: grilla.columnas * grilla.filas }, (_, i) => <span key={i} data-pintado={pintados.has(i) || undefined} />)}
      <button type="button" className="btn btn-quiet testeo-salir" onClick={() => onFin(false)}>
        Terminar
      </button>
    </div>
  );
}

/* ---------- Pantalla ---------- */

const COLORES = [
  ["blanco", "#fff"],
  ["negro", "#000"],
  ["rojo", "#f00"],
  ["verde", "#0f0"],
  ["azul", "#00f"],
] as const;

function Pantalla() {
  const [color, setColor] = useState<number | null>(null);
  return (
    <>
      <p>Subí el brillo al máximo. Se va a ver la pantalla en 5 colores: buscá manchas, líneas, puntos o zonas amarillas. Tocá para cambiar de color.</p>
      <button type="button" className="btn btn-quiet" onClick={() => setColor(0)}>
        Ver los colores
      </button>
      {color !== null && (
        <button
          type="button"
          autoFocus
          className="testeo-color"
          style={{ background: COLORES[color][1] }}
          aria-label={`Pantalla en ${COLORES[color][0]}. Tocá para seguir`}
          onClick={() => setColor(color + 1 < COLORES.length ? color + 1 : null)}
        />
      )}
    </>
  );
}

/* ---------- Cámaras ---------- */

const ES_FRONTAL = /front|delantera/i;

/** Sin `lente` abre la principal de ese lado. Con el permiso dado, Safari informa los nombres de todas las lentes. */
function Camara({ lado }: { lado: "user" | "environment" }) {
  const video = useRef<HTMLVideoElement>(null);
  const [lente, setLente] = useState<string | null>(null);
  const [lentes, setLentes] = useState<MediaDeviceInfo[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let vigente = true;
    let abierto: MediaStream | null = null;

    async function abrir() {
      try {
        const stream = await navigator.mediaDevices.getUserMedia({
          video: { ...(lente ? { deviceId: { exact: lente } } : { facingMode: lado }), width: { ideal: 1920 } },
        });
        // Se fue de la prueba mientras se abría: si no se apaga acá, la cámara queda prendida.
        if (!vigente) return apagar(stream);
        abierto = stream;
        setError(null);
        if (video.current) {
          video.current.srcObject = stream;
          await video.current.play().catch(() => undefined);
        }
        if (lado === "environment") {
          const equipos = await navigator.mediaDevices.enumerateDevices();
          if (vigente) setLentes(equipos.filter((d) => d.kind === "videoinput" && d.label && !ES_FRONTAL.test(d.label)));
        }
      } catch (e) {
        if (vigente) setError(esFaltaDePermiso(e) ? sinPermiso("la cámara") : "No se pudo abrir la cámara. Cerrá las otras apps que la usen y probá otra vez; si sigue igual, marcá Falla.");
      }
    }

    void abrir();
    return () => {
      vigente = false;
      apagar(abierto);
    };
  }, [lado, lente]);

  return (
    <>
      <p>
        {lado === "user"
          ? "Tenés que verte nítido, sin manchas ni temblores."
          : "Enfocá algo cerca y algo lejos. Tiene que verse nítido, sin manchas ni temblores."}
      </p>
      {error ? (
        <p className="form-error" role="alert">
          {error}
        </p>
      ) : (
        <video ref={video} className={`testeo-video${lado === "user" ? " testeo-espejo" : ""}`} aria-label="Lo que ve la cámara" autoPlay muted playsInline />
      )}
      {lentes.length > 1 && (
        <div role="group" aria-label="Lentes" className="testeo-lentes">
          <p>Probá cada lente:</p>
          {lentes.map((l) => (
            <button key={l.deviceId} type="button" className="btn btn-quiet" aria-pressed={l.deviceId === lente} onClick={() => setLente(l.deviceId)}>
              {l.label}
            </button>
          ))}
        </div>
      )}
    </>
  );
}

/* ---------- Sonido ---------- */

/** Un `<audio>` que se suelta solo al irse de la prueba. */
function useReproductor() {
  const actual = useRef<{ audio: HTMLAudioElement; url: string } | null>(null);
  const [error, setError] = useState<string | null>(null);

  function soltar() {
    if (!actual.current) return;
    actual.current.audio.pause();
    URL.revokeObjectURL(actual.current.url);
    actual.current = null;
  }

  useEffect(() => soltar, []);

  function reproducir(sonido: Blob) {
    soltar();
    setError(null);
    sesionDeAudio("playback");
    const url = URL.createObjectURL(sonido);
    const audio = new Audio(url);
    actual.current = { audio, url };
    audio.play().catch((e: unknown) => {
      // "AbortError": se tocó otra vez antes de que arrancara.
      if (!(e instanceof DOMException && e.name === "AbortError")) setError("Safari no pudo reproducir el sonido. Tocá otra vez.");
    });
  }

  return { reproducir, soltar, error };
}

function Parlante() {
  const { reproducir, error } = useReproductor();
  return (
    <>
      <p>Subí el volumen y desconectá los auriculares. Vas a oír notas de grave a aguda: tienen que sonar limpias, sin zumbidos ni cortes.</p>
      <button type="button" className="btn btn-quiet" onClick={() => reproducir(crearSonidoDePrueba())}>
        Reproducir
      </button>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </>
  );
}

const SEGUNDOS_DE_GRABACION = 4;

function Microfono() {
  const [estado, setEstado] = useState<"inicio" | "pidiendo" | "grabando" | "listo">("inicio");
  const [error, setError] = useState<string | null>(null);
  const [grabacion, setGrabacion] = useState<Blob | null>(null);
  const cortar = useRef<(() => void) | null>(null);
  const montado = useRef(true);
  const reproductor = useReproductor();

  useEffect(() => {
    montado.current = true;
    return () => {
      montado.current = false;
      cortar.current?.();
    };
  }, []);

  async function grabar() {
    reproductor.soltar();
    setError(null);
    setGrabacion(null);
    setEstado("pidiendo");
    let stream: MediaStream | null = null;
    try {
      // En "playback" Safari no deja grabar.
      sesionDeAudio("auto");
      // Sin los filtros de llamada, que tapan un micrófono débil o con ruido.
      stream = await navigator.mediaDevices.getUserMedia({ audio: { echoCancellation: false, noiseSuppression: false, autoGainControl: false } });
      if (!montado.current) return apagar(stream);
      const abierto = stream;
      const grabador = new MediaRecorder(abierto);
      const partes: Blob[] = [];
      grabador.ondataavailable = (e) => partes.push(e.data);
      const reloj = setTimeout(() => grabador.stop(), SEGUNDOS_DE_GRABACION * 1000);
      grabador.onstop = () => {
        clearTimeout(reloj);
        // Con el micrófono abierto el iPhone reproduce bajito y por el auricular.
        apagar(abierto);
        cortar.current = null;
        if (!montado.current) return;
        setGrabacion(new Blob(partes, { type: grabador.mimeType }));
        setEstado("listo");
      };
      cortar.current = () => {
        if (grabador.state !== "inactive") grabador.stop();
      };
      grabador.start();
      setEstado("grabando");
    } catch (e) {
      apagar(stream);
      if (!montado.current) return;
      setError(esFaltaDePermiso(e) ? sinPermiso("el micrófono") : "No se pudo grabar. Probá otra vez; si sigue igual, marcá Falla.");
      setEstado("inicio");
    }
  }

  return (
    <>
      <p>Grabá {SEGUNDOS_DE_GRABACION} segundos hablando normal y después escuchate: la voz tiene que oírse clara. La grabación no sale del iPhone.</p>
      <div className="testeo-lentes">
        <button type="button" className="btn btn-quiet" disabled={estado === "pidiendo" || estado === "grabando"} onClick={grabar}>
          {estado === "grabando" ? "Grabando, hablá…" : estado === "listo" ? "Grabar otra vez" : "Grabar"}
        </button>
        {grabacion && (
          <button type="button" className="btn btn-quiet" onClick={() => reproductor.reproducir(grabacion)}>
            Escuchar
          </button>
        )}
      </div>
      {(error ?? reproductor.error) && (
        <p className="form-error" role="alert">
          {error ?? reproductor.error}
        </p>
      )}
    </>
  );
}

/* ---------- Movimiento ---------- */

type PedidoDePermiso = { requestPermission?: () => Promise<"granted" | "denied"> };

function Movimiento() {
  const [activo, setActivo] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [inclinacion, setInclinacion] = useState<Punto | null>(null);

  useEffect(() => {
    if (!activo) return;
    const leer = ({ accelerationIncludingGravity: a }: DeviceMotionEvent) => {
      if (a?.x == null || a.y == null) return;
      const limitar = (n: number) => Math.max(-1, Math.min(1, n / 9.8));
      setInclinacion({ x: limitar(a.x), y: limitar(-a.y) });
    };
    window.addEventListener("devicemotion", leer);
    return () => window.removeEventListener("devicemotion", leer);
  }, [activo]);

  async function empezar() {
    setError(null);
    try {
      // El iPhone lo pregunta, y solo si se pide desde un toque.
      const permiso = await (window.DeviceMotionEvent as unknown as PedidoDePermiso | undefined)?.requestPermission?.();
      if (permiso === "denied") return setError(sinPermiso("el movimiento"));
      setActivo(true);
    } catch {
      setError(sinPermiso("el movimiento"));
    }
  }

  return (
    <>
      <p>Incliná el iPhone para todos lados: el punto tiene que moverse con vos.</p>
      {activo ? (
        <>
          <div className="testeo-nivel" aria-hidden="true">
            {inclinacion && <span style={{ transform: `translate(${inclinacion.x * 4.5}rem, ${inclinacion.y * 4.5}rem)` }} />}
          </div>
          <p role="status">{inclinacion ? "El sensor está mandando datos." : "Esperando al sensor… Si no aparece el punto, marcá Falla."}</p>
        </>
      ) : (
        <button type="button" className="btn btn-quiet" onClick={empezar}>
          Empezar
        </button>
      )}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </>
  );
}

/* ---------- Wi-Fi ---------- */

function WiFi() {
  const [estado, setEstado] = useState<"inicio" | "probando" | "bien" | "mal">("inicio");

  async function probar() {
    setEstado("probando");
    try {
      const respuesta = await fetch("/version", { cache: "no-store", signal: AbortSignal.timeout(10_000) });
      setEstado(respuesta.ok ? "bien" : "mal");
    } catch {
      setEstado("mal");
    }
  }

  return (
    <>
      <p>Fijate arriba a la derecha que esté el dibujo del Wi-Fi y no el de datos (4G o 5G): Safari no puede distinguirlos.</p>
      <button type="button" className="btn btn-quiet" disabled={estado === "probando"} onClick={probar}>
        {estado === "probando" ? "Probando…" : "Probar la conexión"}
      </button>
      {estado === "bien" && <p role="status">Hay internet.</p>}
      {estado === "mal" && (
        <p className="form-error" role="alert">
          No hubo respuesta. Acercate al router y probá otra vez.
        </p>
      )}
    </>
  );
}

/* ---------- Las que se hacen a mano ---------- */

const guiada = (contenido: ReactNode) => {
  const Guiada = () => <p>{contenido}</p>;
  return Guiada;
};

export const PRUEBA_EN_PANTALLA: Record<CodigoDePrueba, ComponentType> = {
  tactil: Tactil,
  pantalla: Pantalla,
  camara_trasera: () => <Camara lado="environment" />,
  camara_frontal: () => <Camara lado="user" />,
  parlante: Parlante,
  microfono: Microfono,
  movimiento: Movimiento,
  wifi: WiFi,
  auricular: guiada("Hacé una llamada y escuchá con el iPhone en la oreja, sin altavoz. Tiene que oírse claro. Si no tiene chip, saltala."),
  face_id: guiada("Bloqueá el iPhone y desbloquealo con la cara o con la huella. Si no está configurado, probalo en Configuración y volvé a esta pestaña."),
  botones: guiada("Apretá subir y bajar volumen, el botón lateral y la palanca de silencio (o el botón de acción). Todos tienen que responder."),
  vibracion: guiada("Mové la palanca de silencio, o activá el modo silencio: el iPhone tiene que vibrar."),
  senal: guiada("Con un chip puesto, fijate que aparezcan las barras y el nombre de la compañía. Si no tenés chip, saltala."),
  carga: guiada("Conectá el cargador: tiene que aparecer el rayo en la batería. Mové un poco la ficha, que no se corte. Si tiene carga inalámbrica, probala también."),
};
