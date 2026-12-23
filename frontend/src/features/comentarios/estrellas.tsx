import { useId, type Ref } from "react";
import { ESTRELLAS, nombreDeEstrellas } from "./textos";

function Estrella({ llena }: { llena: boolean }) {
  return (
    <svg className="com-estrella" data-llena={llena || undefined} viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      <path d="m12 3.6 2.55 5.17 5.7.83-4.12 4.02.97 5.68L12 16.62 6.9 19.3l.97-5.68L3.75 9.6l5.7-.83L12 3.6Z" />
    </svg>
  );
}

/** Las estrellas de un comentario, para leer. */
export function Estrellas({ cantidad }: { cantidad: number }) {
  return (
    <span className="com-estrellas" role="img" aria-label={nombreDeEstrellas(cantidad)}>
      {ESTRELLAS.map((n) => (
        <Estrella key={n} llena={n <= cantidad} />
      ))}
    </span>
  );
}

/** Las estrellas para elegir: un grupo de radios del navegador (teclado y lector de pantalla) con forma de estrellas. */
export function ElegirEstrellas({
  valor,
  onElegir,
  error,
  primera,
}: {
  /** 0 = todavía no eligió. */
  valor: number;
  onElegir: (cantidad: number) => void;
  error: string | null;
  /** El primer radio, para llevarle el foco. */
  primera: Ref<HTMLInputElement>;
}) {
  const id = useId();
  return (
    <fieldset
      className="com-elegir"
      role="radiogroup"
      aria-required="true"
      aria-invalid={error ? true : undefined}
      aria-describedby={error ? `${id}-error` : undefined}
    >
      <legend>¿Cuántas estrellas nos das?</legend>
      <div className="com-elegir-pasos">
        {ESTRELLAS.map((n) => (
          <label key={n} className="com-elegir-paso">
            <input
              ref={n === 1 ? primera : undefined}
              type="radio"
              name={id}
              value={n}
              checked={valor === n}
              onChange={() => onElegir(n)}
            />
            <Estrella llena={n <= valor} />
            <span className="sr-only">{nombreDeEstrellas(n)}</span>
          </label>
        ))}
        {valor > 0 && (
          <span className="com-elegir-valor" aria-hidden="true">
            {valor} de 5
          </span>
        )}
      </div>
      {error && (
        <p id={`${id}-error`} className="com-error">
          {error}
        </p>
      )}
    </fieldset>
  );
}
