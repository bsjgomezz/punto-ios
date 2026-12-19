"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { BackLink } from "@/components/back-link";
import { useAuth } from "@/features/auth/auth-provider";
import { SessionBar } from "@/features/auth/session-bar";
import { useMe } from "@/features/auth/use-me";
import type { CambioDeCampo } from "@/features/clientes/api";
import { PROVEEDOR_VACIO, SelectorDeProveedor, type ValorProveedor } from "@/features/proveedores/selector-de-proveedor";
import { ApiError, apiGet } from "@/lib/api/client";
import {
  AVISO_FECHA_ESTIMADA,
  CALIDADES_SUGERIDAS,
  AJUSTES_POR_DEFECTO,
  CANTIDAD_MAXIMA_REPUESTO,
  CHECKLIST_CATALOGO,
  ESTADOS_CON_PRESUPUESTO_EDITABLE,
  ESTADOS_ENTREGABLES,
  ESTADOS_FINALES,
  LARGO_MAXIMO_INFORME,
  LARGO_MINIMO_INFORME,
  METODOS_DE_PAGO,
  NOMBRES_DESBLOQUEO,
  OPCIONES_DE_GARANTIA,
  PERMISO_CANCELAR,
  PERMISO_PRESUPUESTOS,
  PERMISO_RECEPCION,
  PERMISO_TRABAJO_TECNICO,
  RAZON_SIN_FECHA,
  TIPOS_DE_ITEM_PRESUPUESTO,
  actualizarDatosTecnicos,
  cancelarOrden,
  crearVersionPresupuesto,
  eliminarPresupuestoVigente,
  entregarOrden,
  enviarPresupuesto,
  formatearFecha,
  formatearFechaHora,
  formatearMonto,
  iniciarDiagnostico,
  listarFotos,
  listarVersionesPresupuesto,
  marcarRecibido,
  noRealizar,
  nombreDeTipoItemPresupuesto,
  obtenerAjustesDePresupuesto,
  precioSugerido,
  nombreDeEstado,
  nombreDeGarantia,
  nombreDeMetodoDePago,
  nombreDeTipo,
  obtenerFotoUrl,
  obtenerOrden,
  quitarFoto,
  responderPresupuesto,
  subirFoto,
  terminarReparacion,
  verDesbloqueo,
  type AjustesDePresupuesto,
  type DatosTecnicos,
  type Foto,
  type ItemPresupuesto,
  type NuevoItemPresupuesto,
  type Orden,
  type SolicitudWeb,
  type TipoDesbloqueo,
  type VersionDePresupuesto,
} from "./api";
import { PatronDesbloqueo } from "./patron-desbloqueo";
import { BuscadorDeRepuestoDelStock, RepuestosReservados, type RepuestoDelStock } from "./repuestos-del-presupuesto";
import { Marca } from "@/components/marca";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

type Registro = { id: string; accion: string; usuario: string | null; fecha: string; cambios?: CambioDeCampo[] };

type Estado =
  | { kind: "listo"; orden: Orden; historial: Registro[] }
  | { kind: "noEncontrada" }
  | { kind: "sinPermiso" }
  | { kind: "error" };

const ACCIONES: Record<string, string> = {
  creado: "Equipo recibido",
  desbloqueo_consultado: "Se vio el código de desbloqueo",
  estado_cambiado: "Cambió el estado",
  editado: "Editó datos de la orden",
  presupuesto_creado: "Presupuesto creado",
  presupuesto_enviado: "Presupuesto enviado al cliente",
  presupuesto_respondido: "Presupuesto respondido",
  presupuesto_eliminado: "Presupuesto eliminado",
  entrega_registrada: "Registró la entrega",
  foto_eliminada: "Quitó una foto",
};

/** Nombre para mostrar de cada campo auditado de la orden (snake_case en el backend). */
const NOMBRES_DE_CAMPO: Record<string, string> = {
  pruebas: "Pruebas",
  diagnostico: "Diagnóstico",
  mediciones: "Mediciones",
  componentes_afectados: "Componentes afectados",
  trabajo_realizado: "Trabajo realizado",
  notas_internas: "Notas internas",
  version_presupuesto: "Versión del presupuesto",
  total_presupuesto: "Total del presupuesto",
  garantia: "Garantía",
  monto_cobrado: "Monto cobrado",
  metodo_pago: "Método de pago",
  canal: "Canal",
  informe_no_realizado: "Informe para el cliente",
  testeo_confirmado: "Testeo confirmado",
};

/**
 * Una versión es borrador si el backend la manda con `enviadaEn: null`. Si el campo no viene (datos de antes de los
 * borradores) se la toma como enviada: todas las versiones viejas las veía el cliente.
 */
const esBorrador = (version: VersionDePresupuesto) => version.enviadaEn === null;

/** Acción de estado que se ofrece en la ficha, con su descripción breve. */
type AccionDeOrden = {
  clave: string;
  etiqueta: string;
  descripcion: string;
  /** Las acciones alternativas (no realizar, cancelar) van con el botón secundario. */
  secundaria?: boolean;
  alElegir: () => void;
};

type Dialogo = "no_realizar" | "terminar" | "cancelar";

/** Registro de una respuesta al presupuesto que hizo el cliente desde el portal (sin usuario del staff). */
function esDelPortal(registro: Registro): boolean {
  return registro.cambios?.some((c) => c.campo === "canal" && c.nuevo === "portal") ?? false;
}

/** Autor a mostrar en el historial: el usuario del staff, "el cliente" si vino del portal, o nadie. */
function autorDeRegistro(registro: Registro): string | null {
  if (registro.usuario) return registro.usuario;
  return esDelPortal(registro) ? "el cliente" : null;
}

const AVISO_NOMBRE_PEDIDO_WEB =
  "El nombre informado no coincide con el cliente registrado con ese teléfono. Verificalo al recibir el equipo.";

function sinAcentos(texto: string): string {
  return texto.trim().toLocaleLowerCase("es-AR").normalize("NFD").replace(/[\u0300-\u036f]/g, "");
}

function coincideConElCliente(solicitud: SolicitudWeb, cliente: Orden["cliente"]): boolean {
  return (
    sinAcentos(solicitud.nombre) === sinAcentos(cliente.nombre) &&
    sinAcentos(solicitud.apellido) === sinAcentos(cliente.apellido)
  );
}

function DatosPedidoWeb({ orden }: { orden: Orden }) {
  const solicitud = orden.solicitudWeb;
  if (!solicitud) return null;
  return (
    <section className="client-form datos-pedido-web" aria-label="Datos del pedido web">
      <h2 className="client-form-title">Datos del pedido web</h2>
      <dl className="detail-list">
        <div>
          <dt>Nombre</dt>
          <dd>{solicitud.nombre}</dd>
        </div>
        <div>
          <dt>Apellido</dt>
          <dd>{solicitud.apellido}</dd>
        </div>
        <div>
          <dt>Teléfono informado</dt>
          <dd>{solicitud.telefono}</dd>
        </div>
        <div>
          <dt>Equipo informado</dt>
          <dd>
            {solicitud.marca} {solicitud.modelo}
          </dd>
        </div>
        <div>
          <dt>Fecha del pedido</dt>
          <dd>{formatearFechaHora(solicitud.creadaEn)}</dd>
        </div>
      </dl>
      {!coincideConElCliente(solicitud, orden.cliente) && (
        <p className="aviso-destacado" role="alert">
          {AVISO_NOMBRE_PEDIDO_WEB}
        </p>
      )}
    </section>
  );
}

function avisoDePlazo(orden: Orden): { texto: string; vencido: boolean } | null {
  if (!ESTADOS_ENTREGABLES.includes(orden.estado) || !orden.plazoRetiroHasta) return null;
  const fecha = formatearFechaHora(orden.plazoRetiroHasta);
  return orden.plazoVencido
    ? { texto: `Plazo vencido el ${fecha}`, vencido: true }
    : { texto: `Retirar antes del ${fecha}`, vencido: false };
}

function historialDeOrden(token: string, id: string, signal?: AbortSignal) {
  return apiGet<{ items: Registro[] }>(`/api/v1/reparaciones/${encodeURIComponent(id)}/historial?pageSize=50`, token, signal);
}

function mensajeDeErrorDeEstado(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite hacer esta acción en la orden.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo cambiar el estado. Verificá la conexión e intentá de nuevo.";
}

function mensajeDeErrorDeDatosTecnicos(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite editar los datos técnicos de la orden.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudieron guardar los datos técnicos. Verificá la conexión e intentá de nuevo.";
}

function mensajeDeErrorDePresupuesto(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite crear presupuestos de la orden.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo guardar el presupuesto. Verificá la conexión e intentá de nuevo.";
}

function mensajeDeErrorDeEliminar(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite eliminar presupuestos de la orden.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo eliminar el presupuesto. Verificá la conexión e intentá de nuevo.";
}

function mensajeDeErrorDeRespuesta(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite aprobar o rechazar presupuestos.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo registrar la respuesta. Verificá la conexión e intentá de nuevo.";
}

function mensajeDeErrorDeQuitarFoto(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite quitar fotos de la orden.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo quitar la foto. Verificá la conexión e intentá de nuevo.";
}

function mensajeDeErrorDeEntrega(error: unknown): string {
  if (error instanceof ApiError && error.status === 403) return "Tu rol no permite entregar equipos ni registrar cobros.";
  if (error instanceof ApiError && error.problem?.title) return error.problem.title;
  return "No se pudo registrar la entrega. Verificá la conexión e intentá de nuevo.";
}

/** El monto de la entrega va como string (tal cual el input): vale si es un número >= 0 (0 es válido). */
function montoDeEntrega(texto: string): number | null {
  if (texto.trim() === "") return null;
  const monto = Number(texto);
  return Number.isFinite(monto) && monto >= 0 ? monto : null;
}

/**
 * Monto a prellenar al entregar: el total del presupuesto si el cliente lo aprobó; si no, vacío (hay que cargarlo a
 * conciencia, por ejemplo el cargo de revisión de una orden irreparable o rechazada).
 */
const montoInicialDeEntrega = (orden: Orden) =>
  orden.presupuestoVigente?.respuestaAprobada === true ? String(orden.presupuestoVigente.total) : "";

/**
 * Valor de un cambio del registro de entrega para mostrar. El backend guarda el nombre de la garantía y del método
 * (no el código) y el monto como número con punto decimal; si llegara un código se traduce igual.
 */
function valorDeEntrega(campo: string, valor: string | null): string {
  if (valor === null) return "—";
  if (campo === "garantia") return nombreDeGarantia(valor);
  if (campo === "metodo_pago") return nombreDeMetodoDePago(valor);
  if (campo === "monto_cobrado") {
    const monto = Number(valor);
    return valor.trim() !== "" && Number.isFinite(monto) ? formatearMonto(monto) : valor;
  }
  return valor;
}

const TIPO_MANO_DE_OBRA = "mano_obra";
const TIPO_REPUESTO = "repuesto";

