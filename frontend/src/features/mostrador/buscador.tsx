"use client";

import { useEffect, useRef, useState, type FormEvent, type ReactNode, type Ref } from "react";
import type { User } from "firebase/auth";
import { LIMITES_VENTA, listarAccesoriosParaVender, type VarianteParaVender } from "./api";

/** Cuánto se espera sin teclear antes de buscar. */
export const ESPERA_MS = 250;

/**
 * Buscador que filtra al escribir. Con Enter (o un escáner, que escribe el SKU y manda Enter) un SKU exacto con stock se
 * agrega solo y queda listo para el próximo.
 */
export function Buscador({
  user,
  q,
  onBuscar,
  onEscaneado,
  deshabilitado,
  campoRef,
  children,
}: {
  user: User | null;
  /** El texto con el que se está filtrando. */
  q: string;
  onBuscar: (q: string) => void;
  onEscaneado: (accesorio: VarianteParaVender) => void;
  deshabilitado: boolean;
  campoRef: Ref<HTMLInputElement>;
  /** Lo que va al lado. */
  children?: ReactNode;
}) {
  const [texto, setTexto] = useState("");
  /** El texto que se mandó con Enter, mientras se averigua si es un SKU. */
  const [verificando, setVerificando] = useState<string | null>(null);
  const escrito = useRef("");

  function escribir(nuevo: string) {
    escrito.current = nuevo.trim();
    setTexto(nuevo);
  }

  const limpio = texto.trim();
  useEffect(() => {
    if (limpio === q || limpio === verificando) return;
    const espera = setTimeout(() => onBuscar(limpio), ESPERA_MS);
    return () => clearTimeout(espera);
  }, [limpio, q, verificando, onBuscar]);

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user || deshabilitado) return;
    if (limpio === "") return onBuscar("");
    // Queda seleccionado: si el escáner manda otro código enseguida, lo reemplaza en vez de pegarse a este.
    evento.currentTarget.querySelector("input")?.select();
    setVerificando(limpio);
    let exacto: VarianteParaVender | undefined;
    try {
      const { items } = await listarAccesoriosParaVender(await user.getIdToken(), limpio, 20);
      exacto = items.find((a) => a.sku.toUpperCase() === limpio.toUpperCase() && a.disponible > 0);
    } catch {
      // El error lo muestra la lista, que busca lo mismo.
    }
    const siguePuesto = escrito.current === limpio;
    setVerificando((actual) => (actual === limpio ? null : actual));
    if (exacto) {
      onEscaneado(exacto);
      if (siguePuesto) escribir("");
    } else if (siguePuesto) {
      onBuscar(limpio);
    }
  }

  return (
    <form className="search vender-buscador" role="search" onSubmit={(e) => void enviar(e)}>
      <label htmlFor="mostrador-busqueda" className="sr-only">
        Buscar producto
      </label>
      <input
        id="mostrador-busqueda"
        ref={campoRef}
        type="search"
        autoComplete="off"
        enterKeyHint="search"
        value={texto}
        maxLength={LIMITES_VENTA.busquedaMax}
        onChange={(e) => escribir(e.target.value)}
        placeholder="iPhone 13, funda, cable…"
      />
      {children}
    </form>
  );
}
