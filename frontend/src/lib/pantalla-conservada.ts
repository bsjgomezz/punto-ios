"use client";

import { useCallback, useEffectEvent, useLayoutEffect, useRef, useState } from "react";

/*
 * Con `cacheComponents`, Next no desmonta la pantalla al navegar: la esconde con <Activity> y al volver aparece con todo su
 * estado (hasta 3 pantallas). Sirve para no perder lo escrito, pero deja a la vista lo que ya terminó: un botón en
 * "Registrando…", un formulario que ya se mandó o un aviso viejo. Acá está lo que se usa en todo el sistema para decidir
 * qué queda y qué no. Regla: lo escrito sin guardar queda; lo que ya se guardó o ya se avisó, no.
 */

/** Corre al irse de la pantalla (Next la esconde o la desmonta). Para avisos y resultados que al volver no vienen al caso. */
export function useAlSalir(tarea: () => void): void {
  const correr = useEffectEvent(tarea);
  useLayoutEffect(() => () => correr(), []);
}

/**
 * Para lo que se termina y navega a otra pantalla (registrar una compra, recibir un equipo): `alSalir(tarea)` la deja
 * pendiente y corre recién cuando la pantalla ya no se ve. Así el botón sigue apagado hasta el final (un segundo toque no
 * crea otro) y al volver con Atrás el formulario está de cero.
 */
export function useAlSalirUnaVez(): (tarea: () => void) => void {
  const pendiente = useRef<(() => void) | null>(null);
  useLayoutEffect(
    () => () => {
      const tarea = pendiente.current;
      pendiente.current = null;
      tarea?.();
    },
    [],
  );
  return useCallback((tarea: () => void) => {
    pendiente.current = tarea;
  }, []);
}

/** Lo mismo cuando hay que volver a empezar todo: `vuelta` va de `key` y cambia al salir, si se llamó a `terminar`. */
export function useEmpezarDeNuevo(): { vuelta: number; terminar: () => void } {
  const [vuelta, setVuelta] = useState(0);
  const alSalir = useAlSalirUnaVez();
  const terminar = useCallback(() => alSalir(() => setVuelta((n) => n + 1)), [alSalir]);
  return { vuelta, terminar };
}

const iguales = (a: unknown, b: unknown) => Object.is(a, b) || JSON.stringify(a) === JSON.stringify(b);

/**
 * Al volver a una pantalla se lee de nuevo del servidor. Campo por campo: lo que la persona cambió y no guardó (`escrito`
 * distinto de `anterior`, lo último que mandó el servidor) queda; lo demás pasa a lo nuevo.
 */
export function conservarLoEscrito<T extends object>(escrito: T | null, anterior: T | null, nuevo: T): T {
  if (escrito === null || anterior === null) return nuevo;
  const resultado = { ...nuevo };
  for (const campo of Object.keys(nuevo) as (keyof T)[]) {
    if (!iguales(escrito[campo], anterior[campo])) resultado[campo] = escrito[campo];
  }
  return resultado;
}

/**
 * Una ficha que ya está a la vista no se cambia por "No se pudo cargar" si falla al volver a leerla: se perdería lo escrito
 * en sus formularios. Para el `setDatos` de los errores que no dicen nada de la ficha (red, 5xx, sesión vencida).
 */
export function errorSinTapar<T extends { kind: string }>(error: T): (actual: T | null) => T {
  return (actual) => (actual?.kind === "listo" ? actual : error);
}
