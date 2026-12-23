"use client";

import { useCallback, useState } from "react";
import { ErrorConReintento } from "@/components/error-con-reintento";
import { hoyEnArgentina } from "@/features/compras/api";
import { formatearMonto } from "@/features/reparaciones/api";
import { listarConteos, type Conteo } from "./api";
import { conMayuscula, cuandoFue } from "./conteo";
import { ResultadoDelConteo } from "./resultado-del-conteo";
import { usePedido } from "./use-pedido";

const ERROR = "No se pudieron cargar las cuentas anteriores. Revisá la conexión e intentá de nuevo.";

/** Las veces que se contó la plata, plegadas: se piden al abrir. Con otro `guardadas` hay una nueva, y se ve desde la primera. */
export function CuentasAnteriores({ guardadas }: { guardadas: number }) {
  const [abierto, setAbierto] = useState(false);
  const [elegida, setElegida] = useState({ guardadas, page: 1 });
  const page = elegida.guardadas === guardadas ? elegida.page : 1;
  const pedir = useCallback(
    async (token: string, signal: AbortSignal) => ({ ...(await listarConteos(token, page, signal)), hoy: hoyEnArgentina() }),
    [page],
  );
  const cuentas = usePedido(abierto ? `${guardadas}|${page}` : null, pedir, ERROR);
  const error = cuentas.error ?? (cuentas.sinPermiso ? "Tu rol no permite ver las cuentas anteriores." : null);
  const paginas = cuentas.ultimos?.totalPages ?? 1;
  const irA = (nueva: number) => {
    if (nueva >= 1 && nueva <= paginas) setElegida({ guardadas, page: nueva });
  };

  return (
    <details className="fin-bloque plata-detalle" onToggle={(e) => setAbierto(e.currentTarget.open)}>
      <summary>
        <h2>Cuentas anteriores</h2>
        <span>Cuánto había cada vez que se contó la plata</span>
      </summary>
      <div className="caja-cuentas" aria-busy={cuentas.cargando}>
        {error ? (
          <ErrorConReintento mensaje={error} onReintentar={cuentas.reintentar} />
        ) : cuentas.datos ? (
          <ul className="plata-origenes">
            {cuentas.datos.items.map((c) => (
              <Fila key={c.id} conteo={c} hoy={cuentas.datos!.hoy} />
            ))}
          </ul>
        ) : (
          <p className="fin-texto" role="status">
            Cargando…
          </p>
        )}
        {paginas > 1 && (
          // En la punta se apagan con aria-disabled: el foco del teclado no se pierde al llegar.
          <nav className="pager" aria-label="Páginas de cuentas anteriores">
            <button type="button" className="btn btn-quiet ven-vecino" aria-disabled={page <= 1 || undefined} onClick={() => irA(page - 1)}>
              Anterior
            </button>
            <span>
              Página {page} de {paginas}
            </span>
            <button type="button" className="btn btn-quiet ven-vecino" aria-disabled={page >= paginas || undefined} onClick={() => irA(page + 1)}>
              Siguiente
            </button>
          </nav>
        )}
      </div>
    </details>
  );
}

function Fila({ conteo: c, hoy }: { conteo: Conteo; hoy: string }) {
  return (
    <li>
      <span className="plata-origen-nombre">{conMayuscula(cuandoFue(c.fecha, hoy))} </span>
      <span className="plata-origen-dejo">
        <span className="caja-habia">Había </span>
        {formatearMonto(c.contado)}{" "}
      </span>
      <span className="caja-detalle">{c.usuarioNombre && `${c.usuarioNombre} `}</span>
      <span className="caja-como">{c.esInicial ? "Para empezar" : <ResultadoDelConteo diferencia={c.diferencia} cuando="antes" />} </span>
      {c.nota && <span className="caja-nota">Nota: {c.nota}</span>}
    </li>
  );
}
