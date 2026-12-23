/** Botones de una sola elección (aria-pressed), de 44 px de alto. Si no entran en un renglón, pasan al siguiente. */
export function Opciones<T extends string>({
  etiqueta,
  opciones,
  elegida,
  onElegir,
}: {
  etiqueta: string;
  opciones: readonly { id: T; label: string }[];
  elegida: T;
  onElegir: (id: T) => void;
}) {
  return (
    <div className="ven-opciones" role="group" aria-label={etiqueta}>
      {opciones.map((o) => (
        <button
          key={o.id}
          type="button"
          className="ven-opcion"
          aria-pressed={o.id === elegida}
          onClick={() => onElegir(o.id)}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}
