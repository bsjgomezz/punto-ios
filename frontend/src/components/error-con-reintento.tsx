/** Un pedido que falló: qué pasó y el botón para volver a pedirlo. */
export function ErrorConReintento({ mensaje, onReintentar }: { mensaje: string; onReintentar: () => void }) {
  return (
    <div className="form-error" role="alert">
      <p>{mensaje}</p>
      <button type="button" className="btn btn-quiet" onClick={onReintentar}>
        Reintentar
      </button>
    </div>
  );
}
