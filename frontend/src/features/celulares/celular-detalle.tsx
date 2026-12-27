"use client";

import { SeccionTesteo } from "@/features/testeo/seccion-testeo";
import { useSearchParams } from "next/navigation";
import { type PointerEvent as EventoDePuntero, useEffect, useRef, useState } from "react";
import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { VolverDeLaFicha } from "@/features/mostrador/volver-de-la-ficha";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { CambioDeCampo, RegistroHistorial } from "@/features/clientes/api";
import { PERMISO_DEFINIR_PRECIOS, PERMISO_DESHACER_ENTREGAS } from "@/features/auth/permisos";
import { deshacerVentaDeCelular } from "@/features/entregas/api";
import { DeshacerEntrega } from "@/features/entregas/deshacer-entrega";
import { FALTA_EL_PRECIO } from "@/features/precios/reglas";
import { formatearMonto, nombreDeMetodoDePago } from "@/features/reparaciones/api";
import { ApiError } from "@/lib/api/client";
import { errorSinTapar, useAlSalir } from "@/lib/pantalla-conservada";
import {
  MAXIMO_FOTOS,
  actualizarCelular,
  cambiarEstadoDeCelular,
  historialDeCelular,
  nombreDeAccesorio,
  nombreDeEstadoCelular,
  nombreDeEstadoFisico,
  nombreDeFormaDePagoDelCosto,
  obtenerCelular,
  ordenarFotosDeCelular,
  quitarFotoDeCelular,
  revelarImeiDeCelular,
  subirFotoDeCelular,
  type Celular,
  type FotoCelular,
} from "./api";
import { AvisoVentaCaida } from "./aviso-venta-caida";
import { CelularForm } from "./celular-form";
import { CostosDelCelular } from "./costos-celular";
import { MiniaturaCelular } from "./miniatura-celular";
import { casilleroMasCercano, moverElemento, superaUmbral } from "./orden-de-fotos";
import { ReservaYVenta } from "./reserva-y-venta";
import { errorDeReserva, type Venta } from "./reservas-api";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/** Arrastre de una foto en curso: cuál, de qué posición salió y a cuál va (la que se ve mientras se arrastra). */
type Arrastre = { fotoId: string; desde: number; hasta: number };

/** Lo que hace falta durante un arrastre, fuera del estado de React (lo leen las escuchas de la ventana). */
type InicioDeArrastre = Arrastre & { x: number; y: number; pointerId: number; activo: boolean; fotos: FotoCelular[] };

type Datos =
  | { kind: "listo"; celular: Celular; historial: RegistroHistorial[]; ahora: number }
  | { kind: "noEncontrado" }
  | { kind: "sinPermiso" }
  | { kind: "error" };

const ETIQUETAS: Record<string, string> = {
  marca: "Marca",
  modelo: "Modelo",
  almacenamiento: "Almacenamiento",
  color: "Color",
  estado_fisico: "Estado físico",
  salud_bateria: "Salud de batería",
  imei: "IMEI",
  defectos: "Defectos",
  accesorios: "Accesorios",
  otros_accesorios: "Otros accesorios",
  precio_venta: "Precio de venta",
  costo_compra: "Costo de compra",
  forma_de_pago: "Cómo se pagó",
  monto_pagado: "Plata puesta",
  arreglo: "Arreglo",
  motivo: "Motivo",
  monto_devuelto: "Monto devuelto",
  costo_total: "Costo total",
  ganancia: "Ganancia",
};

const ACCIONES: Record<string, string> = {
  testeo_completado: "Testeo del equipo",
  creado: "Celular cargado",
  editado: "Datos editados",
  imei_consultado: "IMEI completo consultado",
  foto_agregada: "Foto agregada",
  foto_eliminada: "Foto quitada",
  fotos_reordenadas: "Fotos reordenadas",
  costo_compra_cambiado: "Costo de compra cambiado",
  pago_de_costo_cambiado: "Pago del costo cambiado",
  gasto_agregado: "Gasto agregado",
  gasto_eliminado: "Gasto quitado",
  ganancia_recalculada: "Ganancia recalculada",
  reservado: "Reservado",
  reserva_extendida: "Reserva extendida",
  reserva_cancelada: "Reserva cancelada",
  reserva_vencida: "Reserva vencida",
  sena_devuelta: "Seña devuelta",
  sena_retenida: "Seña retenida",
  vendido: "Vendido",
  venta_anulada: "Venta anulada",
};

