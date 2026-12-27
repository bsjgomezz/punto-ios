"use client";

import { useEffect, useState } from "react";
import { QRCodeSVG } from "qrcode.react";
import { useAuth } from "@/features/auth/auth-provider";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";
import { fechaHoraDeArgentina } from "@/features/tienda/carrito/pago";
import { useAlSalir } from "@/lib/pantalla-conservada";
import { codigoALaVista, enlaceDeTesteo, iniciarTesteo, listarTesteos, type FichaDelEquipo, type Testeo, type TesteoIniciado } from "./api";
import { NOMBRE_DE_RESULTADO, resumenDeResultados } from "./pruebas";
import "./testeo.css";

const CADA_CUANTO_MIRA_MS = 4000;

/**
 * "Testeo del equipo" en la ficha de una orden, un canje o un celular en venta: muestra el QR para abrir en el iPhone y,
 * apenas se guarda ahí, el resultado aparece solo.
 */
export function SeccionTesteo({ ficha, id, puedeTestear, onGuardado }: { ficha: FichaDelEquipo; id: string; puedeTestear: boolean; onGuardado?: () => void }) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const [testeos, setTesteos] = useState<Testeo[] | null>(null);
  const [falloLaCarga, setFalloLaCarga] = useState(false);
  const [recarga, setRecarga] = useState(0);
  const [abierto, setAbierto] = useState<TesteoIniciado | null>(null);
  const [vencio, setVencio] = useState(false);
  const [iniciando, setIniciando] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useAlSalir(() => {
    setAbierto(null);
    setAviso(null);
    setError(null);
    setVencio(false);
  });

  useEffect(() => {
    if (!user) return;
    const control = new AbortController();
    user
      .getIdToken()
      .then((token) => listarTesteos(token, ficha, id, control.signal))
      .then((pagina) => {
        if (control.signal.aborted) return;
        setTesteos(Array.isArray(pagina?.items) ? pagina.items : []);
        setFalloLaCarga(false);
      })
      .catch(() => {
        if (!control.signal.aborted) setFalloLaCarga(true);
      });
    return () => control.abort();
  }, [user, ficha, id, recarga]);

  // Con el QR a la vista, mira hasta que aparece el resultado o vence el código.
  useEffect(() => {
    if (!user || !abierto) return;
    const control = new AbortController();
    let reloj: ReturnType<typeof setTimeout>;

    async function mirar() {
      try {
        const pagina = await listarTesteos(await user!.getIdToken(), ficha, id, control.signal);
        if (control.signal.aborted) return;
        if (pagina.items.some((t) => t.id === abierto!.id)) {
          setTesteos(pagina.items);
          setAbierto(null);
          setAviso("Testeo guardado.");
          onGuardado?.();
          return;
        }
        if (Date.now() >= new Date(abierto!.venceEn).getTime()) {
          setAbierto(null);
          setVencio(true);
          return;
        }
      } catch {
        // Un corte: se vuelve a mirar en la próxima.
      }
      if (!control.signal.aborted) reloj = setTimeout(mirar, CADA_CUANTO_MIRA_MS);
    }

    reloj = setTimeout(mirar, CADA_CUANTO_MIRA_MS);
    return () => {
      control.abort();
      clearTimeout(reloj);
    };
    // onGuardado cambia en cada dibujo de la ficha y no tiene que reiniciar la espera.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [user, ficha, id, abierto]);

  async function iniciar() {
    if (!user) return;
    setIniciando(true);
    setAviso(null);
    setError(null);
    setVencio(false);
    try {
      setAbierto(await iniciarTesteo(await user.getIdToken(), ficha, id));
    } catch {
      setError("No se pudo crear el código. Probá de nuevo.");
    } finally {
      setIniciando(false);
    }
  }

  async function copiar(codigo: string) {
    try {
      await navigator.clipboard.writeText(enlaceDeTesteo(codigo));
      setAviso("Enlace copiado.");
    } catch {
      setAviso("No se pudo copiar. Escaneá el QR o escribí el código.");
    }
  }

  return (
    <section aria-label="Testeo del equipo" className="history">
      <h2 className="client-form-title">Testeo del equipo</h2>
      {abierto ? (
        <div className="testeo-qr">
          <div className="testeo-qr-imagen">
            <QRCodeSVG value={enlaceDeTesteo(abierto.codigo)} size={184} title="Código QR del testeo" />
          </div>
          <div className="testeo-qr-datos">
            <p>Escaneá el QR con la cámara del iPhone que vas a probar. El resultado aparece acá solo.</p>
            {!enlaceDeTesteo(abierto.codigo).startsWith("https://") && (
              <p className="client-meta">Esta dirección no es segura (https): el iPhone no va a dejar usar la cámara ni el micrófono.</p>
            )}
            <p className="client-meta">
              Si la cámara no anda, entrá en ese iPhone a <strong>{enlaceDeTesteo("").replace(/^https?:\/\/|#$/g, "")}</strong> y escribí:
            </p>
            <p className="testeo-codigo">{codigoALaVista(abierto.codigo)}</p>
            <p className="client-meta">Sirve una sola vez, hasta el {fechaHoraDeArgentina(abierto.venceEn)}.</p>
            <div className="form-actions">
              <button type="button" className="btn btn-quiet" onClick={() => copiar(abierto.codigo)}>
                Copiar enlace
              </button>
              <button
                type="button"
                className="btn btn-quiet"
                onClick={() => {
                  setAbierto(null);
                  setAviso(null);
                }}
              >
                Cerrar
              </button>
            </div>
          </div>
        </div>
      ) : (
        puedeTestear && (
          <button type="button" className="btn" onClick={iniciar} disabled={iniciando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
            {iniciando ? "Creando el código…" : "Testear equipo"}
          </button>
        )
      )}
      {vencio && <p role="status" className="testeo-aviso">El código venció sin usarse. Tocá Testear equipo para crear otro.</p>}
      {aviso && <p role="status" className="testeo-aviso">{aviso}</p>}
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      {testeos === null && falloLaCarga && (
        <p className="client-meta">
          No se pudieron cargar los testeos.{" "}
          <button type="button" className="btn btn-quiet" onClick={() => setRecarga((n) => n + 1)}>
            Volver a cargar testeos
          </button>
        </p>
      )}
      {testeos?.length === 0 && !abierto && <p className="client-meta">Todavía no se testeó.</p>}
      {testeos?.map((testeo, i) => <TesteoGuardado key={testeo.id} testeo={testeo} desplegado={i === 0} />)}
    </section>
  );
}

function TesteoGuardado({ testeo, desplegado }: { testeo: Testeo; desplegado: boolean }) {
  // Las fallas primero: es lo que se viene a buscar.
  const orden = { falla: 0, sin_probar: 1, anda: 2 };
  const pruebas = testeo.pruebas.toSorted((a, b) => orden[a.resultado] - orden[b.resultado]);
  return (
    <details className="testeo-guardado" open={desplegado}>
      <summary>
        {fechaHoraDeArgentina(testeo.completadoEn)} · {resumenDeResultados(testeo.pruebas.map((p) => p.resultado))}
      </summary>
      <ul>
        {pruebas.map((p) => (
          <li key={p.codigo}>
            <span>{p.nombre}</span>
            <span className={`testeo-resultado testeo-resultado-${p.resultado}`}>{NOMBRE_DE_RESULTADO[p.resultado]}</span>
          </li>
        ))}
      </ul>
      {testeo.notas && <p>Notas: {testeo.notas}</p>}
      {testeo.iniciadoPor && <p className="client-meta">Lo inició {testeo.iniciadoPor}.</p>}
    </details>
  );
}