/**
 * Una fila del editor de ítems del presupuesto: montos, cantidad y costo van como string, tal cual están en los inputs.
 * La mano de obra lleva solo el monto. Un repuesto es "a comprar" (descripción, marca, calidad, proveedor y costo
 * opcional, como siempre) o "del stock" (S30a: una variante elegida y la cantidad; el resto lo pone el backend).
 * El monto de un repuesto puede quedar vacío: entonces el precio es el sugerido (costo × cantidad × multiplicador).
 * `descripcionManoDeObra`: al editar, la descripción propia que ya tenía una mano de obra (no se ve en el formulario,
 * pero se vuelve a mandar para no perderla en la versión nueva).
 */
type FilaPresupuesto = {
  clave: number;
  tipo: string;
  origen: "compra" | "stock";
  descripcion: string;
  monto: string;
  marca: string;
  calidad: string;
  proveedor: ValorProveedor;
  /** Costo unitario de un repuesto "a comprar" (opcional; obligatorio con los montos regulados). */
  costo: string;
  /** Repuesto del stock elegido (solo con origen "stock"). */
  stock: RepuestoDelStock | null;
  cantidad: string;
  descripcionManoDeObra?: string;
};

const filaVacia = (clave: number): FilaPresupuesto => ({
  clave,
  tipo: TIPOS_DE_ITEM_PRESUPUESTO[0].codigo,
  origen: "compra",
  descripcion: "",
  monto: "",
  marca: "",
  calidad: "",
  proveedor: PROVEEDOR_VACIO,
  costo: "",
  stock: null,
  cantidad: "1",
});

/** Mano de obra con el monto base del local: con la que arranca un presupuesto nuevo (se puede quitar). */
const filaManoDeObra = (clave: number, ajustes: AjustesDePresupuesto): FilaPresupuesto => ({
  ...filaVacia(clave),
  tipo: TIPO_MANO_DE_OBRA,
  monto: String(ajustes.manoDeObraBase),
});

const esManoDeObra = (fila: FilaPresupuesto) => fila.tipo === TIPO_MANO_DE_OBRA;
const esDelStock = (fila: FilaPresupuesto) => fila.tipo === TIPO_REPUESTO && fila.origen === "stock";

/**
 * Filas del formulario con los ítems de una versión, para editarla (al guardar se crea una versión nueva). El
 * proveedor queda elegido con su id y el nombre que se copió a la versión; un repuesto del stock queda elegido con la
 * descripción que se copió (lo disponible no se sabe hasta buscarlo de nuevo).
 */
function filasDeVersion(version: VersionDePresupuesto, nuevaClave: () => number): FilaPresupuesto[] {
  if (version.items.length === 0) return [filaVacia(nuevaClave())];
  const nombreManoDeObra = nombreDeTipoItemPresupuesto(TIPO_MANO_DE_OBRA);
  return version.items.map((item) => {
    const manoDeObra = item.tipo === TIPO_MANO_DE_OBRA;
    const delStock = !manoDeObra && !!item.varianteId;
    return {
      clave: nuevaClave(),
      tipo: item.tipo,
      origen: delStock ? "stock" : "compra",
      descripcion: manoDeObra || delStock ? "" : item.descripcion,
      descripcionManoDeObra: manoDeObra && item.descripcion !== nombreManoDeObra ? item.descripcion : undefined,
      monto: String(item.monto),
      marca: delStock ? "" : (item.marca ?? ""),
      calidad: delStock ? "" : (item.calidad ?? ""),
      proveedor:
        item.proveedorId && item.proveedorNombre
          ? { texto: item.proveedorNombre, proveedor: { id: item.proveedorId, nombre: item.proveedorNombre } }
          : PROVEEDOR_VACIO,
      costo: !delStock && item.costoUnitario != null ? String(item.costoUnitario) : "",
      stock: delStock
        ? { varianteId: item.varianteId!, nombre: item.descripcion, sku: "", disponible: null, costo: item.costoUnitario ?? null }
        : null,
      cantidad: String(Math.max(item.cantidad ?? 1, 1)),
    };
  });
}

/** Número de un campo de monto, o null si está vacío o no es un número >= 0. */
function numeroDeCampo(texto: string): number | null {
  if (texto.trim() === "") return null;
  const n = Number(texto);
  return Number.isFinite(n) && n >= 0 ? n : null;
}

/** Cantidad de un repuesto: entero de 1 a CANTIDAD_MAXIMA_REPUESTO, o null. */
function cantidadDeFila(fila: FilaPresupuesto): number | null {
  const n = Number(fila.cantidad);
  return fila.cantidad.trim() !== "" && Number.isInteger(n) && n >= 1 && n <= CANTIDAD_MAXIMA_REPUESTO ? n : null;
}

/** Costo unitario conocido del repuesto: el de la variante (del stock) o el que se cargó (a comprar). */
function costoDeFila(fila: FilaPresupuesto): number | null {
  if (fila.tipo !== TIPO_REPUESTO) return null;
  return esDelStock(fila) ? (fila.stock?.costo ?? null) : numeroDeCampo(fila.costo);
}

/** Precio sugerido de un repuesto (costo × cantidad × multiplicador), o null si no se conoce el costo. */
function sugeridoDeFila(fila: FilaPresupuesto, ajustes: AjustesDePresupuesto): number | null {
  const costo = costoDeFila(fila);
  if (costo === null) return null;
  return precioSugerido(costo, esDelStock(fila) ? (cantidadDeFila(fila) ?? 1) : 1, ajustes.multiplicadorRepuesto);
}

/**
 * Monto que se le cobra al cliente por la fila. Con los montos regulados manda la regla (el sugerido y la mano de obra
 * base); si no, lo escrito, o el sugerido si el monto quedó vacío. 0 si todavía no se sabe.
 */
function montoDeFila(fila: FilaPresupuesto, ajustes: AjustesDePresupuesto): number {
  if (ajustes.bloqueado) {
    if (esManoDeObra(fila)) return ajustes.manoDeObraBase;
    if (fila.tipo === TIPO_REPUESTO) return sugeridoDeFila(fila, ajustes) ?? 0;
  }
  return numeroDeCampo(fila.monto) ?? (fila.tipo === TIPO_REPUESTO ? (sugeridoDeFila(fila, ajustes) ?? 0) : 0);
}

/**
 * Se puede guardar: mano de obra con monto; repuesto del stock con la variante elegida (el precio lo puede poner el
 * backend aunque acá no se vea el costo); repuesto a comprar con descripción y un precio (escrito o sugerido).
 */
function filaCompleta(fila: FilaPresupuesto, ajustes: AjustesDePresupuesto): boolean {
  if (esManoDeObra(fila)) return montoDeFila(fila, ajustes) > 0;
  if (esDelStock(fila)) return fila.stock !== null && cantidadDeFila(fila) !== null;
  return fila.descripcion.trim() !== "" && montoDeFila(fila, ajustes) > 0;
}

/** Fila sin nada escrito en los campos que se ven para su tipo: no se manda. */
const filaSinDatos = (fila: FilaPresupuesto) => {
  if (esManoDeObra(fila)) return fila.monto.trim() === "";
  if (esDelStock(fila)) return fila.stock === null && fila.monto.trim() === "";
  return (
    fila.monto.trim() === "" &&
    [fila.descripcion, fila.marca, fila.calidad, fila.proveedor.texto, fila.costo].every((t) => t.trim() === "")
  );
};

/** Lo que le falta a un repuesto para poder guardarse, o null si no le falta nada. */
function faltanteDeFila(fila: FilaPresupuesto, ajustes: AjustesDePresupuesto): string | null {
  if (fila.tipo !== TIPO_REPUESTO || filaSinDatos(fila)) return null;
  if (esDelStock(fila)) {
    if (fila.stock === null) return "Falta elegir el repuesto del stock (buscalo y tocá \"Elegir\").";
    if (cantidadDeFila(fila) === null) return `La cantidad va de 1 a ${CANTIDAD_MAXIMA_REPUESTO}.`;
    return null;
  }
  const sinMarca = fila.marca.trim() === "";
  const sinProveedor = fila.proveedor.proveedor === null;
  if (sinMarca && sinProveedor) return "Falta la marca y elegir el proveedor de la lista (o agregarlo con +).";
  if (sinMarca) return "Falta la marca.";
  if (sinProveedor) return "Falta elegir el proveedor de la lista (o agregarlo con +).";
  if (ajustes.bloqueado && numeroDeCampo(fila.costo) === null) return "Con los montos regulados, cargá el costo del repuesto.";
  return null;
}

/**
 * Las filas que quedaron del todo vacías no se mandan; el resto va tal cual y lo valida el backend. La mano de obra
 * va sin descripción (el backend la guarda como "Mano de obra"), salvo la propia que ya tenía al editar. Un repuesto
 * del stock va con monto 0 si no se escribió (o si los montos están regulados): el precio lo calcula el backend.
 */
function itemsDeFilas(filas: FilaPresupuesto[], ajustes: AjustesDePresupuesto): NuevoItemPresupuesto[] {
  return filas
    .filter((f) => !filaSinDatos(f))
    .map((f): NuevoItemPresupuesto => {
      if (esManoDeObra(f)) {
        const monto = montoDeFila(f, ajustes);
        return f.descripcionManoDeObra ? { tipo: f.tipo, descripcion: f.descripcionManoDeObra, monto } : { tipo: f.tipo, monto };
      }
      if (esDelStock(f)) {
        return {
          tipo: f.tipo,
          monto: ajustes.bloqueado ? 0 : (numeroDeCampo(f.monto) ?? 0),
          varianteId: f.stock?.varianteId,
          cantidad: cantidadDeFila(f) ?? 1,
        };
      }
      const costo = numeroDeCampo(f.costo);
      return {
        tipo: f.tipo,
        descripcion: f.descripcion.trim(),
        monto: montoDeFila(f, ajustes),
        marca: f.marca.trim(),
        calidad: f.calidad.trim() || undefined,
        proveedorId: f.proveedor.proveedor?.id,
        costoUnitario: costo ?? undefined,
      };
    });
}

/** Explica de dónde sale el precio al cliente de un repuesto (o que lo va a calcular el sistema). */
function textoDePrecio(fila: FilaPresupuesto, ajustes: AjustesDePresupuesto): string {
  const sugerido = sugeridoDeFila(fila, ajustes);
  const costo = costoDeFila(fila);
  const cantidad = esDelStock(fila) ? (cantidadDeFila(fila) ?? 1) : 1;
  const regla = `× ${ajustes.multiplicadorRepuesto.toLocaleString("es-AR")}`;
  if (sugerido !== null && costo !== null) {
    const base = cantidad > 1 ? `${formatearMonto(costo)} × ${cantidad}` : formatearMonto(costo);
    const usado = ajustes.bloqueado || fila.monto.trim() === "" ? "Precio al cliente" : "Sugerido";
    return `${usado}: ${formatearMonto(sugerido)} (costo ${base} ${regla})${ajustes.bloqueado ? " · regulado" : ""}`;
  }
  if (esDelStock(fila)) return `Precio al cliente: lo calcula el sistema al guardar (costo ${regla}).`;
  return ajustes.bloqueado
    ? `Cargá el costo: el precio al cliente es el costo ${regla}.`
    : `Con el costo cargado, el precio sugerido es el costo ${regla}.`;
}

/** "Repuesto: Pantalla"; una mano de obra sin descripción propia se muestra solo como "Mano de obra". */
function textoDeItem(item: ItemPresupuesto): string {
  const tipo = nombreDeTipoItemPresupuesto(item.tipo);
  return item.tipo === TIPO_MANO_DE_OBRA && item.descripcion === tipo ? tipo : `${tipo}: ${item.descripcion}`;
}