/** Acciones con cambios campo por campo (anterior → nuevo) que se muestran en el historial. */
const ACCIONES_CON_CAMBIOS = new Set(["editado", "costo_compra_cambiado", "pago_de_costo_cambiado", "ganancia_recalculada"]);

/** De una venta anulada: por qué y cuánta plata volvió (lo demás son datos internos). */
const CAMPOS_DE_VENTA_ANULADA = new Set(["motivo", "monto_devuelto"]);

const CAMPOS_DE_MONTO = new Set(["monto_devuelto", "precio_venta", "costo_compra", "monto_pagado", "costo_total", "ganancia"]);

/** Montos del historial: vienen con punto decimal ("450000.00") y se muestran en pesos. */
function montoDeHistorial(valor: string): string {
  const monto = Number(valor);
  return valor.trim() !== "" && Number.isFinite(monto) ? formatearMonto(monto) : valor;
}

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

/** Valor de un campo del historial tal como se lee en pantalla (códigos → nombres). */
function valorDeCampo(campo: string, valor: string | null): string {
  if (valor === null) return "vacío";
  if (campo === "estado_fisico") return nombreDeEstadoFisico(valor);
  if (campo === "salud_bateria") return `${valor} %`;
  if (campo === "forma_de_pago") return nombreDeFormaDePagoDelCosto(valor);
  if (campo === "accesorios") return valor.split(", ").map(nombreDeAccesorio).join(", ");
  if (CAMPOS_DE_MONTO.has(campo)) return montoDeHistorial(valor);
  return valor;
}

/** Gasto agregado o quitado: "concepto — monto". Sin el permiso de costos el backend no manda los valores. */
function detalleDeGasto(registro: RegistroHistorial): string | null {
  const concepto = registro.cambios.find((c) => c.campo === "concepto");
  const monto = registro.cambios.find((c) => c.campo === "monto");
  const texto = concepto?.nuevo ?? concepto?.anterior;
  const valor = monto?.nuevo ?? monto?.anterior;
  if (!texto || !valor) return null;
  return `${texto} — ${montoDeHistorial(valor)}`;
}

/** Qué pasa al deshacer la venta de un celular vendido desde su ficha. */
function AlDeshacerLaVenta({ venta }: { venta: Venta }) {
  const medio = venta.metodoPagoSaldo ? ` (${nombreDeMetodoDePago(venta.metodoPagoSaldo)})` : "";
  return (
    <>
      <li>
        {venta.saldo > 0
          ? `Los ${formatearMonto(venta.saldo)} que cobraste${medio} salen de la cuenta, con la fecha de hoy.`
          : "Al vender no se había cobrado saldo: la plata no cambia."}
      </li>
      <li>
        {venta.senaAplicada > 0
          ? `El celular vuelve a quedar reservado${venta.cliente ? ` para ${venta.cliente.nombre}` : ""}, con su seña de ${formatearMonto(venta.senaAplicada)}.`
          : "El celular queda oculto, fuera de la tienda, hasta que lo vuelvas a publicar."}
      </li>
      {venta.garantia !== "sin_garantia" && <li>La garantía queda anulada.</li>}
      <li>Al cliente no se le avisa.</li>
    </>
  );
}

function TituloDeRegistro({ registro }: { registro: RegistroHistorial }) {
  if (registro.accion === "estado_cambiado") {
    const cambio = registro.cambios.find((c) => c.campo === "estado");
    return (
      <strong>
        Estado: {cambio?.anterior ? nombreDeEstadoCelular(cambio.anterior) : "—"} →{" "}
        {cambio?.nuevo ? nombreDeEstadoCelular(cambio.nuevo) : "—"}
      </strong>
    );
  }
  return <strong>{ACCIONES[registro.accion] ?? registro.accion}</strong>;
}

/** Texto del botón de cada transición manual permitida. */
function etiquetaDeTransicion(desde: string, hacia: string): string {
  if (hacia === "disponible") return desde === "oculto" ? "Volver a publicar" : "Publicar";
  if (hacia === "oculto") return "Ocultar";
  if (hacia === "archivado") return "Archivar";
  if (hacia === "borrador") return desde === "archivado" ? "Restaurar" : "Pasar a borrador";
  return nombreDeEstadoCelular(hacia);
}

