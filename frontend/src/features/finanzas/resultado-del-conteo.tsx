import { fraseDe, resultadoDe } from "./conteo";

/** "Está justo", "Sobran $ 200,00" en verde o "Faltan $ 500,00" en rojo: el color nunca dice algo que no digan las palabras. */
export function ResultadoDelConteo({ diferencia, cuando }: { diferencia: number; cuando?: "ahora" | "antes" }) {
  return (
    <span className="caja-dif" data-resultado={resultadoDe(diferencia)}>
      {fraseDe(diferencia, cuando)}
    </span>
  );
}
