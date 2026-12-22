/** Dice en palabras qué parte de la lista se está viendo al llegar desde "Para hacer hoy", con el botón para ver todo. */
export function AvisoDeFiltro({ texto, verTodo, onVerTodo }: { texto: string; verTodo: string; onVerTodo: () => void }) {
  return (
    <div className="aviso-filtro">
      <p>{texto}</p>
      <button type="button" className="btn btn-quiet" onClick={onVerTodo}>
        {verTodo}
      </button>
    </div>
  );
}