function mensajeDeError(error: unknown, sinPermiso: string, porDefecto: string): string {
  if (error instanceof ApiError && error.status === 403) return sinPermiso;
  // Reservar y vender tienen su propia vía (sección "Reserva y venta"); el cambio de estado genérico no los acepta.
  const codigo = error instanceof ApiError ? error.problem?.codigo : undefined;
  if (codigo === "usar_reserva" || codigo === "usar_venta") return errorDeReserva(error, "").mensaje;
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return porDefecto;
}

/**
 * Ficha de un celular en venta: datos, IMEI (completo solo con permiso), fotos, estado, edición e historial. Con
 * `?editar=1` (el lápiz de la lista) se abre con el formulario de edición, si se puede editar.
 */
export function CelularDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);
  const me = useMe();
  const permisos = me.kind === "listo" ? me.me.permisos : [];
  const puedeGestionar = permisos.includes("celulares.gestionar");
  const puedeVerImei = permisos.includes("celulares.ver_imei");
  const puedeVerCostos = permisos.includes("celulares.ver_costos");
  const puedeVender = permisos.includes("celulares.vender");
  const puedeDefinirPrecio = permisos.includes(PERMISO_DEFINIR_PRECIOS);
  const puedeDeshacer = permisos.includes(PERMISO_DESHACER_ENTREGAS);
  const puedeUsarMostrador = permisos.includes("ventas_mostrador.registrar");
  const puedeVerPedidos = permisos.includes("pedidos.ver");

  const [recarga, setRecarga] = useState(0);
  const [datos, setDatos] = useState<Datos | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const parametros = useSearchParams();
  const editarPorDireccion = parametros.get("editar") === "1";
  // Desde Vender con un servidor anterior, que todavía no vende celulares ahí: se vende acá, como siempre.
  const venderAca = parametros.get("vender") === "1";
  const [edicionAbierta, setEdicionAbierta] = useState(false);
  const [mensaje, setMensaje] = useState<string | null>(null);
  useAlSalir(() => setMensaje(null));
  const [imei, setImei] = useState<string | null>(null);
  const [errorImei, setErrorImei] = useState<string | null>(null);
  const [cambiandoEstado, setCambiandoEstado] = useState(false);
  const [errorEstado, setErrorEstado] = useState<string | null>(null);
  const [subiendo, setSubiendo] = useState(false);
  const [errorFotos, setErrorFotos] = useState<string | null>(null);
  const [confirmandoQuitar, setConfirmandoQuitar] = useState<string | null>(null);
  const [quitando, setQuitando] = useState(false);
  // Orden que se muestra mientras se guarda uno nuevo (optimista); null = el que vino del backend.
  const [ordenOptimista, setOrdenOptimista] = useState<FotoCelular[] | null>(null);
  const [ordenando, setOrdenando] = useState(false);
  const [arrastre, setArrastre] = useState<Arrastre | null>(null);
  const inicioArrastre = useRef<InicioDeArrastre | null>(null);
  // Casilleros de la galería por posición: sus rectángulos dicen dónde caería la foto que se arrastra.
  const casilleros = useRef<(HTMLDivElement | null)[]>([]);
  const suprimirClic = useRef(false);
  const quitarEscuchas = useRef<(() => void) | null>(null);

  // Si la ficha se desmonta en medio de un arrastre, se sueltan las escuchas de la ventana.
  useEffect(() => () => quitarEscuchas.current?.(), []);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();

    user
      .getIdToken()
      .then((t) => {
        setToken(t);
        return Promise.all([obtenerCelular(t, id, controller.signal), historialDeCelular(t, id, controller.signal)]);
      })
      .then(([celular, historial]) => setDatos({ kind: "listo", celular, historial: historial.items, ahora: Date.now() }))
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 404) setDatos({ kind: "noEncontrado" });
        else if (error instanceof ApiError && error.status === 403) setDatos({ kind: "sinPermiso" });
        else setDatos(errorSinTapar<Datos>({ kind: "error" }));
      });

    return () => controller.abort();
  }, [user, id, recarga]);

  const recargar = () => setRecarga((n) => n + 1);

  async function verImei() {
    if (!user) return;
    setErrorImei(null);
    try {
      const { imei: completo } = await revelarImeiDeCelular(await user.getIdToken(), id);
      setImei(completo);
      recargar(); // la consulta queda en el historial
    } catch (error) {
      setErrorImei(mensajeDeError(error, "Tu rol no permite ver el IMEI completo.", "No se pudo obtener el IMEI. Intentá de nuevo."));
    }
  }

  async function cambiarEstado(nuevoEstado: string) {
    if (!user) return;
    setErrorEstado(null);
    setMensaje(null);
    setCambiandoEstado(true);
    try {
      const actualizado = await cambiarEstadoDeCelular(await user.getIdToken(), id, nuevoEstado);
      setMensaje(`Estado actualizado: ${nombreDeEstadoCelular(actualizado.estado)}.`);
      recargar();
    } catch (error) {
      const sinPrecio = error instanceof ApiError && error.problem?.codigo === "celular_sin_precio";
      setErrorEstado(
        sinPrecio
          ? puedeDefinirPrecio
            ? 'Falta el precio de venta: tocá "Editar datos", cargá el precio y después publicalo.'
            : `${FALTA_EL_PRECIO} Después lo vas a poder publicar.`
          : mensajeDeError(error, "Tu rol no permite cambiar el estado del celular.", "No se pudo cambiar el estado. Intentá de nuevo."),
      );
    } finally {
      setCambiandoEstado(false);
    }
  }

  async function subirFotos(archivos: File[]) {
    if (archivos.length === 0 || !user) return;
    setErrorFotos(null);
    setSubiendo(true);
    try {
      const t = await user.getIdToken();
      for (const archivo of archivos) {
        await subirFotoDeCelular(t, id, archivo);
      }
    } catch (error) {
      setErrorFotos(mensajeDeError(error, "Tu rol no permite cargar fotos.", "No se pudo subir alguna foto. Probá de nuevo."));
    } finally {
      setSubiendo(false);
      recargar();
    }
  }

  async function quitarFoto(fotoId: string) {
    if (!user) return;
    setErrorFotos(null);
    setQuitando(true);
    try {
      await quitarFotoDeCelular(await user.getIdToken(), id, fotoId);
      setConfirmandoQuitar(null);
      recargar();
    } catch (error) {
      setErrorFotos(mensajeDeError(error, "Tu rol no permite quitar fotos.", "No se pudo quitar la foto. Intentá de nuevo."));
    } finally {
      setQuitando(false);
    }
  }

  /** Muestra el orden nuevo enseguida, lo guarda y, si el backend lo rechaza, vuelve al anterior con el error. */
  async function guardarOrden(nuevas: FotoCelular[]) {
    // Sin conexión no se guarda el orden (incluido el de arrastrar).
    if (!user || !puedeGuardar) return;
    setErrorFotos(null);
    setConfirmandoQuitar(null);
    setOrdenOptimista(nuevas);
    setOrdenando(true);
    try {
      const guardadas = await ordenarFotosDeCelular(
        await user.getIdToken(),
        id,
        nuevas.map((f) => f.id),
      );
      setDatos((actual) => (actual?.kind === "listo" ? { ...actual, celular: { ...actual.celular, fotos: guardadas } } : actual));
      recargar(); // el cambio queda en el historial
    } catch (error) {
      setErrorFotos(
        mensajeDeError(error, "Tu rol no permite ordenar las fotos.", "No se pudo guardar el orden de las fotos. Intentá de nuevo."),
      );
    } finally {
      setOrdenOptimista(null);
      setOrdenando(false);
    }
  }

  /**
   * Arrastre con Pointer Events (mouse, dedo o lápiz). Hasta que el puntero se mueve unos píxeles es un toque normal (abre
   * la foto); después la foto se ve en la posición donde caería y al soltar se guarda el orden. Las escuchas van en la
   * ventana porque, al reordenarse, el casillero cambia de lugar en el DOM y puede perder la captura del puntero.
   */
  function alApoyarFoto(e: EventoDePuntero<HTMLDivElement>, fotos: FotoCelular[], indice: number) {
    if (ordenando) return;
    if (e.pointerType === "mouse" && e.button !== 0) return;
    if (e.target instanceof Element && e.target.closest("button")) return;
    quitarEscuchas.current?.();
    inicioArrastre.current = {
      fotoId: fotos[indice].id,
      desde: indice,
      hasta: indice,
      x: e.clientX,
      y: e.clientY,
      pointerId: e.pointerId,
      activo: false,
      fotos,
    };

    const mover = (ev: PointerEvent) => {
      const inicio = inicioArrastre.current;
      if (!inicio || ev.pointerId !== inicio.pointerId) return;
      if (!inicio.activo) {
        if (!superaUmbral(inicio.x, inicio.y, ev.clientX, ev.clientY)) return;
        inicio.activo = true;
        setArrastre({ fotoId: inicio.fotoId, desde: inicio.desde, hasta: inicio.hasta });
      }
      ev.preventDefault();
      const rectangulos = casilleros.current.slice(0, inicio.fotos.length).map((el) => el?.getBoundingClientRect() ?? null);
      const hasta = casilleroMasCercano(ev.clientX, ev.clientY, rectangulos);
      if (hasta >= 0 && hasta !== inicio.hasta) {
        inicio.hasta = hasta;
        setArrastre({ fotoId: inicio.fotoId, desde: inicio.desde, hasta });
      }
    };
    const terminar = (ev: PointerEvent, guardar: boolean) => {
      const inicio = inicioArrastre.current;
      if (!inicio || ev.pointerId !== inicio.pointerId) return;
      quitarEscuchas.current?.();
      inicioArrastre.current = null;
      setArrastre(null);
      if (!inicio.activo) return;
      // El clic que llega después de soltar no tiene que abrir la foto.
      suprimirClic.current = true;
      window.setTimeout(() => {
        suprimirClic.current = false;
      }, 0);
      if (guardar && inicio.hasta !== inicio.desde) void guardarOrden(moverElemento(inicio.fotos, inicio.desde, inicio.hasta));
    };
    const soltar = (ev: PointerEvent) => terminar(ev, true);
    const cancelar = (ev: PointerEvent) => terminar(ev, false);

    window.addEventListener("pointermove", mover);
    window.addEventListener("pointerup", soltar);
    window.addEventListener("pointercancel", cancelar);
    quitarEscuchas.current = () => {
      window.removeEventListener("pointermove", mover);
      window.removeEventListener("pointerup", soltar);
      window.removeEventListener("pointercancel", cancelar);
      quitarEscuchas.current = null;
    };
  }

  function cerrarEdicion() {
    setEdicionAbierta(false);
    if (editarPorDireccion) window.history.replaceState(null, "", window.location.pathname);
  }

  function abrirEdicion() {
    setMensaje(null);
    setEdicionAbierta(true);
  }

  function alGuardar(actualizado: Celular) {
    cerrarEdicion();
    setErrorEstado(null);
    setImei(null);
    setMensaje(`Cambios guardados: ${actualizado.marca} ${actualizado.modelo}.`);
    recargar();
  }

  const celular = datos?.kind === "listo" ? datos.celular : null;
  const editando = edicionAbierta || (editarPorDireccion && puedeGestionar && (celular?.editable ?? false));
  const ventaCaida = celular?.ventaCaida ?? false;
  // La de un pedido se deshace desde el pedido, y la del mostrador se anula ahí.
  const venta = celular?.estado === "vendido" ? (celular.venta ?? null) : null;
  const ventaParaDeshacer = venta && !venta.pedido && !venta.ventaMostradorId ? venta : null;
  const historial = datos?.kind === "listo" ? datos.historial : [];
  const cantidadFotos = celular?.fotos.length ?? 0;
  const fotosVisibles = ordenOptimista ?? celular?.fotos ?? [];
  // Mientras se arrastra, la foto se ve en la posición donde caería.
  const fotosMostradas = arrastre ? moverElemento(fotosVisibles, arrastre.desde, arrastre.hasta) : fotosVisibles;
  // Ordenar las fotos: con celulares.gestionar y la ficha editable (mismo criterio que subirlas o quitarlas).
  const puedeOrdenarFotos = puedeGestionar && (celular?.editable ?? false);
  const puedeArrastrar = puedeOrdenarFotos && cantidadFotos > 1 && !ordenando;

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <VolverDeLaFicha href="/celulares">Volver a celulares</VolverDeLaFicha>

      {datos?.kind === "noEncontrado" && (
        <p className="form-error" role="alert">
          No se encontró el celular.
        </p>
      )}
      {datos?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver los celulares en venta.
        </p>
      )}
      {datos?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar el celular. Fijate si hay internet y si la compu del local está prendida, y probá de nuevo.
        </p>
      )}
      {!datos && (
        <p className="gate-message" role="status">
          Cargando celular…
        </p>
      )}

      {celular && (
        <>
          <div className="section-head">
            <h1 className="page-title">
              {celular.marca} {celular.modelo} {celular.almacenamiento}
            </h1>
            <span className="estado-chip" data-estado={celular.estado}>
              {nombreDeEstadoCelular(celular.estado)}
            </span>
          </div>

          {mensaje && (
            <p className="identity" data-state="ok" role="status">
              {mensaje}
            </p>
          )}

          {ventaCaida && (
            <AvisoVentaCaida
              celular={celular}
              puedeGestionar={puedeGestionar}
              ocupado={cambiandoEstado}
              error={errorEstado}
              onPublicar={() => void cambiarEstado("disponible")}
              editar={editando ? undefined : abrirEdicion}
            />
          )}

          {celular.ventaAnterior && celular.estado !== "vendido" && (
            <p className="aviso-destacado" role="note">
              Este IMEI ya se vendió antes, el {fecha(celular.ventaAnterior.vendidoEn)}.{" "}
              <EnlaceEnTexto href={`/celulares/${celular.ventaAnterior.celularId}`}>Ver la ficha de esa venta</EnlaceEnTexto>
            </p>
          )}

          {editando ? (
            <CelularForm
              titulo="Editar celular"
              etiquetaGuardar="Guardar cambios"
              inicial={celular}
              puedeDefinirPrecio={puedeDefinirPrecio}
              guardar={(t, d, nuevoImei) =>
                actualizarCelular(t, id, { ...d, actualizarImei: nuevoImei !== "", imei: nuevoImei || undefined })
              }
              onGuardado={alGuardar}
              onCancelar={cerrarEdicion}
            />
          ) : (
            <section aria-label="Datos del celular">
              <dl className="detail-list">
                <div>
                  <dt>Precio de venta</dt>
                  <dd>
                    {celular.precioVenta === null ? "Sin precio" : formatearMonto(celular.precioVenta)}
                    {celular.precioVenta === null && !puedeDefinirPrecio && <span className="aviso-fecha">{FALTA_EL_PRECIO}</span>}
                  </dd>
                </div>
                <div>
                  <dt>Color</dt>
                  <dd>{celular.color ?? "—"}</dd>
                </div>
                <div>
                  <dt>Estado físico</dt>
                  <dd>{nombreDeEstadoFisico(celular.estadoFisico)}</dd>
                </div>
                <div>
                  <dt>Salud de batería</dt>
                  <dd>{celular.saludBateria === null ? "—" : `${celular.saludBateria} %`}</dd>
                </div>
                <div>
                  <dt>IMEI</dt>
                  <dd>
                    <span className="device-imei">
                      <code aria-label={imei ? "IMEI completo" : "IMEI enmascarado"}>{imei ?? celular.imeiEnmascarado}</code>
                      {puedeVerImei &&
                        (imei ? (
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => setImei(null)}>
                            Ocultar
                          </button>
                        ) : (
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => void verImei()}>
                            Ver IMEI
                          </button>
                        ))}
                    </span>
                  </dd>
                </div>
                <div>
                  <dt>Defectos</dt>
                  <dd className="texto-largo">{celular.defectos ?? "—"}</dd>
                </div>
                <div>
                  <dt>Accesorios</dt>
                  <dd>
                    {[...celular.accesorios.map(nombreDeAccesorio), ...(celular.otrosAccesorios ? [celular.otrosAccesorios] : [])].join(
                      ", ",
                    ) || "Ninguno"}
                  </dd>
                </div>
                <div>
                  <dt>Cargado</dt>
                  <dd>{fecha(celular.creadoEn)}</dd>
                </div>
              </dl>
              {errorImei && (
                <p className="form-error" role="alert">
                  {errorImei}
                </p>
              )}
              {puedeGestionar &&
                (celular.editable ? (
                  <button
                    type="button"
                    className="btn"
                    onClick={abrirEdicion}
                  >
                    Editar datos
                  </button>
                ) : (
                  <p className="list-count">
                    Un celular en estado &quot;{nombreDeEstadoCelular(celular.estado)}&quot; no se puede editar.
                  </p>
                ))}
            </section>
          )}

          <section aria-label="Estado del celular" className="history">
            <h2 className="client-form-title">Estado</h2>
            {celular.estadosDisponibles.length === 0 ? (
              <p className="list-count">
                {nombreDeEstadoCelular(celular.estado)}: el estado lo maneja el sistema con las reservas y ventas.
              </p>
            ) : (
              puedeGestionar && (
                <div className="form-actions">
                  {/* Con la venta caída, "Volver a publicar" y su error están en el aviso de arriba. */}
                  {celular.estadosDisponibles.filter((hacia) => !(ventaCaida && hacia === "disponible")).map((hacia) => (
                    <button
                      key={hacia}
                      type="button"
                      className={hacia === "disponible" ? "btn" : "btn btn-quiet"}
                      disabled={cambiandoEstado || !puedeGuardar}
                      title={sinConexion}
                      onClick={() => void cambiarEstado(hacia)}
                    >
                      {etiquetaDeTransicion(celular.estado, hacia)}
                    </button>
                  ))}
                </div>
              )
            )}
            {celular.estado === "borrador" && cantidadFotos === 0 && (
              <p className="list-count">Para publicarlo hace falta al menos una foto.</p>
            )}
            {celular.estadosDisponibles.includes("disponible") && celular.precioVenta === null && (
              <p className="list-count">
                {puedeDefinirPrecio
                  ? "Para publicarlo hace falta el precio de venta."
                  : "Para publicarlo falta que Gestión ponga el precio."}
              </p>
            )}
            {errorEstado && !ventaCaida && (
              <p className="form-error" role="alert">
                {errorEstado}
              </p>
            )}
          </section>

          {datos?.kind === "listo" && (
            <ReservaYVenta
              celular={celular}
              ahora={datos.ahora}
              puedeVender={puedeVender}
              puedeDefinirPrecio={puedeDefinirPrecio}
              venderEnMostrador={puedeUsarMostrador && !venderAca}
              puedeVerCostos={puedeVerCostos}
              puedeVerPedidos={puedeVerPedidos}
              onHecho={(texto) => {
                setMensaje(texto);
                recargar();
              }}
              onRecargar={() => {
                setMensaje(null);
                recargar();
              }}
            />
          )}

          {puedeDeshacer && (
            <DeshacerEntrega
              que="venta"
              visto={ventaParaDeshacer?.vendidaEn ?? null}
              queVaAPasar={ventaParaDeshacer && <AlDeshacerLaVenta venta={ventaParaDeshacer} />}
              onEnviar={(t, d) => deshacerVentaDeCelular(t, id, d)}
              onHecha={(actualizado) => {
                setMensaje(null);
                setDatos((actual) => (actual?.kind === "listo" ? { ...actual, celular: actualizado, ahora: Date.now() } : actual));
                recargar(); // queda en el historial
                return actualizado.estado === "reservado"
                  ? "Venta deshecha: el celular quedó reservado otra vez, con su seña."
                  : "Venta deshecha: el celular quedó oculto, para volver a publicarlo.";
              }}
              onRecargar={recargar}
            />
          )}

          <section aria-label="Fotos del celular" className="history">
            <h2 className="client-form-title">Fotos</h2>
            <p className="list-count">
              {cantidadFotos} de {MAXIMO_FOTOS} fotos
              {puedeOrdenarFotos && cantidadFotos > 1
                ? " · arrastrá para ordenarlas; la primera es la foto principal"
                : cantidadFotos > 0
                  ? " · la primera es la foto principal"
                  : ""}
            </p>
            {cantidadFotos > 0 && token && (
              <div className="fotos-galeria">
                {fotosMostradas.map((foto, indice) => (
                  <div
                    key={foto.id}
                    ref={(el) => {
                      casilleros.current[indice] = el;
                    }}
                    className={[
                      "foto-casillero",
                      indice === 0 ? "foto-casillero-principal" : "",
                      arrastre?.fotoId === foto.id ? "foto-arrastrada" : "",
                    ]
                      .filter(Boolean)
                      .join(" ")}
                    data-ordenable={puedeArrastrar || undefined}
                    onPointerDown={puedeArrastrar ? (e) => alApoyarFoto(e, fotosVisibles, fotosVisibles.indexOf(foto)) : undefined}
                    onDragStart={puedeArrastrar ? (e) => e.preventDefault() : undefined}
                    onClickCapture={(e) => {
                      if (!suprimirClic.current) return;
                      suprimirClic.current = false;
                      e.preventDefault();
                      e.stopPropagation();
                    }}
                  >
                    {indice === 0 && <span className="foto-principal-badge">Foto principal</span>}
                    <MiniaturaCelular
                      token={token}
                      celularId={id}
                      fotoId={foto.id}
                      alt={indice === 0 ? "Portada del celular" : `Foto ${indice + 1} del celular`}
                      ampliable
                    />
                    {puedeOrdenarFotos && indice > 0 && (
                      <button
                        type="button"
                        className="btn btn-quiet btn-small"
                        disabled={ordenando || arrastre !== null || !puedeGuardar}
                        title={sinConexion}
                        onClick={() => void guardarOrden(moverElemento(fotosVisibles, fotosVisibles.indexOf(foto), 0))}
                        aria-label={`Hacer principal la foto ${indice + 1}`}
                      >
                        Hacer principal
                      </button>
                    )}
                    {puedeGestionar &&
                      celular.editable &&
                      (confirmandoQuitar === foto.id ? (
                        <>
                          <button
                            type="button"
                            className="btn btn-quiet btn-small"
                            disabled={quitando || !puedeGuardar}
                            title={sinConexion}
                            onClick={() => void quitarFoto(foto.id)}
                          >
                            Sí, quitar
                          </button>
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => setConfirmandoQuitar(null)}>
                            No
                          </button>
                        </>
                      ) : (
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          onClick={() => setConfirmandoQuitar(foto.id)}
                          aria-label={`Quitar la foto ${indice + 1}`}
                        >
                          Quitar
                        </button>
                      ))}
                  </div>
                ))}
              </div>
            )}
            {puedeGestionar && celular.editable && cantidadFotos < MAXIMO_FOTOS && (
              <label className="btn btn-quiet fotos-boton" title={sinConexion} aria-disabled={puedeGuardar ? undefined : true}>
                {subiendo ? "Subiendo…" : "Agregar fotos"}
                <input
                  type="file"
                  accept="image/jpeg,image/png,image/webp"
                  multiple
                  disabled={subiendo || !puedeGuardar}
                  onChange={(e) => {
                    // Se copian antes de vaciar el input: la FileList se vacía junto con él.
                    void subirFotos(Array.from(e.target.files ?? []));
                    e.target.value = "";
                  }}
                  style={{ display: "none" }}
                />
              </label>
            )}
            {errorFotos && (
              <p className="form-error" role="alert">
                {errorFotos}
              </p>
            )}
          </section>

          <SeccionTesteo ficha="celulares" id={id} puedeTestear={puedeGestionar} onGuardado={recargar} />

          {puedeVerCostos && celular.costos && (
            <CostosDelCelular
              celularId={id}
              estado={celular.estado}
              precioVenta={celular.precioVenta}
              costos={celular.costos}
              venta={celular.venta ?? null}
              puedeGestionar={puedeGestionar}
              onCambio={recargar}
              onRecalculada={(actualizado) => {
                setDatos((actual) => (actual?.kind === "listo" ? { ...actual, celular: actualizado } : actual));
                recargar(); // queda en el historial
              }}
            />
          )}

          <section aria-label="Historial del celular" className="history">
            <h2 className="client-form-title">Historial</h2>
            {historial.length === 0 ? (
              <p className="list-count">Sin movimientos registrados.</p>
            ) : (
              <ol className="history-list">
                {historial.map((r) => (
                  <li key={r.id} className="history-item">
                    <p className="history-head">
                      <TituloDeRegistro registro={r} />
                      <span className="client-meta">
                        {r.usuario ? ` por ${r.usuario}` : ""} · {fecha(r.fecha)}
                      </span>
                    </p>
                    {(r.accion === "gasto_agregado" || r.accion === "gasto_eliminado") && detalleDeGasto(r) && (
                      <ul className="history-changes">
                        <li>{detalleDeGasto(r)}</li>
                      </ul>
                    )}
                    {r.accion === "venta_anulada" && r.cambios.some((c) => CAMPOS_DE_VENTA_ANULADA.has(c.campo) && c.nuevo) && (
                      <ul className="history-changes">
                        {r.cambios
                          .filter((c) => CAMPOS_DE_VENTA_ANULADA.has(c.campo) && c.nuevo)
                          .map((c) => (
                            <li key={c.campo} className="texto-largo">
                              <span className="client-meta">{ETIQUETAS[c.campo]}:</span> {valorDeCampo(c.campo, c.nuevo)}
                            </li>
                          ))}
                      </ul>
                    )}
                    {ACCIONES_CON_CAMBIOS.has(r.accion) && r.cambios.length > 0 && (
                      <ul className="history-changes">
                        {r.cambios.map((c: CambioDeCampo) => (
                          <li key={c.campo}>
                            <span className="client-meta">{ETIQUETAS[c.campo] ?? c.campo}:</span>{" "}
                            <del>{valorDeCampo(c.campo, c.anterior)}</del> → <ins>{valorDeCampo(c.campo, c.nuevo)}</ins>
                          </li>
                        ))}
                      </ul>
                    )}
                  </li>
                ))}
              </ol>
            )}
          </section>
        </>
      )}
    </main>
  );
}
