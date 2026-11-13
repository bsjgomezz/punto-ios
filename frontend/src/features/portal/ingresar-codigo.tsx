"use client";

import { useState, type FormEvent } from "react";
import { useRouter } from "next/navigation";

/** Formulario para llegar al portal con el código a mano. El formato lo valida el backend. */
export function IngresarCodigo() {
  const router = useRouter();
  const [codigo, setCodigo] = useState("");
  const [error, setError] = useState<string | null>(null);

  function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const limpio = codigo.trim();
    if (!limpio) {
      setError("Ingresá el código que te enviamos.");
      return;
    }
    setError(null);
    router.push(`/seguimiento/${encodeURIComponent(limpio)}`);
  }

  return (
    <form className="client-form" onSubmit={enviar} noValidate>
      <h2 className="client-form-title">Ingresá tu código de seguimiento</h2>
      <div className="field">
        <label htmlFor="codigo-seguimiento">Código de seguimiento</label>
        <input
          id="codigo-seguimiento"
          name="codigo"
          type="text"
          autoComplete="off"
          autoCapitalize="characters"
          spellCheck={false}
          value={codigo}
          onChange={(e) => setCodigo(e.target.value)}
          aria-invalid={error ? true : undefined}
          aria-describedby={error ? "codigo-seguimiento-error" : undefined}
        />
      </div>
      {error ? (
        <p id="codigo-seguimiento-error" className="form-error" role="alert">
          {error}
        </p>
      ) : null}
      <div className="form-actions">
        <button type="submit" className="btn">
          Ver mis equipos
        </button>
      </div>
    </form>
  );
}
