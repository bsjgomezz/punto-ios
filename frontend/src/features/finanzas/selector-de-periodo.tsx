import { Opciones } from "@/components/opciones";
import { PERIODOS, type Periodo, type Rango } from "./periodo";

/** El período de toda la pantalla. Con "Elegir fechas" aparecen las dos fechas y, si no sirven, el motivo. */
export function SelectorDePeriodo({
  periodo,
  fechas,
  error,
  onElegir,
  onCambiarFecha,
}: {
  periodo: Periodo;
  fechas: Rango;
  error: string | null;
  onElegir: (periodo: Periodo) => void;
  onCambiarFecha: (cual: keyof Rango, dia: string) => void;
}) {
  return (
    <>
      <div className="plata-periodo">
        <Opciones etiqueta="Período" opciones={PERIODOS} elegida={periodo} onElegir={onElegir} />
        {periodo === "personalizado" && (
          <div className="ven-fechas">
            {(["desde", "hasta"] as const).map((cual) => (
              <div className="field" key={cual}>
                <label htmlFor={`plata-${cual}`}>{cual === "desde" ? "Desde" : "Hasta"}</label>
                <input
                  id={`plata-${cual}`}
                  type="date"
                  value={fechas[cual]}
                  aria-invalid={error !== null || undefined}
                  aria-describedby={error ? "plata-error-fechas" : undefined}
                  onChange={(e) => onCambiarFecha(cual, e.target.value)}
                />
              </div>
            ))}
          </div>
        )}
      </div>
      {error && (
        <p id="plata-error-fechas" className="form-error" role="alert">
          {error}
        </p>
      )}
    </>
  );
}
