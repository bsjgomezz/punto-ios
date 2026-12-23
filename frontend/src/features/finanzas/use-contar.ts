import { useCallback, useLayoutEffect, useRef, useState } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { hoyEnArgentina } from "@/features/compras/api";
import { ApiError } from "@/lib/api/client";
import { codigoDeError, guardarConteo, mensajeDeError, obtenerEfectivo, type Conteo, type EfectivoDelLocal } from "./api";
import { mismoMonto } from "./conteo";
import { usePedido } from "./use-pedido";

const ERROR_LECTURA = "No se pudo ver el efectivo. Revisá la conexión e intentá de nuevo.";
const ERROR_GUARDAR = "No se pudo guardar. Revisá la conexión e intentá de nuevo.";

/** Con el día en que se leyó: "hoy a las 20:10" sigue siendo cierto aunque la pantalla quede abierta hasta mañana. */
export type EfectivoLeido = EfectivoDelLocal & { hoy: string };

/** Lo último que dijo el servidor, también mientras se vuelve a leer: contra esto se cuenta. */
export type Conocido = { tieneQueHaber: number; ultimoId: string | null };

/** Por qué todavía no quedó guardada. */
export type Aviso =
  | { tipo: "cambio" }
  /** Se cortó la red al guardar, se volvió a leer y la cuenta no figura. */
  | { tipo: "no-figura" }
  | { tipo: "rechazo"; mensaje: string };

/** Leer el efectivo, contar y guardar la cuenta. Con `activo` false no pide nada. */
export function useContar(activo: boolean) {
  const { user } = useAuth();
  const pedir = useCallback(
    async (token: string, signal: AbortSignal): Promise<EfectivoLeido> => ({
      ...(await obtenerEfectivo(token, signal)),
      hoy: hoyEnArgentina(),
    }),
    [],
  );
  const lectura = usePedido(activo ? "efectivo" : null, pedir, ERROR_LECTURA);

  const [leido, setLeido] = useState<EfectivoLeido | null>(null);
  const [conocido, setConocido] = useState<Conocido | null>(null);
  const [contando, setContando] = useState(false);
  const [guardando, setGuardando] = useState(false);
  const [aviso, setAviso] = useState<Aviso | null>(null);
  const [guardado, setGuardado] = useState<Conteo | null>(null);
  /** Se mandó y no se sabe si llegó: hasta volver a leer no se manda otra. */
  const [enDuda, setEnDuda] = useState<{ contado: number; ultimoId: string | null } | null>(null);
  /** Cuántas se guardaron desde que se abrió la pantalla. */
  const [guardadas, setGuardadas] = useState(0);
  const enCurso = useRef(false);

  function terminar(conteo: Conteo) {
    setGuardado(conteo);
    setGuardadas((n) => n + 1);
    setContando(false);
    setAviso(null);
  }

  if (lectura.datos && lectura.datos !== leido) {
    const { tieneQueHaber, ultimoConteo } = lectura.datos;
    setLeido(lectura.datos);
    setConocido({ tieneQueHaber, ultimoId: ultimoConteo?.id ?? null });
    if (enDuda) {
      setEnDuda(null);
      const llego = ultimoConteo && ultimoConteo.id !== enDuda.ultimoId && mismoMonto(ultimoConteo.contado, enDuda.contado);
      if (llego) terminar(ultimoConteo);
      else setAviso({ tipo: "no-figura" });
    } else if (contando && conocido && !mismoMonto(tieneQueHaber, conocido.tieneQueHaber)) {
      setAviso({ tipo: "cambio" });
    }
  }

  // Next conserva la pantalla al salir: al volver más tarde, el resultado de antes ya no viene al caso.
  useLayoutEffect(() => () => setGuardado(null), []);

  function empezar() {
    setGuardado(null);
    setAviso(null);
    setContando(true);
  }

  async function guardar(contado: number, nota: string | null) {
    if (!user || !conocido || enDuda || enCurso.current) return;
    enCurso.current = true;
    setGuardando(true);
    setAviso(null);
    let seMando = false;
    try {
      const token = await user.getIdToken();
      seMando = true;
      const conteo = await guardarConteo(token, { contado, esperado: conocido.tieneQueHaber, nota });
      setConocido({ tieneQueHaber: conteo.contado, ultimoId: conteo.id });
      terminar(conteo);
      lectura.reintentar();
    } catch (e) {
      if (codigoDeError(e) === "cambio_el_efectivo") {
        const nuevo = (e as ApiError).problem?.tieneQueHaber;
        if (typeof nuevo === "number") setConocido({ ...conocido, tieneQueHaber: nuevo });
        setAviso({ tipo: "cambio" });
        lectura.reintentar();
      } else if (seMando && !(e instanceof ApiError && e.status < 500)) {
        setEnDuda({ contado, ultimoId: conocido.ultimoId });
        lectura.reintentar();
      } else {
        setAviso({ tipo: "rechazo", mensaje: mensajeDeError(e, ERROR_GUARDAR) });
      }
    } finally {
      enCurso.current = false;
      setGuardando(false);
    }
  }

  return {
    lectura,
    conocido,
    contando,
    guardando,
    aviso,
    enDuda: enDuda !== null,
    guardado,
    guardadas,
    empezar,
    volver: () => setContando(false),
    /** Al volver a escribir, el rechazo de antes ya no aplica. */
    alEscribir: () => setAviso((a) => (a?.tipo === "rechazo" ? null : a)),
    guardar,
  };
}
