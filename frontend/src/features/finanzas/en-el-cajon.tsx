import { formatearMonto } from "@/features/reparaciones/api";
import { cuandoFue } from "./conteo";
import type { Conocido, EfectivoLeido } from "./use-contar";

/** Cuánta plata tiene que haber y de dónde sale ese número. Con `conocido` null (cargando) no hay ningún número. */
export function EnElCajon({
  idTitulo,
  conocido,
  efectivo,
  leyendo,
  usuarioId,
}: {
  idTitulo: string;
  conocido: Conocido | null;
  /** null mientras se lee, o si no se pudo leer. */
  efectivo: EfectivoLeido | null;
  leyendo: boolean;
  usuarioId: string | null;
}) {
  if (conocido && conocido.ultimoId === null) {
    return (
      <div>
        <h2 id={idTitulo} className="caja-frase">
          Contá la plata que hay ahora para empezar.
        </h2>
        <p className="fin-texto">Desde ahí la app lleva la cuenta sola.</p>
      </div>
    );
  }
  const tieneQueHaber = conocido?.tieneQueHaber ?? 0;
  return (
    <div>
      {tieneQueHaber < 0 ? (
        <>
          <h2 id={idTitulo} className="caja-frase">
            La app tiene anotado que salió más de lo que entró.
          </h2>
          <p className="fin-texto">
            Son <span className="fin-nowrap">{formatearMonto(-tieneQueHaber)}</span> de más. Puede faltar cargar un cobro. Si no,
            contá la plata y seguimos desde ahí.
          </p>
        </>
      ) : (
        <>
          <h2 id={idTitulo} className="caja-etiqueta">
            En el cajón tiene que haber
          </h2>
          <p className="caja-cifra">
            {conocido ? formatearMonto(tieneQueHaber) : <span className="caja-calculando">Calculando…</span>}
          </p>
        </>
      )}
      {(efectivo || leyendo) && (
        <p className="caja-origen" aria-busy={leyendo}>
          {efectivo ? <DeDondeSale efectivo={efectivo} usuarioId={usuarioId} /> : "…"}
        </p>
      )}
    </div>
  );
}

/**
 * "Contaste $A el lunes a las 20:10. Desde ahí entraron $B y salieron $C." Con movimientos que no puede ver, esa resta no da lo
 * que tiene que haber: se dice solo cuánto se contó, y el aviso va con los movimientos.
 */
function DeDondeSale({ efectivo, usuarioId }: { efectivo: EfectivoLeido; usuarioId: string | null }) {
  const { ultimoConteo: ultimo, entro, salio, hoy } = efectivo;
  if (!ultimo) return null;
  const quien = ultimo.usuarioId === usuarioId ? "Contaste" : `${ultimo.usuarioNombre ?? "Otra persona"} contó`;
  const contaste = (
    <>
      {quien} <Monto valor={ultimo.contado} /> {cuandoFue(ultimo.fecha, hoy)}.
    </>
  );
  if (efectivo.hayMovimientosOcultos) return contaste;
  return (
    <>
      {contaste} Desde ahí{" "}
      {entro > 0 && (
        <>
          entraron <Monto valor={entro} />
        </>
      )}
      {entro > 0 && salio > 0 && " y "}
      {salio > 0 && (
        <>
          salieron <Monto valor={salio} />
        </>
      )}
      {!(entro > 0) && !(salio > 0) && "no entró ni salió nada"}.
    </>
  );
}

const Monto = ({ valor }: { valor: number }) => <strong className="fin-nowrap">{formatearMonto(valor)}</strong>;
