"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { BackLink } from "@/components/back-link";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import { ApiError } from "@/lib/api/client";
import { useAlSalir, useAlSalirUnaVez } from "@/lib/pantalla-conservada";
import {
  buscarClientes,
  listarCuentasWeb,
  nombreDeCuentaWeb,
  obtenerCuentaWeb,
  type Cliente,
  type CuentaWeb,
  type Pagina,
} from "./api";
import { DialogoVincularCuenta } from "./dialogo-vincular-cuenta";
import { NuevoClienteForm } from "./nuevo-cliente-form";
import { Marca } from "@/components/marca";

type Resultado =
  | { clave: string; kind: "listo"; pagina: Pagina<Cliente> }
  | { clave: string; kind: "sinPermiso" }
  | { clave: string; kind: "error" };

/** Cuentas web sin ficha; si falla (o el rol no las puede ver) la sección no se muestra. */
type ResultadoCuentas = { clave: string; pagina: Pagina<CuentaWeb> | null };

export function ClientesPage() {
  const { user } = useAuth();
  const router = useRouter();
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeCrear = permisos.includes("clientes.crear");
  const puedeVincular = permisos.includes("clientes.editar");
  const puedeAnular = permisos.includes("clientes.anular");

  const [texto, setTexto] = useState("");
  const [consulta, setConsulta] = useState({ q: "", page: 1 });
  const [recarga, setRecarga] = useState(0);
  const [resultado, setResultado] = useState<Resultado | null>(null);
  const [creando, setCreando] = useState(false);
  const [guardado, setGuardado] = useState<{ texto: string; id: string } | null>(null);

  const [paginaCuentas, setPaginaCuentas] = useState(1);
  const [cuentas, setCuentas] = useState<ResultadoCuentas | null>(null);
  /** Cuenta web de la que se está creando la ficha (formulario precargado). */
  const [creandoDesde, setCreandoDesde] = useState<CuentaWeb | null>(null);
  const [abriendoCuentaId, setAbriendoCuentaId] = useState<string | null>(null);
  const [vinculando, setVinculando] = useState<CuentaWeb | null>(null);
  const [errorCuentas, setErrorCuentas] = useState<string | null>(null);
  const zonaFormulario = useRef<HTMLDivElement>(null);
  const alSalir = useAlSalirUnaVez();
  useAlSalir(() => setGuardado(null));

  const clave = `${consulta.q}|${consulta.page}|${recarga}`;
  const cargando = resultado?.clave !== clave;
  const claveCuentas = `${consulta.q}|${paginaCuentas}|${recarga}`;

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => buscarClientes(token, consulta, controller.signal))
      .then((pagina) => setResultado({ clave, kind: "listo", pagina }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setResultado({ clave, kind: error instanceof ApiError && error.status === 403 ? "sinPermiso" : "error" });
      });

    return () => controller.abort();
  }, [user, consulta, clave]);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((token) => listarCuentasWeb(token, { buscar: consulta.q, page: paginaCuentas }, controller.signal))
      .then((pagina) => setCuentas({ clave: claveCuentas, pagina }))
      .catch(() => {
        if (!controller.signal.aborted) setCuentas({ clave: claveCuentas, pagina: null });
      });

    return () => controller.abort();
  }, [user, consulta.q, paginaCuentas, claveCuentas]);

  // Al abrir "Crear ficha" desde una cuenta (más abajo en la página), el formulario queda a la vista.
  useEffect(() => {
    if (!creandoDesde) return;
    zonaFormulario.current?.scrollIntoView?.({ block: "start" });
    zonaFormulario.current?.querySelector<HTMLElement>("input")?.focus();
  }, [creandoDesde]);

  function buscar(evento: FormEvent) {
    evento.preventDefault();
    setConsulta({ q: texto, page: 1 });
    setPaginaCuentas(1);
  }

  function limpiar() {
    setTexto("");
    setConsulta({ q: "", page: 1 });
    setPaginaCuentas(1);
  }

  function alCrear(cliente: Cliente) {
    setCreando(false);
    setGuardado({ texto: `Cliente guardado: ${cliente.apellido}, ${cliente.nombre}.`, id: cliente.id });
    setRecarga((n) => n + 1);
  }

  async function crearFichaDesde(cuenta: CuentaWeb) {
    if (!user) return;
    setErrorCuentas(null);
    setGuardado(null);
    setAbriendoCuentaId(cuenta.id);
    try {
      const token = await user.getIdToken();
      const completa = await obtenerCuentaWeb(token, cuenta.id);
      setCreando(false);
      setVinculando(null);
      setCreandoDesde(completa);
    } catch (error) {
      setErrorCuentas(
        error instanceof ApiError && error.problem?.title
          ? error.problem.title
          : "No se pudo abrir la cuenta web. Verificá la conexión e intentá de nuevo.",
      );
    } finally {
      setAbriendoCuentaId(null);
    }
  }

  /** Se creó o se eligió una ficha: se va a ella y, al volver, el formulario ya no está. */
  function irALaFicha(id: string) {
    alSalir(() => {
      setCreando(false);
      setCreandoDesde(null);
    });
    router.push(`/clientes/${id}`);
  }

  function alVincular(cuenta: CuentaWeb, ficha: Cliente) {
    setVinculando(null);
    setGuardado({ texto: `Cuenta ${cuenta.email} unida con la ficha de ${ficha.apellido}, ${ficha.nombre}.`, id: ficha.id });
    setRecarga((n) => n + 1);
  }

  const pagina = resultado?.kind === "listo" ? resultado.pagina : null;
  const listaCuentas = cuentas?.pagina ?? null;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/panel">Volver al panel</BackLink>
      <h1 className="page-title">Clientes</h1>

      <div className="toolbar">
        <form className="search" role="search" onSubmit={buscar}>
          <label htmlFor="busqueda" className="sr-only">
            Buscar clientes
          </label>
          <input
            id="busqueda"
            type="search"
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            placeholder="Nombre, apellido, email o teléfono"
          />
          <button type="submit" className="btn btn-quiet">
            Buscar
          </button>
          {consulta.q && (
            <button type="button" className="btn btn-quiet" onClick={limpiar}>
              Quitar filtro
            </button>
          )}
        </form>

        {puedeCrear && !creando && (
          <button
            type="button"
            className="btn"
            onClick={() => {
              setGuardado(null);
              setCreandoDesde(null);
              setCreando(true);
            }}
          >
            Nuevo cliente
          </button>
        )}
      </div>

      {guardado && (
        <p className="identity" data-state="ok" role="status">
          {guardado.texto} <EnlaceEnTexto href={`/clientes/${guardado.id}`}>Ver ficha</EnlaceEnTexto>
        </p>
      )}

      <div ref={zonaFormulario}>
        {creando && (
          <NuevoClienteForm
            puedeAnular={puedeAnular}
            onCreado={alCrear}
            onFichaElegida={(ficha) => irALaFicha(ficha.id)}
            onCancelar={() => setCreando(false)}
          />
        )}
        {creandoDesde && (
          <NuevoClienteForm
            key={creandoDesde.id}
            cuentaWeb={creandoDesde}
            puedeAnular={puedeAnular}
            onCreado={(cliente) => irALaFicha(cliente.id)}
            onFichaElegida={(ficha) => irALaFicha(ficha.id)}
            onCancelar={() => setCreandoDesde(null)}
          />
        )}
      </div>

      {resultado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver clientes.
        </p>
      )}
      {resultado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la lista. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}

      {pagina && (
        <>
          <p className="list-count" role="status">
            {pagina.totalCount === 0
              ? consulta.q
                ? "Ningún cliente coincide con la búsqueda."
                : "Todavía no hay clientes cargados."
              : `${pagina.totalCount} ${pagina.totalCount === 1 ? "cliente" : "clientes"}`}
          </p>

          <ul className="client-list" aria-busy={cargando}>
            {pagina.items.map((c) => (
              <li key={c.id} className="client-row">
                <Link className="client-name" href={`/clientes/${c.id}`}>
                  {c.apellido}, {c.nombre}
                </Link>
                <span className="client-phone">{c.telefono}</span>
                {c.email && <span className="client-meta">{c.email}</span>}
                {c.cuentaWeb && (
                  <span className="client-meta">
                    <span className="estado-chip orden-etiqueta">Cuenta web</span>
                  </span>
                )}
              </li>
            ))}
          </ul>

          {pagina.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de clientes">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page <= 1 || cargando}
                onClick={() => setConsulta((c) => ({ ...c, page: c.page - 1 }))}
              >
                Anterior
              </button>
              <span>
                Página {pagina.page} de {pagina.totalPages}
              </span>
              <button
                type="button"
                className="btn btn-quiet"
                disabled={pagina.page >= pagina.totalPages || cargando}
                onClick={() => setConsulta((c) => ({ ...c, page: c.page + 1 }))}
              >
                Siguiente
              </button>
            </nav>
          )}
        </>
      )}

      {!resultado && (
        <p className="gate-message" role="status">
          Cargando clientes…
        </p>
      )}

      {listaCuentas && listaCuentas.items.length > 0 && (
        <section className="client-form cuentas-web" aria-labelledby="cuentas-web-titulo">
          <h2 id="cuentas-web-titulo" className="client-form-title">
            Cuentas web sin ficha
          </h2>
          <p className="usuarios-ayuda">Personas que se registraron en la web y todavía no tienen ficha en el local.</p>

          {errorCuentas && (
            <p className="form-error" role="alert">
              {errorCuentas}
            </p>
          )}

          <ul className="client-list" aria-busy={cuentas?.clave !== claveCuentas}>
            {listaCuentas.items.map((cuenta) => (
              <li key={cuenta.id} className="client-row">
                <span className="client-name">{nombreDeCuentaWeb(cuenta)}</span>
                <span className="client-phone">{cuenta.telefono ?? ""}</span>
                <span className="client-meta">{cuenta.email}</span>
                {cuenta.localidad && <span className="client-meta">{cuenta.localidad}</span>}
                {(puedeCrear || puedeVincular) && (
                  <div className="usuarios-controles">
                    {puedeCrear && (
                      <button
                        type="button"
                        className="btn btn-quiet btn-small"
                        disabled={abriendoCuentaId !== null}
                        onClick={() => void crearFichaDesde(cuenta)}
                      >
                        Crear ficha
                      </button>
                    )}
                    {puedeVincular && (
                      <button
                        type="button"
                        className="btn btn-quiet btn-small"
                        onClick={() => {
                          setErrorCuentas(null);
                          setVinculando(cuenta);
                        }}
                      >
                        Vincular con una ficha
                      </button>
                    )}
                  </div>
                )}
                {vinculando?.id === cuenta.id && (
                  <div className="cuenta-web-dialogo">
                    <DialogoVincularCuenta
                      cuenta={cuenta}
                      onVinculada={(ficha) => alVincular(cuenta, ficha)}
                      onCerrar={() => setVinculando(null)}
                    />
                  </div>
                )}
              </li>
            ))}
          </ul>

          {listaCuentas.totalPages > 1 && (
            <nav className="pager" aria-label="Páginas de cuentas web">
              <button
                type="button"
                className="btn btn-quiet"
                disabled={listaCuentas.page <= 1}
                onClick={() => setPaginaCuentas((n) => n - 1)}
              >
                Anterior
              </button>
              <span>
                Página {listaCuentas.page} de {listaCuentas.totalPages}
              </span>
              <button
                type="button"
                className="btn btn-quiet"
                disabled={listaCuentas.page >= listaCuentas.totalPages}
                onClick={() => setPaginaCuentas((n) => n + 1)}
              >
                Siguiente
              </button>
            </nav>
          )}
        </section>
      )}
    </main>
  );
}