/** Segunda línea de un repuesto: "Marca X · Calidad OLED · Proveedor Y" (lo que tenga), o null. */
function detalleDeRepuesto(item: ItemPresupuesto): string | null {
  const partes = [
    item.marca ? `Marca ${item.marca}` : null,
    item.calidad ? `Calidad ${item.calidad}` : null,
    item.proveedorNombre ? `Proveedor ${item.proveedorNombre}` : null,
  ].filter((parte): parte is string => parte !== null);
  return partes.length > 0 ? partes.join(" · ") : null;
}

/** Estado del formulario de datos técnicos: los textos van como string ("" si no hay nada). */
type FormDatosTecnicos = {
  pruebas: string;
  diagnostico: string;
  mediciones: string;
  componentesAfectados: string[];
  trabajoRealizado: string;
  notasInternas: string;
};

function formDeOrden(orden: Orden): FormDatosTecnicos {
  return {
    pruebas: orden.pruebas ?? "",
    diagnostico: orden.diagnostico ?? "",
    mediciones: orden.mediciones ?? "",
    componentesAfectados: orden.componentesAfectados ?? [],
    trabajoRealizado: orden.trabajoRealizado ?? "",
    notasInternas: orden.notasInternas ?? "",
  };
}

const textoONull = (texto: string) => (texto.trim() === "" ? null : texto);

/** El backend reemplaza los seis campos juntos: se mandan siempre todos, tal cual están en pantalla. */
function datosDelForm(form: FormDatosTecnicos): DatosTecnicos {
  return {
    pruebas: textoONull(form.pruebas),
    diagnostico: textoONull(form.diagnostico),
    mediciones: textoONull(form.mediciones),
    componentesAfectados: form.componentesAfectados,
    trabajoRealizado: textoONull(form.trabajoRealizado),
    notasInternas: textoONull(form.notasInternas),
  };
}

const formatoFechaHora = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function FotoMiniatura({ token, ordenId, foto }: { token: string; ordenId: string; foto: Foto }) {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    let objectUrl: string | null = null;
    const controller = new AbortController();
    obtenerFotoUrl(token, ordenId, foto.id, controller.signal)
      .then((u) => {
        objectUrl = u;
        setUrl(u);
      })
      .catch(() => {});
    return () => {
      controller.abort();
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [token, ordenId, foto.id]);

  if (!url) return <div className="foto-miniatura" aria-busy="true" />;
  return (
    <a href={url} target="_blank" rel="noreferrer">
      {/* eslint-disable-next-line @next/next/no-img-element -- es una blob: URL autenticada, next/image no aplica */}
      <img src={url} alt="Foto del equipo" className="foto-miniatura" />
    </a>
  );
}

function TextoDeRegistro({ registro }: { registro: Registro }) {
  const cambio = registro.cambios?.find((c) => c.campo === "estado");
  if (registro.accion === "estado_cambiado" && cambio) {
    return (
      <span>
        Cambió el estado de <strong>{cambio.anterior ? nombreDeEstado(cambio.anterior) : "sin estado"}</strong> a{" "}
        <strong>{cambio.nuevo ? nombreDeEstado(cambio.nuevo) : "sin estado"}</strong>
      </span>
    );
  }
  if (registro.accion === "presupuesto_creado" && registro.cambios && registro.cambios.length > 0) {
    const version = registro.cambios.find((c) => c.campo === "version_presupuesto")?.nuevo;
    const total = registro.cambios.find((c) => c.campo === "total_presupuesto")?.nuevo;
    return (
      <span>
        Creó la versión <strong>{version ?? "?"}</strong> del presupuesto
        {total && (
          <>
            {" "}
            por <strong>{formatearMonto(Number(total))}</strong>
          </>
        )}
      </span>
    );
  }
  if (registro.accion === "presupuesto_enviado") {
    const version = registro.cambios?.find((c) => c.campo === "version_presupuesto")?.nuevo;
    return (
      <span>
        Envió al cliente la versión <strong>{version ?? "?"}</strong> del presupuesto
      </span>
    );
  }
  if (registro.accion === "presupuesto_respondido" && registro.cambios && registro.cambios.length > 0) {
    const version = registro.cambios.find((c) => c.campo === "version_presupuesto")?.nuevo;
    const respuesta = registro.cambios.find((c) => c.campo === "respuesta")?.nuevo;
    return (
      <span>
        {respuesta === "aprobado" ? "Aprobó" : "Rechazó"} la versión <strong>{version ?? "?"}</strong> del presupuesto
        {esDelPortal(registro) ? " desde el portal" : ""}
      </span>
    );
  }
  if (registro.accion === "presupuesto_eliminado") {
    // "anterior" es la versión eliminada; "nuevo", la que quedó vigente (vacío si no quedó ninguna).
    const version = registro.cambios?.find((c) => c.campo === "version_presupuesto")?.anterior;
    return (
      <span>
        Eliminó la versión <strong>{version ?? "?"}</strong> del presupuesto
      </span>
    );
  }
  if (registro.accion === "entrega_registrada" && registro.cambios && registro.cambios.length > 0) {
    return (
      <span>
        Registró la entrega:{" "}
        {registro.cambios.map((c, i) => (
          <span key={c.campo}>
            {i > 0 && " · "}
            {NOMBRES_DE_CAMPO[c.campo] ?? c.campo}: <strong>{valorDeEntrega(c.campo, c.nuevo)}</strong>
          </span>
        ))}
      </span>
    );
  }
  if (registro.accion === "editado" && registro.cambios && registro.cambios.length > 0) {
    const campos = registro.cambios.map((c) => NOMBRES_DE_CAMPO[c.campo] ?? c.campo).join(", ");
    return (
      <span>
        Editó: <strong>{campos}</strong>
      </span>
    );
  }
  return <strong>{ACCIONES[registro.accion] ?? registro.accion}</strong>;
}

