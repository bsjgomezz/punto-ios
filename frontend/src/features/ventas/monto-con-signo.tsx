import { formatearMonto } from "@/features/reparaciones/api";

/**
 * Un monto que puede ser negativo. A la vista lleva el signo menos y otra tinta; para el lector de pantalla, la palabra
 * "menos" (el signo suele saltearse). Con `mas`, los positivos llevan "+".
 */
export function MontoConSigno({ valor, mas = false }: { valor: number; mas?: boolean }) {
  const signo = valor < 0 ? "−" : mas && valor > 0 ? "+" : null;
  return (
    <span className="ven-monto" data-negativo={valor < 0 || undefined}>
      {signo && (
        <span className="ven-signo" aria-hidden="true">
          {signo}{" "}
        </span>
      )}
      {valor < 0 && <span className="sr-only">menos </span>}
      {formatearMonto(Math.abs(valor))}
    </span>
  );
}