export function OrdenDetalle({ id }: { id: string }) {
  const { user } = useAuth();
  const me = useMe();
  const puedeVerDesbloqueo = me.kind === "listo" && me.me.permisos.includes("reparaciones.ver_desbloqueo");
  const puedeGuardar = usePuedeGuardar();
  const sinConexion = tituloSinConexion(puedeGuardar);
  const puedeEditarDatosTecnicos = me.kind === "listo" && me.me.permisos.includes("reparaciones.reparar");
  const puedePresupuestar = me.kind === "listo" && me.me.permisos.includes(PERMISO_PRESUPUESTOS);
  // Acciones de estado (SDD §6): Recepción recibe y entrega; el técnico diagnostica, no realiza y termina; cancelar es
  // solo de administración. El backend vuelve a controlar cada permiso.
  const puedeRecepcion = me.kind === "listo" && me.me.permisos.includes(PERMISO_RECEPCION);
  const puedeTrabajoTecnico = me.kind === "listo" && me.me.permisos.includes(PERMISO_TRABAJO_TECNICO);
  const puedeCancelar = me.kind === "listo" && me.me.permisos.includes(PERMISO_CANCELAR);
  const puedeQuitarFotos = me.kind === "listo" && me.me.permisos.includes("reparaciones.crear");

  const [estado, setEstado] = useState<Estado | null>(null);
  const [recarga, setRecarga] = useState(0);
  const [desbloqueo, setDesbloqueo] = useState<{ tipo: TipoDesbloqueo; valor: string } | null>(null);
  const [errorDesbloqueo, setErrorDesbloqueo] = useState<string | null>(null);
  const [fotos, setFotos] = useState<Foto[]>([]);
  const [subiendoFoto, setSubiendoFoto] = useState(false);
  const [errorFoto, setErrorFoto] = useState<string | null>(null);
  const [confirmandoQuitarFoto, setConfirmandoQuitarFoto] = useState<string | null>(null);
  const [quitandoFoto, setQuitandoFoto] = useState(false);
  const [token, setToken] = useState<string | null>(null);
  // Acción de estado en curso (su clave) y el diálogo de confirmación abierto, si hay.
  const [accionEnCurso, setAccionEnCurso] = useState<string | null>(null);
  const [errorEstado, setErrorEstado] = useState<string | null>(null);
  const [dialogo, setDialogo] = useState<Dialogo | null>(null);
  const [informe, setInforme] = useState("");
  const [testeoConfirmado, setTesteoConfirmado] = useState(false);
  // El formulario de entrega se abre con "Dispositivo entregado".
  const [mostrandoEntrega, setMostrandoEntrega] = useState(false);
  const [datosTecnicos, setDatosTecnicos] = useState<FormDatosTecnicos | null>(null);
  const [nuevoComponente, setNuevoComponente] = useState("");
  const [guardandoDatosTecnicos, setGuardandoDatosTecnicos] = useState(false);
  const [errorDatosTecnicos, setErrorDatosTecnicos] = useState<string | null>(null);
  const siguienteClaveDeFila = useRef(1);
  const [filasPresupuesto, setFilasPresupuesto] = useState<FilaPresupuesto[]>(() => [filaVacia(0)]);
  const [guardandoPresupuesto, setGuardandoPresupuesto] = useState(false);
  // Cómo se está guardando (para rotular el botón que se apretó): solo el borrador o borrador y envío.
  const [guardandoComo, setGuardandoComo] = useState<"borrador" | "enviar" | null>(null);
  const [enviandoBorrador, setEnviandoBorrador] = useState(false);
  const [errorEnvio, setErrorEnvio] = useState<string | null>(null);
  const [errorPresupuesto, setErrorPresupuesto] = useState<string | null>(null);
  // Se prende al intentar guardar con repuestos sin marca o sin proveedor elegido: muestra qué le falta a cada uno.
  const [mostrarFaltantes, setMostrarFaltantes] = useState(false);
  // El formulario de ítems está cerrado (null) hasta que se elige crear o editar el presupuesto.
  const [modoPresupuesto, setModoPresupuesto] = useState<"crear" | "editar" | null>(null);
  // Regla de precio del local (S30a-bis): hasta que carga, los valores iniciales.
  const [ajustesPresupuesto, setAjustesPresupuesto] = useState<AjustesDePresupuesto | null>(null);
  const ajustes = ajustesPresupuesto ?? AJUSTES_POR_DEFECTO;
  const [confirmandoEliminar, setConfirmandoEliminar] = useState(false);
  const [eliminandoPresupuesto, setEliminandoPresupuesto] = useState(false);
  const [errorEliminar, setErrorEliminar] = useState<string | null>(null);
  // Todas las versiones (también las eliminadas): se piden cuando hay una vigente y cada vez que cambia cuál es.
  const [versiones, setVersiones] = useState<VersionDePresupuesto[] | null>(null);
  const [errorVersiones, setErrorVersiones] = useState<string | null>(null);
  // Qué respuesta se está registrando (null si ninguna): sirve para deshabilitar los dos botones y rotular el que se apretó.
  const [respondiendo, setRespondiendo] = useState<"aprobar" | "rechazar" | null>(null);
  const [errorRespuesta, setErrorRespuesta] = useState<string | null>(null);
  const [garantiaEntrega, setGarantiaEntrega] = useState("");
  // null hasta que carga la orden: así una recarga (p. ej. al ver el desbloqueo) no pisa lo que ya se escribió.
  const [montoEntregaCargado, setMontoEntrega] = useState<string | null>(null);
  const [metodoPagoEntrega, setMetodoPagoEntrega] = useState("");
  const [entregando, setEntregando] = useState(false);
  const [errorEntrega, setErrorEntrega] = useState<string | null>(null);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => {
        setToken(t);
        return Promise.all([
          obtenerOrden(t, id, controller.signal),
          historialDeOrden(t, id, controller.signal),
          listarFotos(t, id, controller.signal).catch(() => [] as Foto[]),
        ]);
      })
      .then(([orden, historial, listaFotos]) => {
        setEstado({ kind: "listo", orden, historial: historial.items });
        setDatosTecnicos(formDeOrden(orden));
        setMontoEntrega((actual) => actual ?? montoInicialDeEntrega(orden));
        setFotos(listaFotos);
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        if (error instanceof ApiError && error.status === 404) setEstado({ kind: "noEncontrada" });
        else if (error instanceof ApiError && error.status === 403) setEstado({ kind: "sinPermiso" });
        else setEstado({ kind: "error" });
      });
    return () => controller.abort();
  }, [user, id, recarga]);

  const idVigente = estado?.kind === "listo" ? (estado.orden.presupuestoVigente?.id ?? null) : null;

  // La regla de precio del presupuesto se pide una vez, solo si puede armar presupuestos. Si falla se usan los valores
  // iniciales: el backend recalcula y valida igual.
  useEffect(() => {
    if (!token || !puedePresupuestar) return;
    const controller = new AbortController();
    obtenerAjustesDePresupuesto(token, controller.signal)
      .then((a) => {
        // Solo si vino con la forma esperada: si no, quedan los valores iniciales.
        if (typeof a?.multiplicadorRepuesto === "number" && typeof a.manoDeObraBase === "number") setAjustesPresupuesto(a);
      })
      .catch(() => undefined);
    return () => controller.abort();
  }, [token, puedePresupuestar]);

  // Las versiones anteriores se muestran con su cantidad: se piden apenas hay una vigente y de nuevo cuando la
  // vigente cambia (se creó una versión o se eliminó la vigente). Una respuesta no cambia las anteriores.
  useEffect(() => {
    if (!token || !idVigente) return;
    const controller = new AbortController();
    listarVersionesPresupuesto(token, id, controller.signal)
      .then((lista) => {
        setVersiones(Array.isArray(lista) ? lista : []);
        setErrorVersiones(null);
      })
      .catch(() => {
        if (!controller.signal.aborted) setErrorVersiones("No se pudieron cargar las versiones anteriores del presupuesto.");
      });
    return () => controller.abort();
  }, [token, id, idVigente]);

  async function subirFotos(archivos: File[]) {
    if (archivos.length === 0 || !user) return;
    setErrorFoto(null);
    setSubiendoFoto(true);
    try {
      const t = token ?? (await user.getIdToken());
      for (const archivo of archivos) {
        const foto = await subirFoto(t, id, archivo);
        setFotos((actuales) => [...actuales, foto]);
      }
    } catch {
      setErrorFoto("No se pudo subir alguna foto. Probá de nuevo.");
    } finally {
      setSubiendoFoto(false);
    }
  }

  async function quitarFotoDeLaOrden(fotoId: string) {
    if (!user) return;
    setErrorFoto(null);
    setQuitandoFoto(true);
    try {
      const t = token ?? (await user.getIdToken());
      await quitarFoto(t, id, fotoId);
      setFotos((actuales) => actuales.filter((f) => f.id !== fotoId));
      setConfirmandoQuitarFoto(null);
      // Quitarla queda en el historial: se recarga solo eso.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorFoto(mensajeDeErrorDeQuitarFoto(error));
    } finally {
      setQuitandoFoto(false);
    }
  }

  /**
   * Ejecuta una acción de estado (recibir, diagnosticar, no realizar, terminar, cancelar) y muestra la orden que devuelve
   * el backend. Un 409 (la orden ya cambió, p. ej. otra persona la movió) muestra el mensaje del backend.
   */
  async function ejecutarAccion(clave: string, accion: (token: string) => Promise<Orden>) {
    if (!user) return;
    setErrorEstado(null);
    setAccionEnCurso(clave);
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await accion(t);
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      cerrarDialogo();
      // El cambio queda en el historial: se recarga solo eso, sin pisar la orden que devolvió el backend.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorEstado(mensajeDeErrorDeEstado(error));
    } finally {
      setAccionEnCurso(null);
    }
  }

  function abrirDialogo(cual: Dialogo) {
    setErrorEstado(null);
    setInforme("");
    setTesteoConfirmado(false);
    setDialogo(cual);
  }

  function cerrarDialogo() {
    setDialogo(null);
    setInforme("");
    setTesteoConfirmado(false);
  }

  function agregarComponente() {
    const componente = nuevoComponente.trim();
    if (!componente) return;
    setDatosTecnicos((actual) => {
      if (!actual) return actual;
      const yaEsta = actual.componentesAfectados.some((c) => c.toLowerCase() === componente.toLowerCase());
      return yaEsta ? actual : { ...actual, componentesAfectados: [...actual.componentesAfectados, componente] };
    });
    setNuevoComponente("");
  }

  function quitarComponente(componente: string) {
    setDatosTecnicos((actual) =>
      actual ? { ...actual, componentesAfectados: actual.componentesAfectados.filter((c) => c !== componente) } : actual,
    );
  }

  function cambiarTextoTecnico(campo: "pruebas" | "diagnostico" | "mediciones" | "trabajoRealizado" | "notasInternas", valor: string) {
    setDatosTecnicos((actual) => (actual ? { ...actual, [campo]: valor } : actual));
  }

  async function guardarDatosTecnicos() {
    if (!datosTecnicos || !user) return;
    setErrorDatosTecnicos(null);
    setGuardandoDatosTecnicos(true);
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await actualizarDatosTecnicos(t, id, datosDelForm(datosTecnicos));
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      setDatosTecnicos(formDeOrden(actualizada));
      // Si cambió algo queda en el historial: se recarga solo eso, sin pisar la orden que devolvió el backend.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorDatosTecnicos(mensajeDeErrorDeDatosTecnicos(error));
    } finally {
      setGuardandoDatosTecnicos(false);
    }
  }

  function nuevaClaveDeFila() {
    return siguienteClaveDeFila.current++;
  }

  function agregarFilaPresupuesto() {
    setFilasPresupuesto((actuales) => [...actuales, filaVacia(nuevaClaveDeFila())]);
  }

  function quitarFilaPresupuesto(clave: number) {
    setFilasPresupuesto((actuales) => actuales.filter((f) => f.clave !== clave));
  }

  function cambiarFilaPresupuesto(
    clave: number,
    campo: "tipo" | "descripcion" | "monto" | "marca" | "calidad" | "costo" | "cantidad",
    valor: string,
  ) {
    setFilasPresupuesto((actuales) => actuales.map((f) => (f.clave === clave ? { ...f, [campo]: valor } : f)));
  }

  /** "Del stock" / "A comprar": cambiar de origen borra el monto (el sugerido cambia). */
  function cambiarOrigenDeFila(clave: number, origen: FilaPresupuesto["origen"]) {
    setFilasPresupuesto((actuales) =>
      actuales.map((f) => (f.clave === clave && f.origen !== origen ? { ...f, origen, monto: "", stock: null, cantidad: "1" } : f)),
    );
  }

  /** Elegir otro repuesto del stock borra el monto escrito: el precio pasa a ser el sugerido del nuevo. */
  function elegirRepuestoDeFila(clave: number, stock: RepuestoDelStock) {
    setFilasPresupuesto((actuales) => actuales.map((f) => (f.clave === clave ? { ...f, stock, monto: "" } : f)));
  }

  function cambiarProveedorDeFila(clave: number, proveedor: ValorProveedor) {
    setFilasPresupuesto((actuales) => actuales.map((f) => (f.clave === clave ? { ...f, proveedor } : f)));
  }

  /** Token para buscar o agregar proveedores desde el presupuesto (se pide recién al usarlos). */
  async function obtenerToken(): Promise<string> {
    if (token) return token;
    if (!user) throw new Error("No hay sesión.");
    return user.getIdToken();
  }

  async function guardarPresupuesto(enviar: boolean) {
    if (!user || !filasPresupuesto.some((f) => filaCompleta(f, ajustes))) return;
    setErrorPresupuesto(null);
    // A cada repuesto le falta algo (marca y proveedor, o el repuesto del stock): se marca en la fila y no se llama a la API.
    if (filasPresupuesto.some((f) => faltanteDeFila(f, ajustes) !== null)) {
      setMostrarFaltantes(true);
      return;
    }
    setMostrarFaltantes(false);
    setGuardandoPresupuesto(true);
    setGuardandoComo(enviar ? "enviar" : "borrador");
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await crearVersionPresupuesto(t, id, itemsDeFilas(filasPresupuesto, ajustes), enviar);
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      // Guardado: se cierra el formulario. La vigente cambió, así que las versiones se vuelven a pedir solas.
      setModoPresupuesto(null);
      setFilasPresupuesto([filaVacia(nuevaClaveDeFila())]);
      // La versión nueva (y el cambio de estado, si lo hubo) quedan en el historial: se recarga solo eso.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorPresupuesto(mensajeDeErrorDePresupuesto(error));
    } finally {
      setGuardandoPresupuesto(false);
      setGuardandoComo(null);
    }
  }

  /** "Enviar presupuesto": manda al cliente la versión vigente, que es un borrador. */
  async function enviarBorrador() {
    if (!user) return;
    setErrorEnvio(null);
    setEnviandoBorrador(true);
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await enviarPresupuesto(t, id);
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      // El envío (y el cambio de estado, si lo hubo) quedan en el historial: se recarga solo eso.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorEnvio(mensajeDeErrorDePresupuesto(error));
    } finally {
      setEnviandoBorrador(false);
    }
  }

  /** Abre el formulario: vacío para crear, o con los ítems de la vigente para editar (guardar crea una versión nueva). */
  function abrirFormularioPresupuesto(modo: "crear" | "editar") {
    const vigente = estado?.kind === "listo" ? estado.orden.presupuestoVigente : null;
    // Uno nuevo arranca con la mano de obra base del local (se cambia o se quita si no hay trabajo); los repuestos se
    // suman con "Agregar ítem".
    setFilasPresupuesto(
      modo === "editar" && vigente ? filasDeVersion(vigente, nuevaClaveDeFila) : [filaManoDeObra(nuevaClaveDeFila(), ajustes)],
    );
    setMostrarFaltantes(false);
    setErrorPresupuesto(null);
    setConfirmandoEliminar(false);
    setErrorEliminar(null);
    setModoPresupuesto(modo);
  }

  /** Cierra el formulario sin guardar nada. */
  function cancelarFormularioPresupuesto() {
    setModoPresupuesto(null);
    setFilasPresupuesto([filaVacia(nuevaClaveDeFila())]);
    setMostrarFaltantes(false);
    setErrorPresupuesto(null);
  }

  async function eliminarPresupuesto() {
    if (!user) return;
    setErrorEliminar(null);
    setEliminandoPresupuesto(true);
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await eliminarPresupuestoVigente(t, id);
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      setConfirmandoEliminar(false);
      // La eliminación (y el cambio de estado, si lo hubo) quedan en el historial: se recarga solo eso.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorEliminar(mensajeDeErrorDeEliminar(error));
    } finally {
      setEliminandoPresupuesto(false);
    }
  }

  async function responder(aprobado: boolean) {
    if (!user) return;
    setErrorRespuesta(null);
    setRespondiendo(aprobado ? "aprobar" : "rechazar");
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await responderPresupuesto(t, id, aprobado);
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      // La respuesta (y el cambio de estado) quedan en el historial: se recarga solo eso, sin pisar la orden.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorRespuesta(mensajeDeErrorDeRespuesta(error));
    } finally {
      setRespondiendo(null);
    }
  }

  async function entregar() {
    if (!user || !datosDeEntrega) return;
    setErrorEntrega(null);
    setEntregando(true);
    try {
      const t = token ?? (await user.getIdToken());
      const actualizada = await entregarOrden(t, id, datosDeEntrega);
      setEstado((actual) => (actual?.kind === "listo" ? { ...actual, orden: actualizada } : actual));
      setMostrandoEntrega(false);
      // La entrega y el cambio de estado quedan en el historial: se recarga solo eso, sin pisar la orden.
      const historial = await historialDeOrden(t, id).catch(() => null);
      if (historial) setEstado((actual) => (actual?.kind === "listo" ? { ...actual, historial: historial.items } : actual));
    } catch (error) {
      setErrorEntrega(mensajeDeErrorDeEntrega(error));
    } finally {
      setEntregando(false);
    }
  }

  async function mostrarDesbloqueo() {
    if (!user) return;
    setErrorDesbloqueo(null);
    try {
      setDesbloqueo(await verDesbloqueo(await user.getIdToken(), id));
      setRecarga((n) => n + 1);
    } catch {
      setErrorDesbloqueo("No se pudo obtener el código de desbloqueo.");
    }
  }

  const orden = estado?.kind === "listo" ? estado.orden : null;
  const plazo = orden ? avisoDePlazo(orden) : null;
  const presupuestoVigente = orden?.presupuestoVigente ?? null;
  // Sin vigente no se muestran (la sección solo ofrece crear); con vigente, todas las demás, eliminadas incluidas.
  const versionesAnteriores = presupuestoVigente ? (versiones?.filter((v) => v.id !== presupuestoVigente.id) ?? []) : [];
  const totalPresupuestoNuevo = filasPresupuesto.reduce((suma, f) => suma + montoDeFila(f, ajustes), 0);
  const hayFaltantes = mostrarFaltantes && filasPresupuesto.some((f) => faltanteDeFila(f, ajustes) !== null);
  const puedeGuardarPresupuesto = filasPresupuesto.some((f) => filaCompleta(f, ajustes));
  const montoEntrega = montoEntregaCargado ?? "";
  // `!= null`: una orden sin los campos de entrega (undefined) cuenta como no entregada.
  const yaEntregada = orden?.entregadoEn != null;
  const esEntregable = orden !== null && ESTADOS_ENTREGABLES.includes(orden.estado);
  // Devolución sin reparar: sin garantía y con el cobro opcional (p. ej. un cargo de revisión).
  const esDevolucion = orden?.estado === "devolucion_sin_reparar";
  // Mismo criterio que el backend: las fotos se pueden quitar mientras la orden no esté entregada ni cancelada.
  const fotosEditables = orden !== null && orden.estado !== "entregado" && orden.estado !== "cancelado";
  const montoEntregaValido = montoDeEntrega(montoEntrega);
  // Lo que se manda al entregar, o null si todavía falta algo. En una devolución, sin monto no va método.
  const datosDeEntrega: { garantiaCodigo: string | null; montoCobrado: number | null; metodoPago: string | null } | null =
    esDevolucion
      ? montoEntrega.trim() === ""
        ? { garantiaCodigo: null, montoCobrado: null, metodoPago: null }
        : montoEntregaValido !== null && metodoPagoEntrega !== ""
          ? { garantiaCodigo: null, montoCobrado: montoEntregaValido, metodoPago: metodoPagoEntrega }
          : null
      : garantiaEntrega !== "" && metodoPagoEntrega !== "" && montoEntregaValido !== null
        ? { garantiaCodigo: garantiaEntrega, montoCobrado: montoEntregaValido, metodoPago: metodoPagoEntrega }
        : null;
  const puedeEnviarEntrega = !entregando && datosDeEntrega !== null;
  // Los botones del presupuesto (crear, editar, enviar, eliminar, responder) solo mientras se presupuesta: nunca en una
  // orden lista para retirar, devuelta, entregada o cancelada (mismo criterio que el backend).
  const presupuestoEditable = orden !== null && ESTADOS_CON_PRESUPUESTO_EDITABLE.includes(orden.estado);
  const puedeEditarPresupuesto = puedePresupuestar && presupuestoEditable;
  const vigenteEsBorrador = presupuestoVigente !== null && esBorrador(presupuestoVigente);

  /** Acciones de estado que corresponden al estado de la orden y a los permisos de quien la mira (SDD §6). */
  const acciones: AccionDeOrden[] = [];
  if (orden) {
    switch (orden.estado) {
      case "esperando_recepcion":
        if (puedeRecepcion) {
          acciones.push({
            clave: "recibir",
            etiqueta: "Dispositivo recibido",
            descripcion: "El equipo ya está en el taller, esperando diagnóstico.",
            alElegir: () => void ejecutarAccion("recibir", (t) => marcarRecibido(t, id)),
          });
        }
        if (puedeCancelar) {
          acciones.push({
            clave: "cancelar",
            etiqueta: "Cancelar pedido",
            descripcion: "El equipo nunca llegó: el pedido se cierra.",
            secundaria: true,
            alElegir: () => abrirDialogo("cancelar"),
          });
        }
        break;
      case "recibido":
        if (puedeTrabajoTecnico) {
          acciones.push({
            clave: "diagnosticar",
            etiqueta: "Empezar a diagnosticar",
            descripcion: "Tomás el equipo y empezás a probarlo.",
            alElegir: () => void ejecutarAccion("diagnosticar", (t) => iniciarDiagnostico(t, id)),
          });
        }
        if (puedeCancelar) {
          acciones.push({
            clave: "cancelar",
            etiqueta: "Cancelar",
            descripcion: "La orden se cierra sin reparar el equipo.",
            secundaria: true,
            alElegir: () => abrirDialogo("cancelar"),
          });
        }
        break;
      case "diagnosticando":
        // Con el formulario del presupuesto abierto no hace falta ofrecer abrirlo otra vez.
        if (puedePresupuestar && modoPresupuesto === null) {
          acciones.push({
            clave: "presupuestar",
            etiqueta: "Presupuestar reparación",
            descripcion: "Armá el presupuesto para que el cliente lo apruebe.",
            alElegir: () => abrirFormularioPresupuesto(presupuestoVigente ? "editar" : "crear"),
          });
        }
        if (puedeTrabajoTecnico) {
          acciones.push({
            clave: "no_realizar",
            etiqueta: "No realizarlo",
            descripcion: "No hay solución: el cliente verá tu informe y una disculpa.",
            secundaria: true,
            alElegir: () => abrirDialogo("no_realizar"),
          });
        }
        break;
      // Esperando aprobación no tiene botones acá: lo responde el cliente y el presupuesto se edita en su sección.
      case "aprobado":
        if (puedeTrabajoTecnico) {
          acciones.push({
            clave: "terminar",
            etiqueta: "Reparación terminada",
            descripcion: "Avisá al cliente que puede retirarlo.",
            alElegir: () => abrirDialogo("terminar"),
          });
        }
        break;
      case "listo_para_retirar":
      case "devolucion_sin_reparar":
        if (puedeRecepcion && !mostrandoEntrega) {
          acciones.push({
            clave: "entregar",
            etiqueta: "Dispositivo entregado",
            descripcion: "El cliente retiró el equipo.",
            alElegir: () => {
              setErrorEntrega(null);
              setMostrandoEntrega(true);
            },
          });
        }
        break;
    }
  }

  return (
    <main className="shell shell-wide">
      <header className="panel-head">
        <Marca />
        <SessionBar />
      </header>

      <BackLink href="/reparaciones">Volver a reparaciones</BackLink>

      {!estado && (
        <p className="gate-message" role="status">
          Cargando orden…
        </p>
      )}
      {estado?.kind === "noEncontrada" && (
        <p className="form-error" role="alert">
          No se encontró la orden.
        </p>
      )}
      {estado?.kind === "sinPermiso" && (
        <p className="form-error" role="alert">
          Tu rol no permite ver reparaciones.
        </p>
      )}
      {estado?.kind === "error" && (
        <p className="form-error" role="alert">
          No se pudo cargar la orden. Verificá que el backend esté corriendo e intentá de nuevo.
        </p>
      )}

      {orden && estado?.kind === "listo" && (
        <>
          <div className="orden-cabecera">
            <h1 className="orden-numero">Orden {orden.numero}</h1>
            <span className="estado-chip" data-estado={orden.estado}>
              {nombreDeEstado(orden.estado)}
            </span>
          </div>
          <p className="orden-sub">
            <Link href={`/clientes/${orden.cliente.id}`}>
              {orden.cliente.apellido}, {orden.cliente.nombre}
            </Link>{" "}
            <span className="client-meta">{orden.cliente.telefono}</span>{" "}
            {orden.solicitudWeb && <span className="estado-chip orden-etiqueta">Pedido web</span>}
          </p>

          {plazo && (
            <p className={plazo.vencido ? "aviso-destacado" : "list-count"} role={plazo.vencido ? "alert" : undefined}>
              {plazo.texto}
            </p>
          )}

          <DatosPedidoWeb orden={orden} />

          {orden.noEnciende && (
            <p className="aviso-destacado" role="alert">
              El equipo no enciende: no se pudo revisar el resto y no se pudo estimar una fecha de entrega.
            </p>
          )}

          <section aria-label="Estado de la orden" className="history">
            <h2 className="client-form-title">Estado</h2>
            {ESTADOS_FINALES.includes(orden.estado) ? (
              <p className="list-count">{nombreDeEstado(orden.estado)} es un estado final: la orden ya no cambia de estado.</p>
            ) : (
              <>
                {orden.estado === "esperando_aprobacion" && (
                  <>
                    <p className="list-count">Esperando que el cliente responda desde su código de seguimiento.</p>
                    {puedePresupuestar && (
                      <p className="client-meta">
                        Para cambiarlo, usá &quot;Editar presupuesto&quot; más abajo: se arma una versión nueva y el cliente la
                        tiene que aprobar otra vez.
                      </p>
                    )}
                  </>
                )}
                {acciones.length > 0 ? (
                  <ul className="acciones-orden" aria-label="Acciones de la orden">
                    {acciones.map((accion) => (
                      <li key={accion.clave} className="accion-orden">
                        <button
                          type="button"
                          className={accion.secundaria ? "btn btn-quiet" : "btn"}
                          aria-describedby={`accion-${accion.clave}-descripcion`}
                          disabled={accionEnCurso !== null || dialogo !== null || !puedeGuardar}
                          title={sinConexion}
                          onClick={accion.alElegir}
                        >
                          {accionEnCurso === accion.clave ? "Guardando…" : accion.etiqueta}
                        </button>
                        <p id={`accion-${accion.clave}-descripcion`} className="client-meta">
                          {accion.descripcion}
                        </p>
                      </li>
                    ))}
                  </ul>
                ) : (
                  orden.estado !== "esperando_aprobacion" &&
                  !mostrandoEntrega && <p className="list-count">No hay otros cambios de estado disponibles.</p>
                )}
                {dialogo === "no_realizar" && (
                  <div className="accion-dialogo" role="dialog" aria-label="No realizar la reparación">
                    <div className="field">
                      <label htmlFor="informe-no-realizado">Informe para el cliente</label>
                      <textarea
                        id="informe-no-realizado"
                        rows={4}
                        required
                        minLength={LARGO_MINIMO_INFORME}
                        maxLength={LARGO_MAXIMO_INFORME}
                        value={informe}
                        disabled={accionEnCurso !== null}
                        aria-describedby="informe-no-realizado-ayuda"
                        onChange={(e) => setInforme(e.target.value)}
                      />
                      <p id="informe-no-realizado-ayuda" className="client-meta">
                        Contale qué encontraste y por qué no se puede reparar: lo va a leer en su seguimiento. Mínimo{" "}
                        {LARGO_MINIMO_INFORME} caracteres.
                      </p>
                    </div>
                    <div className="form-actions">
                      <button
                        type="button"
                        className="btn"
                        disabled={accionEnCurso !== null || informe.trim().length < LARGO_MINIMO_INFORME || !puedeGuardar}
                        title={sinConexion}
                        onClick={() => void ejecutarAccion("no_realizar", (t) => noRealizar(t, id, informe.trim()))}
                      >
                        {accionEnCurso === "no_realizar" ? "Guardando…" : "Confirmar"}
                      </button>
                      <button type="button" className="btn btn-quiet" disabled={accionEnCurso !== null} onClick={cerrarDialogo}>
                        Volver
                      </button>
                    </div>
                  </div>
                )}
                {dialogo === "terminar" && (
                  <div className="accion-dialogo" role="dialog" aria-label="Reparación terminada">
                    <label className="casilla-confirmacion">
                      <input
                        type="checkbox"
                        required
                        checked={testeoConfirmado}
                        disabled={accionEnCurso !== null}
                        onChange={(e) => setTesteoConfirmado(e.target.checked)}
                      />
                      Confirmo que la reparación está terminada y que el equipo se volvió a testear
                    </label>
                    <div className="form-actions">
                      <button
                        type="button"
                        className="btn"
                        disabled={accionEnCurso !== null || !testeoConfirmado || !puedeGuardar}
                        title={sinConexion}
                        onClick={() => void ejecutarAccion("terminar", (t) => terminarReparacion(t, id))}
                      >
                        {accionEnCurso === "terminar" ? "Guardando…" : "Confirmar"}
                      </button>
                      <button type="button" className="btn btn-quiet" disabled={accionEnCurso !== null} onClick={cerrarDialogo}>
                        Volver
                      </button>
                    </div>
                  </div>
                )}
                {dialogo === "cancelar" && (
                  <div className="accion-dialogo" role="dialog" aria-label="Cancelar la orden">
                    <p>¿Cancelar la orden? Es un estado final: no se puede deshacer.</p>
                    <div className="form-actions">
                      <button
                        type="button"
                        className="btn"
                        disabled={accionEnCurso !== null || !puedeGuardar}
                        title={sinConexion}
                        onClick={() => void ejecutarAccion("cancelar", (t) => cancelarOrden(t, id))}
                      >
                        {accionEnCurso === "cancelar" ? "Cancelando…" : "Sí, cancelar la orden"}
                      </button>
                      <button type="button" className="btn btn-quiet" disabled={accionEnCurso !== null} onClick={cerrarDialogo}>
                        Volver
                      </button>
                    </div>
                  </div>
                )}
              </>
            )}
            {errorEstado && (
              <p className="form-error" role="alert">
                {errorEstado}
              </p>
            )}
          </section>

          <dl className="detail-list">
            <div>
              <dt>Equipo</dt>
              <dd>
                {orden.equipo.marca} {orden.equipo.modelo}
                <span className="client-meta">
                  {" "}
                  {[orden.equipo.almacenamiento, orden.equipo.color, orden.equipo.imeiSerieEnmascarado].filter(Boolean).join(" · ")}
                </span>
              </dd>
            </div>
            <div>
              <dt>Problema que cuenta el cliente</dt>
              <dd className="texto-largo">{orden.problemaInformado}</dd>
            </div>
            {orden.informeNoRealizado && (
              <div>
                <dt>Informe para el cliente (no se realiza)</dt>
                <dd className="texto-largo">{orden.informeNoRealizado}</dd>
              </div>
            )}
            <div>
              <dt>Tipo de reparación</dt>
              <dd>
                {orden.tiposReparacion
                  .map((t) => (t === "otro" && orden.otroTipoDescripcion ? `Otro: ${orden.otroTipoDescripcion}` : nombreDeTipo(t)))
                  .join(", ")}
              </dd>
            </div>
            <div>
              <dt>Técnico</dt>
              <dd>{orden.tecnico?.nombre ?? "Sin asignar"}</dd>
            </div>
            {orden.checklist && Object.keys(orden.checklist.items).length > 0 && (
              <div>
                <dt>Checklist de ingreso</dt>
                <dd>
                  <ul className="checklist-resultado">
                    {CHECKLIST_CATALOGO.filter((item) => item.codigo in orden.checklist.items).map((item) => (
                      <li key={item.codigo}>
                        {item.nombre}: <strong>{orden.checklist.items[item.codigo] ? "sí" : "no"}</strong>
                      </li>
                    ))}
                  </ul>
                  {orden.checklist.saludBateria !== null && (
                    <p className="client-meta">Salud de batería: {orden.checklist.saludBateria}%</p>
                  )}
                  {orden.checklist.notas && <p className="client-meta texto-largo">Notas: {orden.checklist.notas}</p>}
                </dd>
              </div>
            )}
            <div>
              <dt>Entrega estimada</dt>
              <dd>
                {orden.noEnciende ? (
                  <div className="fecha-no-determinable">
                    <p className="fecha-no-determinable-valor">No se puede determinar</p>
                    <p className="client-meta">Razón: {RAZON_SIN_FECHA}</p>
                  </div>
                ) : orden.fechaEstimadaEntrega ? (
                  <>
                    {formatearFecha(orden.fechaEstimadaEntrega)}
                    <span className="client-meta aviso-fecha">{AVISO_FECHA_ESTIMADA}</span>
                  </>
                ) : (
                  "Sin fecha estimada"
                )}
              </dd>
            </div>
            <div>
              <dt>Desbloqueo</dt>
              <dd>
                {!orden.desbloqueoTipo ? (
                  "No lo dejó"
                ) : desbloqueo ? (
                  desbloqueo.tipo === "patron" ? (
                    <PatronDesbloqueo puntos={desbloqueo.valor.split("-").map(Number)} etiqueta="Patrón guardado" />
                  ) : (
                    <code className="desbloqueo-valor" aria-label="Código de desbloqueo">
                      {desbloqueo.valor}
                    </code>
                  )
                ) : (
                  <span className="desbloqueo-oculto">
                    {NOMBRES_DESBLOQUEO[orden.desbloqueoTipo]} guardado
                    {puedeVerDesbloqueo && (
                      <button type="button" className="btn btn-quiet" onClick={() => void mostrarDesbloqueo()}>
                        Ver {NOMBRES_DESBLOQUEO[orden.desbloqueoTipo].toLowerCase()}
                      </button>
                    )}
                  </span>
                )}
                {errorDesbloqueo && (
                  <span className="form-error" role="alert">
                    {errorDesbloqueo}
                  </span>
                )}
              </dd>
            </div>
            <div>
              <dt>Ingreso</dt>
              <dd>
                {formatoFechaHora.format(new Date(orden.creadoEn))}
                {orden.creadoPor ? ` por ${orden.creadoPor}` : ""}
              </dd>
            </div>
          </dl>

          {puedeEditarDatosTecnicos && datosTecnicos && (
            <section aria-label="Datos técnicos" className="history">
              <h2 className="client-form-title">Datos técnicos</h2>
              <div className="field">
                <label htmlFor="dt-pruebas">Pruebas realizadas</label>
                <textarea
                  id="dt-pruebas"
                  rows={3}
                  value={datosTecnicos.pruebas}
                  disabled={guardandoDatosTecnicos}
                  onChange={(e) => cambiarTextoTecnico("pruebas", e.target.value)}
                />
              </div>
              <div className="field">
                <label htmlFor="dt-diagnostico">Diagnóstico</label>
                <textarea
                  id="dt-diagnostico"
                  rows={3}
                  value={datosTecnicos.diagnostico}
                  disabled={guardandoDatosTecnicos}
                  onChange={(e) => cambiarTextoTecnico("diagnostico", e.target.value)}
                />
              </div>
              <div className="field">
                <label htmlFor="dt-mediciones">Mediciones</label>
                <textarea
                  id="dt-mediciones"
                  rows={3}
                  value={datosTecnicos.mediciones}
                  disabled={guardandoDatosTecnicos}
                  onChange={(e) => cambiarTextoTecnico("mediciones", e.target.value)}
                />
              </div>
              <div className="field">
                <label htmlFor="dt-componente">Componentes afectados</label>
                {datosTecnicos.componentesAfectados.length > 0 && (
                  <div className="chips" role="list" aria-label="Componentes afectados">
                    {datosTecnicos.componentesAfectados.map((componente) => (
                      <span key={componente} className="chip" role="listitem">
                        <span>
                          {componente}{" "}
                          <button
                            type="button"
                            className="chip-quitar"
                            aria-label={`Quitar ${componente}`}
                            disabled={guardandoDatosTecnicos}
                            onClick={() => quitarComponente(componente)}
                          >
                            ×
                          </button>
                        </span>
                      </span>
                    ))}
                  </div>
                )}
                <div className="form-actions">
                  <input
                    id="dt-componente"
                    value={nuevoComponente}
                    disabled={guardandoDatosTecnicos}
                    placeholder="Ej.: conector de carga"
                    onChange={(e) => setNuevoComponente(e.target.value)}
                    onKeyDown={(e) => {
                      if (e.key === "Enter") {
                        e.preventDefault();
                        agregarComponente();
                      }
                    }}
                  />
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={!nuevoComponente.trim() || guardandoDatosTecnicos}
                    onClick={agregarComponente}
                  >
                    Agregar
                  </button>
                </div>
              </div>
              <div className="field">
                <label htmlFor="dt-trabajo-realizado">Trabajo realizado</label>
                <textarea
                  id="dt-trabajo-realizado"
                  rows={3}
                  value={datosTecnicos.trabajoRealizado}
                  disabled={guardandoDatosTecnicos}
                  onChange={(e) => cambiarTextoTecnico("trabajoRealizado", e.target.value)}
                />
              </div>
              <div className="field">
                <label htmlFor="dt-notas">Notas internas</label>
                <p className="client-meta">Privadas: no las ve el cliente.</p>
                <textarea
                  id="dt-notas"
                  rows={3}
                  value={datosTecnicos.notasInternas}
                  disabled={guardandoDatosTecnicos}
                  onChange={(e) => cambiarTextoTecnico("notasInternas", e.target.value)}
                />
              </div>
              <div className="form-actions">
                <button
                  type="button"
                  className="btn"
                  disabled={guardandoDatosTecnicos || !puedeGuardar}
                  title={sinConexion}
                  onClick={() => void guardarDatosTecnicos()}
                >
                  {guardandoDatosTecnicos ? "Guardando…" : "Guardar datos técnicos"}
                </button>
              </div>
              {errorDatosTecnicos && (
                <p className="form-error" role="alert">
                  {errorDatosTecnicos}
                </p>
              )}
            </section>
          )}

          <section aria-label="Presupuesto" className="history">
            <h2 className="client-form-title">Presupuesto</h2>
            {presupuestoVigente ? (
              <div>
                <p>
                  <strong>Versión {presupuestoVigente.numero}</strong>
                  {vigenteEsBorrador && <span className="version-borrador">Borrador</span>}
                </p>
                {vigenteEsBorrador && <p className="client-meta">El cliente todavía no lo ve: falta enviarlo.</p>}
                <ul className="checklist-resultado" aria-label="Ítems del presupuesto vigente">
                  {presupuestoVigente.items.map((item, i) => {
                    const detalle = detalleDeRepuesto(item);
                    return (
                      <li key={i}>
                        {textoDeItem(item)} — {formatearMonto(item.monto)}
                        {detalle && <span className="client-meta presupuesto-item-detalle">{detalle}</span>}
                      </li>
                    );
                  })}
                </ul>
                <p>
                  Total: <strong>{formatearMonto(presupuestoVigente.total)}</strong>
                </p>
                <RepuestosReservados reservas={orden.repuestosReservados ?? []} />
                <p className="client-meta">
                  Creado{presupuestoVigente.creadoPor ? ` por ${presupuestoVigente.creadoPor}` : ""} el{" "}
                  {formatoFechaHora.format(new Date(presupuestoVigente.creadoEn))}
                </p>
                {presupuestoVigente.respuestaAprobada !== null && (
                  <p className={presupuestoVigente.respuestaAprobada ? "client-meta" : "form-error"}>
                    {presupuestoVigente.respuestaAprobada ? "Aprobado" : "Rechazado"}
                    {presupuestoVigente.respondidoDesdePortal
                      ? " por el cliente desde el portal"
                      : presupuestoVigente.respondidoPor
                        ? ` por ${presupuestoVigente.respondidoPor}`
                        : ""}
                    {presupuestoVigente.respondidoEn
                      ? ` el ${formatoFechaHora.format(new Date(presupuestoVigente.respondidoEn))}`
                      : ""}
                  </p>
                )}
                {puedePresupuestar &&
                  orden.estado === "esperando_aprobacion" &&
                  !vigenteEsBorrador &&
                  presupuestoVigente.respuestaAprobada === null && (
                  <div className="form-actions" role="group" aria-label="Respuesta del cliente">
                    <button
                      type="button"
                      className="btn"
                      disabled={respondiendo !== null || !puedeGuardar}
                      title={sinConexion}
                      onClick={() => void responder(true)}
                    >
                      {respondiendo === "aprobar" ? "Aprobando…" : "Aprobar"}
                    </button>
                    <button
                      type="button"
                      className="btn btn-quiet"
                      disabled={respondiendo !== null || !puedeGuardar}
                      title={sinConexion}
                      onClick={() => void responder(false)}
                    >
                      {respondiendo === "rechazar" ? "Rechazando…" : "Rechazar"}
                    </button>
                  </div>
                )}
                {errorRespuesta && (
                  <p className="form-error" role="alert">
                    {errorRespuesta}
                  </p>
                )}
                {puedeEditarPresupuesto && modoPresupuesto === null && !confirmandoEliminar && (
                  <div className="form-actions" role="group" aria-label="Acciones del presupuesto">
                    {vigenteEsBorrador && (
                      <button
                        type="button"
                        className="btn btn-enviar"
                        disabled={enviandoBorrador || !puedeGuardar}
                        title={sinConexion}
                        onClick={() => void enviarBorrador()}
                      >
                        {enviandoBorrador ? "Enviando…" : "Enviar presupuesto"}
                      </button>
                    )}
                    <button type="button" className="btn btn-quiet" onClick={() => abrirFormularioPresupuesto("editar")}>
                      Editar presupuesto
                    </button>
                    {/* Uno aprobado no se elimina: para cambiarlo se edita (se crea una versión nueva). */}
                    {presupuestoVigente.respuestaAprobada !== true && (
                      <button
                        type="button"
                        className="btn btn-quiet"
                        onClick={() => {
                          setErrorEliminar(null);
                          setConfirmandoEliminar(true);
                        }}
                      >
                        Eliminar presupuesto
                      </button>
                    )}
                  </div>
                )}
                {confirmandoEliminar && (
                  <div className="presupuesto-confirmacion">
                    <p>¿Eliminar el presupuesto vigente? Queda registrado en el historial.</p>
                    <div className="form-actions">
                      <button
                        type="button"
                        className="btn"
                        disabled={eliminandoPresupuesto || !puedeGuardar}
                        title={sinConexion}
                        onClick={() => void eliminarPresupuesto()}
                      >
                        {eliminandoPresupuesto ? "Eliminando…" : "Sí, eliminar"}
                      </button>
                      <button
                        type="button"
                        className="btn btn-quiet"
                        disabled={eliminandoPresupuesto}
                        onClick={() => setConfirmandoEliminar(false)}
                      >
                        Cancelar
                      </button>
                    </div>
                  </div>
                )}
                {errorEnvio && (
                  <p className="form-error" role="alert">
                    {errorEnvio}
                  </p>
                )}
                {errorEliminar && (
                  <p className="form-error" role="alert">
                    {errorEliminar}
                  </p>
                )}
                {versionesAnteriores.length > 0 && (
                  <details className="presupuesto-versiones">
                    <summary>Versiones anteriores ({versionesAnteriores.length})</summary>
                    <ol className="history-list" aria-label="Versiones anteriores del presupuesto">
                      {versionesAnteriores.map((v) => (
                        <li key={v.id} className="history-item">
                          <p className="history-head">
                            <span>
                              Versión {v.numero}: <strong>{formatearMonto(v.total)}</strong>
                              {v.eliminadaEn ? (
                                <span className="version-eliminada">Eliminada</span>
                              ) : (
                                esBorrador(v) && <span className="version-borrador">Borrador</span>
                              )}
                            </span>
                            <span className="client-meta">
                              {v.creadoPor ? ` por ${v.creadoPor}` : ""} · {formatoFechaHora.format(new Date(v.creadoEn))}
                            </span>
                          </p>
                        </li>
                      ))}
                    </ol>
                  </details>
                )}
                {errorVersiones && (
                  <p className="form-error" role="alert">
                    {errorVersiones}
                  </p>
                )}
              </div>
            ) : (
              <>
                <p className="list-count">Todavía no se presupuestó esta orden.</p>
                {puedeEditarPresupuesto && modoPresupuesto === null && (
                  <div className="form-actions">
                    <button type="button" className="btn" onClick={() => abrirFormularioPresupuesto("crear")}>
                      Crear presupuesto
                    </button>
                  </div>
                )}
              </>
            )}

            {puedeEditarPresupuesto && modoPresupuesto !== null && (
              <div
                className="presupuesto-form"
                aria-label={modoPresupuesto === "editar" ? "Editar presupuesto" : "Crear presupuesto"}
                role="group"
              >
                {modoPresupuesto === "editar" && presupuestoVigente?.respuestaAprobada === true && (
                  <p className="presupuesto-aviso">Al enviarlo, el cliente va a tener que aprobarlo de nuevo.</p>
                )}
                {filasPresupuesto.map((fila, i) => {
                  const faltante = mostrarFaltantes ? faltanteDeFila(fila, ajustes) : null;
                  const idFaltante = `presupuesto-fila-${fila.clave}-faltante`;
                  return (
                    <div key={fila.clave} className="presupuesto-fila" role="group" aria-label={`Ítem ${i + 1}`}>
                      <div className="form-actions">
                        <select
                          aria-label="Tipo"
                          value={fila.tipo}
                          disabled={guardandoPresupuesto}
                          onChange={(e) => cambiarFilaPresupuesto(fila.clave, "tipo", e.target.value)}
                        >
                          {TIPOS_DE_ITEM_PRESUPUESTO.map((t) => (
                            <option key={t.codigo} value={t.codigo}>
                              {t.nombre}
                            </option>
                          ))}
                        </select>
                        {fila.tipo === TIPO_REPUESTO && (
                          <select
                            aria-label="Origen del repuesto"
                            value={fila.origen}
                            disabled={guardandoPresupuesto}
                            onChange={(e) => cambiarOrigenDeFila(fila.clave, e.target.value as FilaPresupuesto["origen"])}
                          >
                            <option value="compra">A comprar</option>
                            <option value="stock">Del stock</option>
                          </select>
                        )}
                        {/* La mano de obra lleva solo el monto: descripción, marca, calidad y proveedor son de los repuestos a comprar. */}
                        {fila.tipo === TIPO_REPUESTO && !esDelStock(fila) && (
                          <>
                            <input
                              aria-label="Descripción"
                              value={fila.descripcion}
                              disabled={guardandoPresupuesto}
                              placeholder="Ej.: módulo de pantalla"
                              onChange={(e) => cambiarFilaPresupuesto(fila.clave, "descripcion", e.target.value)}
                            />
                            <input
                              aria-label="Marca"
                              required
                              maxLength={100}
                              value={fila.marca}
                              disabled={guardandoPresupuesto}
                              placeholder="Marca"
                              aria-invalid={(faltante !== null && fila.marca.trim() === "") || undefined}
                              aria-describedby={faltante ? idFaltante : undefined}
                              onChange={(e) => cambiarFilaPresupuesto(fila.clave, "marca", e.target.value)}
                            />
                            <input
                              aria-label="Calidad"
                              list="calidades-repuesto"
                              maxLength={50}
                              value={fila.calidad}
                              disabled={guardandoPresupuesto}
                              placeholder="Calidad (opcional)"
                              onChange={(e) => cambiarFilaPresupuesto(fila.clave, "calidad", e.target.value)}
                            />
                            <SelectorDeProveedor
                              valor={fila.proveedor}
                              onCambio={(valor) => cambiarProveedorDeFila(fila.clave, valor)}
                              obtenerToken={obtenerToken}
                              disabled={guardandoPresupuesto}
                              invalido={faltante !== null && fila.proveedor.proveedor === null}
                              descripcionId={faltante ? idFaltante : undefined}
                            />
                            <input
                              aria-label="Costo"
                              type="number"
                              min="0"
                              step="0.01"
                              inputMode="decimal"
                              value={fila.costo}
                              disabled={guardandoPresupuesto}
                              placeholder={ajustes.bloqueado ? "Costo" : "Costo (opcional)"}
                              aria-invalid={(faltante !== null && ajustes.bloqueado && fila.costo.trim() === "") || undefined}
                              onChange={(e) => cambiarFilaPresupuesto(fila.clave, "costo", e.target.value)}
                            />
                          </>
                        )}
                        {esDelStock(fila) && fila.stock && (
                          <>
                            <span className="presupuesto-stock-elegido">
                              {fila.stock.nombre}
                              {fila.stock.disponible !== null && (
                                <span className="client-meta">
                                  {" "}
                                  — {fila.stock.disponible === 0 ? "sin stock" : `disponible ${fila.stock.disponible}`}
                                </span>
                              )}
                            </span>
                            <input
                              aria-label="Cantidad"
                              className="presupuesto-cantidad"
                              type="number"
                              min="1"
                              max={CANTIDAD_MAXIMA_REPUESTO}
                              step="1"
                              inputMode="numeric"
                              value={fila.cantidad}
                              disabled={guardandoPresupuesto}
                              aria-invalid={cantidadDeFila(fila) === null || undefined}
                              onChange={(e) => cambiarFilaPresupuesto(fila.clave, "cantidad", e.target.value)}
                            />
                            <button
                              type="button"
                              className="btn btn-quiet"
                              disabled={guardandoPresupuesto}
                              onClick={() => cambiarOrigenDeFila(fila.clave, "compra")}
                            >
                              Cambiar
                            </button>
                          </>
                        )}
                        <span className="presupuesto-monto">
                          <span className="presupuesto-monto-signo" aria-hidden="true">
                            $
                          </span>
                          {ajustes.bloqueado && (esManoDeObra(fila) || fila.tipo === TIPO_REPUESTO) ? (
                            <input
                              aria-label="Monto"
                              className="presupuesto-monto-input"
                              value={montoDeFila(fila, ajustes) > 0 ? String(montoDeFila(fila, ajustes)) : ""}
                              placeholder={esDelStock(fila) ? "Lo calcula el sistema" : ""}
                              title="Monto regulado: lo fija el local"
                              readOnly
                              disabled
                            />
                          ) : (
                            <input
                              aria-label="Monto"
                              className="presupuesto-monto-input"
                              type="number"
                              min="0"
                              step="0.01"
                              inputMode="decimal"
                              value={fila.monto}
                              placeholder={
                                fila.tipo === TIPO_REPUESTO
                                  ? sugeridoDeFila(fila, ajustes) !== null
                                    ? String(sugeridoDeFila(fila, ajustes))
                                    : esDelStock(fila)
                                      ? "Sugerido"
                                      : ""
                                  : ""
                              }
                              disabled={guardandoPresupuesto}
                              onChange={(e) => cambiarFilaPresupuesto(fila.clave, "monto", e.target.value)}
                            />
                          )}
                        </span>
                        <button
                          type="button"
                          className="btn btn-quiet"
                          disabled={guardandoPresupuesto || filasPresupuesto.length === 1}
                          onClick={() => quitarFilaPresupuesto(fila.clave)}
                        >
                          Quitar fila
                        </button>
                      </div>
                      {esDelStock(fila) && !fila.stock && (
                        <BuscadorDeRepuestoDelStock
                          idCampo={`presupuesto-fila-${fila.clave}-buscar`}
                          obtenerToken={obtenerToken}
                          disabled={guardandoPresupuesto}
                          onElegir={(repuesto) => elegirRepuestoDeFila(fila.clave, repuesto)}
                        />
                      )}
                      {fila.tipo === TIPO_REPUESTO && (
                        <p className="client-meta presupuesto-precio">{textoDePrecio(fila, ajustes)}</p>
                      )}
                      {faltante && (
                        <p id={idFaltante} className="form-error presupuesto-faltante">
                          {faltante}
                        </p>
                      )}
                    </div>
                  );
                })}
                <datalist id="calidades-repuesto">
                  {CALIDADES_SUGERIDAS.map((calidad) => (
                    <option key={calidad} value={calidad} />
                  ))}
                </datalist>
                <div className="form-actions">
                  <button type="button" className="btn btn-quiet" disabled={guardandoPresupuesto} onClick={agregarFilaPresupuesto}>
                    Agregar ítem
                  </button>
                </div>
                <p aria-live="polite" className="presupuesto-total">
                  Total: <strong>{formatearMonto(totalPresupuestoNuevo)}</strong>
                </p>
                <div className="form-actions">
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={guardandoPresupuesto || !puedeGuardarPresupuesto || !puedeGuardar}
                    title={sinConexion}
                    onClick={() => void guardarPresupuesto(false)}
                  >
                    {guardandoComo === "borrador" ? "Guardando…" : "Guardar borrador"}
                  </button>
                  <button
                    type="button"
                    className="btn btn-enviar"
                    disabled={guardandoPresupuesto || !puedeGuardarPresupuesto || !puedeGuardar}
                    title={sinConexion}
                    onClick={() => void guardarPresupuesto(true)}
                  >
                    {guardandoComo === "enviar" ? "Enviando…" : "Guardar y enviar"}
                  </button>
                  <button
                    type="button"
                    className="btn btn-quiet"
                    disabled={guardandoPresupuesto}
                    onClick={cancelarFormularioPresupuesto}
                  >
                    Cancelar
                  </button>
                </div>
                {hayFaltantes && (
                  <p className="form-error" role="alert">
                    Completá lo que le falta a cada repuesto.
                  </p>
                )}
                {errorPresupuesto && (
                  <p className="form-error" role="alert">
                    {errorPresupuesto}
                  </p>
                )}
              </div>
            )}
          </section>

          {(yaEntregada || (puedeRecepcion && esEntregable && mostrandoEntrega)) && (
            <section aria-label="Entrega" className="history">
              <h2 className="client-form-title">Entrega</h2>
              {yaEntregada ? (
                <dl className="detail-list">
                  <div>
                    <dt>Entregado</dt>
                    <dd>{formatoFechaHora.format(new Date(orden.entregadoEn!))}</dd>
                  </div>
                  <div>
                    <dt>Monto cobrado</dt>
                    <dd>{orden.montoCobrado != null ? formatearMonto(orden.montoCobrado) : "—"}</dd>
                  </div>
                  <div>
                    <dt>Método de pago</dt>
                    <dd>{orden.metodoPago ? nombreDeMetodoDePago(orden.metodoPago) : "—"}</dd>
                  </div>
                  <div>
                    <dt>Garantía</dt>
                    <dd>
                      {orden.garantiaCodigo ? nombreDeGarantia(orden.garantiaCodigo) : "—"}
                      {orden.garantiaVenceEn && (
                        <span className="client-meta"> · vence el {formatearFecha(orden.garantiaVenceEn)}</span>
                      )}
                    </dd>
                  </div>
                </dl>
              ) : (
                <>
                  {esDevolucion && (
                    <p className="client-meta">
                      Se devuelve sin reparar: no lleva garantía y el cobro es opcional (por ejemplo, la revisión).
                    </p>
                  )}
                  {!esDevolucion && (
                    <div className="field">
                      <label htmlFor="entrega-garantia">Garantía</label>
                      <select
                        id="entrega-garantia"
                        value={garantiaEntrega}
                        disabled={entregando}
                        onChange={(e) => setGarantiaEntrega(e.target.value)}
                      >
                        <option value="">Elegí la garantía</option>
                        {OPCIONES_DE_GARANTIA.map((g) => (
                          <option key={g.codigo} value={g.codigo}>
                            {g.nombre}
                          </option>
                        ))}
                      </select>
                    </div>
                  )}
                  <div className="field">
                    <label htmlFor="entrega-monto">{esDevolucion ? "Monto cobrado (opcional)" : "Monto cobrado"}</label>
                    <input
                      id="entrega-monto"
                      type="number"
                      min="0"
                      step="0.01"
                      inputMode="decimal"
                      value={montoEntrega}
                      disabled={entregando}
                      onChange={(e) => setMontoEntrega(e.target.value)}
                    />
                  </div>
                  <div className="field">
                    <label htmlFor="entrega-metodo-pago">Método de pago</label>
                    <select
                      id="entrega-metodo-pago"
                      value={metodoPagoEntrega}
                      disabled={entregando}
                      onChange={(e) => setMetodoPagoEntrega(e.target.value)}
                    >
                      <option value="">Elegí el método de pago</option>
                      {METODOS_DE_PAGO.map((m) => (
                        <option key={m.codigo} value={m.codigo}>
                          {m.nombre}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div className="form-actions">
                    <button
                      type="button"
                      className="btn"
                      disabled={!puedeEnviarEntrega || !puedeGuardar}
                      title={sinConexion}
                      onClick={() => void entregar()}
                    >
                      {entregando ? "Entregando…" : "Entregar equipo"}
                    </button>
                    <button
                      type="button"
                      className="btn btn-quiet"
                      disabled={entregando}
                      onClick={() => {
                        setMostrandoEntrega(false);
                        setErrorEntrega(null);
                      }}
                    >
                      Cancelar
                    </button>
                  </div>
                  {errorEntrega && (
                    <p className="form-error" role="alert">
                      {errorEntrega}
                    </p>
                  )}
                </>
              )}
            </section>
          )}

          <section aria-label="Fotos del equipo" className="history">
            <h2 className="client-form-title">Fotos</h2>
            {fotos.length > 0 && token && (
              <div className="fotos-galeria">
                {fotos.map((foto, indice) => (
                  <div key={foto.id}>
                    <FotoMiniatura token={token} ordenId={id} foto={foto} />
                    {puedeQuitarFotos &&
                      fotosEditables &&
                      (confirmandoQuitarFoto === foto.id ? (
                        <>
                          <button
                            type="button"
                            className="btn btn-quiet btn-small"
                            disabled={quitandoFoto || !puedeGuardar}
                            title={sinConexion}
                            onClick={() => void quitarFotoDeLaOrden(foto.id)}
                          >
                            Sí, quitar
                          </button>
                          <button type="button" className="btn btn-quiet btn-small" onClick={() => setConfirmandoQuitarFoto(null)}>
                            No
                          </button>
                        </>
                      ) : (
                        <button
                          type="button"
                          className="btn btn-quiet btn-small"
                          onClick={() => setConfirmandoQuitarFoto(foto.id)}
                          aria-label={`Quitar la foto ${indice + 1}`}
                        >
                          Quitar
                        </button>
                      ))}
                  </div>
                ))}
              </div>
            )}
            <label className="btn btn-quiet fotos-boton" title={sinConexion} aria-disabled={puedeGuardar ? undefined : true}>
              {subiendoFoto ? "Subiendo…" : "Agregar fotos"}
              <input
                type="file"
                accept="image/jpeg,image/png,image/webp"
                multiple
                disabled={subiendoFoto || !puedeGuardar}
                onChange={(e) => {
                  // Se copian antes de vaciar el input: la FileList se vacía junto con él.
                  void subirFotos(Array.from(e.target.files ?? []));
                  e.target.value = "";
                }}
                style={{ display: "none" }}
              />
            </label>
            {errorFoto && (
              <p className="form-error" role="alert">
                {errorFoto}
              </p>
            )}
          </section>

          <section aria-label="Historial de la orden" className="history">
            <h2 className="client-form-title">Historial</h2>
            <ol className="history-list">
              {estado.historial.map((r) => (
                <li key={r.id} className="history-item">
                  <p className="history-head">
                    <TextoDeRegistro registro={r} />
                    <span className="client-meta">
                      {autorDeRegistro(r) ? ` por ${autorDeRegistro(r)}` : ""} · {formatoFechaHora.format(new Date(r.fecha))}
                    </span>
                  </p>
                </li>
              ))}
            </ol>
          </section>
        </>
      )}
    </main>
  );
}
