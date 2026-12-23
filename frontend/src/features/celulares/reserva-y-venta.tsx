"use client";

import Link from "next/link";
import { useEffect, useId, useState, type FormEvent } from "react";
import { EnlaceEnTexto } from "@/components/enlace-en-texto";
import { CampoMonto } from "@/components/campo-monto";
import { montoParaCampo, parsearMonto } from "@/features/accesorios/monto";
import { useAuth } from "@/features/auth/auth-provider";
import { numeroWhatsapp } from "@/features/clientes/seguimiento";
import { DialogoConfirmacion } from "@/features/cuenta/dialogo-confirmacion";
import { PrecioFijo } from "@/features/precios/precio-fijo";
import { FALTA_EL_PRECIO, LO_CAMBIA_GESTION } from "@/features/precios/reglas";
import {
  METODOS_DE_PAGO,
  OPCIONES_DE_GARANTIA,
  formatearMonto,
  nombreDeGarantia,
  nombreDeMetodoDePago,
} from "@/features/reparaciones/api";
import { linkDeWhatsApp } from "@/lib/whatsapp";
import { montoEnRango, type Celular } from "./api";
import { BuscadorDeCliente } from "./buscador-cliente";
import { FilaDeGanancia } from "./costos-celular";
import {
  LIMITES_RESERVA,
  calcularSaldo,
  cancelarReserva,
  deCampoFechaHora,
  errorDeReserva,
  extenderReserva,
  obtenerAjustesReservas,
  paraCampoFechaHora,
  reservarCelular,
  senaSugerida,
  textoDeVencimientoDeReserva,
  vencimientoEn,
  vencimientoMaximo,
  venderCelular,
  type AjustesReservas,
  type ClienteDeReserva,
  type PedidoDelCelular,
  type Reserva,
  type Venta,
} from "./reservas-api";
import { AccionesDeSena } from "./sena-por-decidir";
import { tituloSinConexion, usePuedeGuardar } from "@/features/pwa/use-puede-guardar";

/** Valores por defecto del backend si no se pueden leer los ajustes del local. */
const AJUSTES_POR_DEFECTO: AjustesReservas = { porcentajeSena: 20, horasDeReserva: 72 };

const MENSAJE_VENCIMIENTO = `Elegí un vencimiento posterior a ahora y dentro de los ${LIMITES_RESERVA.diasMaximos} días desde que se hizo la reserva.`;

/** Si el vencimiento cae después de ahora y no pasa del máximo (en ms; sin él, 30 días desde ahora). */
function vencimientoValido(vence: Date, maximo?: number): boolean {
  const ahora = Date.now();
  return vence.getTime() > ahora && vence.getTime() <= (maximo ?? vencimientoMaximo(ahora));
}

const formatoFecha = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium", timeStyle: "short" });

function fecha(iso: string) {
  const f = new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoFecha.format(f);
}

const formatoDia = new Intl.DateTimeFormat("es-AR", { dateStyle: "medium" });

/** Un día sin hora ("2027-01-05") se lee como fecha local: con `new Date` sería medianoche UTC y en Argentina mostraría el día anterior. */
function dia(iso: string) {
  const soloDia = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso);
  const f = soloDia ? new Date(Number(soloDia[1]), Number(soloDia[2]) - 1, Number(soloDia[3])) : new Date(iso);
  return Number.isNaN(f.getTime()) ? iso : formatoDia.format(f);
}

const nombreDelEquipo = (c: Pick<Celular, "marca" | "modelo" | "almacenamiento">) => `${c.marca} ${c.modelo} ${c.almacenamiento}`;

/** Lee los ajustes del local una vez; si fallan, usa los valores por defecto (y lo avisa). */
function useAjustesReservas() {
  const { user } = useAuth();
  // `leidosEn`: cuándo llegaron (ms). El vencimiento sugerido se cuenta desde ahí, no desde cada render.
  const [ajustes, setAjustes] = useState<{ valores: AjustesReservas; porDefecto: boolean; leidosEn: number } | null>(null);

  useEffect(() => {
    if (!user) return;
    const controller = new AbortController();
    user
      .getIdToken()
      .then((t) => obtenerAjustesReservas(t, controller.signal))
      .then((valores) => setAjustes({ valores, porDefecto: false, leidosEn: Date.now() }))
      .catch(() => {
        if (controller.signal.aborted) return;
        // Si ya se habían leído (se volvió a la pantalla sin internet), valen esos.
        setAjustes((previos) => previos ?? { valores: AJUSTES_POR_DEFECTO, porDefecto: true, leidosEn: Date.now() });
      });
    return () => controller.abort();
  }, [user]);

  return ajustes;
}

function AvisoAjustesPorDefecto() {
  return (
    <p className="client-meta">
      No se pudieron leer los ajustes de reservas: se usan {AJUSTES_POR_DEFECTO.porcentajeSena} % de seña y{" "}
      {AJUSTES_POR_DEFECTO.horasDeReserva} h de plazo.
    </p>
  );
}

function SelectorDeMetodo({
  id,
  etiqueta,
  valor,
  onCambio,
}: {
  id: string;
  etiqueta: string;
  valor: string;
  onCambio: (valor: string) => void;
}) {
  return (
    <div className="field">
      <label htmlFor={id}>{etiqueta}</label>
      <select id={id} value={valor} onChange={(e) => onCambio(e.target.value)}>
        <option value="">Elegí el método de pago</option>
        {METODOS_DE_PAGO.map((m) => (
          <option key={m.codigo} value={m.codigo}>
            {m.nombre}
          </option>
        ))}
      </select>
    </div>
  );
}

type PropsDeFormulario = {
  celular: Celular;
  onListo: (mensaje: string) => void;
  onCancelar: () => void;
  /** Error que cambia la ficha (otra persona la tocó): se cierra el formulario, se muestra el error y se vuelve a leer. */
  onDesactualizado: (mensaje: string) => void;
};

/** Reservar un celular disponible: cliente, seña (con el porcentaje de los ajustes precargado), método, vencimiento y nota. */
function FormularioReserva({ celular, onListo, onCancelar, onDesactualizado }: PropsDeFormulario) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const ajustes = useAjustesReservas();
  const idSena = useId();
  const idMetodo = useId();
  const idVence = useId();
  const idNota = useId();
  const precio = celular.precioVenta ?? 0;

  const [cliente, setCliente] = useState<ClienteDeReserva | null>(null);
  // null = todavía no se tocó: se muestra la seña sugerida por los ajustes.
  const [senaTexto, setSenaTexto] = useState<string | null>(null);
  const [metodo, setMetodo] = useState("");
  const [venceTexto, setVenceTexto] = useState<string | null>(null);
  const [nota, setNota] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (!ajustes) {
    return (
      <p className="gate-message" role="status">
        Cargando ajustes de reservas…
      </p>
    );
  }

  const porcentaje = ajustes.valores.porcentajeSena;
  const sugerida = senaSugerida(precio, porcentaje);
  const senaVisible = senaTexto ?? montoParaCampo(sugerida);
  // Los ajustes se aplican al llegar, sin pisar lo que ya se escribió.
  const venceVisible = venceTexto ?? paraCampoFechaHora(vencimientoEn(ajustes.leidosEn, ajustes.valores.horasDeReserva));
  const sena = parsearMonto(senaVisible);
  const senaValida = sena !== undefined && !Number.isNaN(sena) && sena > 0 && sena <= precio && montoEnRango(sena);

  async function reservar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    if (!cliente) {
      setError("Elegí el cliente que reserva.");
      return;
    }
    if (sena === undefined || Number.isNaN(sena)) {
      setError('Escribí la seña como "40.000" o "1.500,50".');
      return;
    }
    if (!senaValida) {
      setError("La seña tiene que ser mayor a cero y no puede superar el precio del celular.");
      return;
    }
    if (!metodo) {
      setError("Elegí el método de pago de la seña.");
      return;
    }
    const vence = deCampoFechaHora(venceVisible);
    if (!vence) {
      setError("Elegí la fecha y la hora de vencimiento.");
      return;
    }
    if (!vencimientoValido(vence)) {
      setError(MENSAJE_VENCIMIENTO);
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      const notaLimpia = nota.trim();
      await reservarCelular(await user.getIdToken(), celular.id, {
        clienteId: cliente.id,
        montoSena: sena,
        metodoPagoSena: metodo,
        venceEn: vence.toISOString(),
        ...(notaLimpia ? { nota: notaLimpia } : {}),
      });
      onListo(`Celular reservado para ${cliente.nombre}, con una seña de ${formatearMonto(sena)}.`);
    } catch (e) {
      const resultado = errorDeReserva(e, "No se pudo reservar el celular. Intentá de nuevo.");
      if (resultado.recargar) onDesactualizado(resultado.mensaje);
      else setError(resultado.mensaje);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" aria-label="Reservar celular" onSubmit={(e) => void reservar(e)} noValidate>
      <h3 className="client-form-title">Reservar</h3>
      {ajustes.porDefecto && <AvisoAjustesPorDefecto />}
      <BuscadorDeCliente etiqueta="Cliente" elegido={cliente} onElegir={setCliente} deshabilitado={enviando} />
      <div className="form-grid">
        <CampoMonto
          id={idSena}
          etiqueta="Seña"
          valor={senaVisible}
          onCambio={setSenaTexto}
          requerido
          deshabilitado={enviando}
          descripcion={`${porcentaje} % de ${formatearMonto(precio)} = ${formatearMonto(sugerida)}`}
        />
        <SelectorDeMetodo id={idMetodo} etiqueta="Método de pago de la seña" valor={metodo} onCambio={setMetodo} />
        <div className="field">
          <label htmlFor={idVence}>Vence</label>
          <input
            id={idVence}
            type="datetime-local"
            value={venceVisible}
            disabled={enviando}
            onChange={(e) => setVenceTexto(e.target.value)}
          />
        </div>
      </div>
      {senaValida && (
        <p className="client-meta" role="status">
          Saldo a cobrar al vender: {formatearMonto(calcularSaldo(precio, sena))}
        </p>
      )}
      <div className="field">
        <label htmlFor={idNota}>Nota (opcional)</label>
        <textarea
          id={idNota}
          value={nota}
          maxLength={LIMITES_RESERVA.notaMax}
          disabled={enviando}
          onChange={(e) => setNota(e.target.value)}
        />
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando ? "Reservando…" : "Reservar"}
        </button>
        <button type="button" className="btn btn-quiet" disabled={enviando} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}

/**
 * Vender: precio final (precargado), seña aplicada y saldo en vivo, método del saldo (si queda saldo), garantía y cliente
 * (el de la reserva, o uno opcional; sin él, consumidor final). Antes de registrar se confirma con un resumen. Sin permiso para
 * definir precios se vende al publicado, o al acordado si viene de una reserva.
 */
function FormularioVenta({
  celular,
  reserva,
  puedeDefinirPrecio,
  onListo,
  onCancelar,
  onDesactualizado,
}: PropsDeFormulario & { reserva: Reserva | null; puedeDefinirPrecio: boolean }) {
  const { user } = useAuth();
  const idPrecio = useId();
  const idMetodo = useId();
  const idGarantia = useId();

  const precioPuesto = reserva?.precioAcordado ?? celular.precioVenta;
  const [precioTexto, setPrecioTexto] = useState(() => montoParaCampo(precioPuesto));
  const [metodo, setMetodo] = useState("");
  const [garantia, setGarantia] = useState("");
  const [cliente, setCliente] = useState<ClienteDeReserva | null>(reserva?.cliente ?? null);
  const [confirmando, setConfirmando] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const senaAplicada = reserva?.montoSena ?? 0;
  const precio = puedeDefinirPrecio ? parsearMonto(precioTexto) : (precioPuesto ?? undefined);
  const precioValido = precio !== undefined && !Number.isNaN(precio) && precio > 0 && montoEnRango(precio);
  const saldo = precioValido ? calcularSaldo(precio, senaAplicada) : null;
  const pideMetodo = saldo === null || saldo > 0;

  function revisar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (precio === undefined || Number.isNaN(precio)) {
      setError('Escribí el precio final como "40.000" o "1.500,50".');
      return;
    }
    if (!precioValido || saldo === null) {
      setError("El precio final tiene que ser mayor a cero y no puede superar 99.999.999,99.");
      return;
    }
    if (saldo < 0) {
      setError("El precio final no puede ser menor que la seña ya cobrada.");
      return;
    }
    if (saldo > 0 && !metodo) {
      setError("Elegí con qué se paga el saldo.");
      return;
    }
    if (!garantia) {
      setError("Elegí la garantía.");
      return;
    }
    setError(null);
    setConfirmando(true);
  }

  async function vender() {
    if (!user || !precioValido || saldo === null) return;
    setEnviando(true);
    try {
      await venderCelular(await user.getIdToken(), celular.id, {
        ...(cliente ? { clienteId: cliente.id } : {}),
        precioFinal: precio,
        ...(saldo > 0 ? { metodoPagoSaldo: metodo } : {}),
        garantia,
      });
      onListo(
        saldo > 0
          ? `Celular vendido en ${formatearMonto(precio)}: se cobró un saldo de ${formatearMonto(saldo)}.`
          : `Celular vendido en ${formatearMonto(precio)}: la seña cubrió el total.`,
      );
    } catch (e) {
      const resultado = errorDeReserva(e, "No se pudo registrar la venta. Intentá de nuevo.");
      setConfirmando(false);
      if (resultado.recargar) onDesactualizado(resultado.mensaje);
      else setError(resultado.mensaje);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" aria-label="Vender celular" onSubmit={revisar} noValidate>
      <h3 className="client-form-title">Vender</h3>
      {reserva ? (
        <p>
          Cliente: <strong>{reserva.cliente.nombre}</strong> <span className="client-meta">(el de la reserva)</span>
        </p>
      ) : (
        <BuscadorDeCliente
          etiqueta="Cliente (opcional)"
          elegido={cliente}
          onElegir={setCliente}
          opcional
          deshabilitado={confirmando}
        />
      )}
      <div className="form-grid">
        {puedeDefinirPrecio ? (
          <CampoMonto
            id={idPrecio}
            etiqueta="Precio final"
            valor={precioTexto}
            onCambio={setPrecioTexto}
            requerido
            deshabilitado={confirmando}
          />
        ) : (
          <PrecioFijo
            etiqueta="Precio final"
            monto={precioPuesto}
            nota={reserva ? `Es el acordado en la reserva. ${LO_CAMBIA_GESTION}` : undefined}
          />
        )}
        {pideMetodo ? (
          <SelectorDeMetodo id={idMetodo} etiqueta="Método de pago del saldo" valor={metodo} onCambio={setMetodo} />
        ) : null}
        <div className="field">
          <label htmlFor={idGarantia}>Garantía</label>
          <select id={idGarantia} value={garantia} disabled={confirmando} onChange={(e) => setGarantia(e.target.value)}>
            <option value="">Elegí la garantía</option>
            {OPCIONES_DE_GARANTIA.map((g) => (
              <option key={g.codigo} value={g.codigo}>
                {g.nombre}
              </option>
            ))}
          </select>
        </div>
      </div>

      <dl className="detail-list" aria-label="Cuentas de la venta" aria-live="polite">
        <div>
          <dt>Seña aplicada</dt>
          <dd>{formatearMonto(senaAplicada)}</dd>
        </div>
        <div>
          <dt>Saldo a cobrar</dt>
          <dd>{saldo === null ? "—" : formatearMonto(Math.max(saldo, 0))}</dd>
        </div>
      </dl>
      {saldo !== null && saldo < 0 && (
        <p className="monto-ayuda" data-error>
          El precio final no puede ser menor que la seña ya cobrada ({formatearMonto(senaAplicada)}).
        </p>
      )}
      {saldo === 0 && <p className="client-meta">La seña cubre el precio: no queda saldo por cobrar.</p>}

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}

      {confirmando && precioValido && saldo !== null ? (
        <DialogoConfirmacion
          titulo={`¿Confirmar la venta del ${nombreDelEquipo(celular)}?`}
          textoConfirmar="Sí, vender"
          ocupado={enviando}
          textoOcupado="Registrando la venta…"
          onConfirmar={() => void vender()}
          onVolver={() => setConfirmando(false)}
        >
          <dl className="detail-list" aria-label="Resumen de la venta">
            <div>
              <dt>Cliente</dt>
              <dd>{cliente?.nombre ?? "Consumidor final"}</dd>
            </div>
            <div>
              <dt>Precio final</dt>
              <dd>{formatearMonto(precio)}</dd>
            </div>
            {senaAplicada > 0 && (
              <div>
                <dt>Seña ya cobrada</dt>
                <dd>{formatearMonto(senaAplicada)}</dd>
              </div>
            )}
            <div>
              <dt>Saldo a cobrar</dt>
              <dd>
                {formatearMonto(saldo)}
                {saldo > 0 && ` · ${nombreDeMetodoDePago(metodo)}`}
              </dd>
            </div>
            <div>
              <dt>Garantía</dt>
              <dd>{nombreDeGarantia(garantia)}</dd>
            </div>
          </dl>
          <p>El celular pasa a vendido y sale del catálogo.</p>
        </DialogoConfirmacion>
      ) : (
        <div className="form-actions">
          <button type="submit" className="btn">
            Revisar venta
          </button>
          <button type="button" className="btn btn-quiet" onClick={onCancelar}>
            Cancelar
          </button>
        </div>
      )}
    </form>
  );
}

/** Extender una reserva activa: nuevo vencimiento (precargado con las horas de los ajustes, hasta 30 días desde creada). */
function FormularioExtender({
  celular,
  reserva,
  ahora,
  onListo,
  onCancelar,
  onDesactualizado,
}: PropsDeFormulario & { reserva: Reserva; ahora: number }) {
  const { user } = useAuth();
  const puedeGuardar = usePuedeGuardar();
  const ajustes = useAjustesReservas();
  const idVence = useId();
  const [venceTexto, setVenceTexto] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const creada = new Date(reserva.creadaEn).getTime();
  const maximo = vencimientoMaximo(Number.isNaN(creada) ? ahora : creada);

  if (!ajustes) {
    return (
      <p className="gate-message" role="status">
        Cargando ajustes de reservas…
      </p>
    );
  }

  // Desde el vencimiento actual (o desde ahora, si ya pasó), sumando las horas de los ajustes, sin pasar del máximo.
  const vigente = new Date(reserva.venceEn).getTime();
  const base = Number.isNaN(vigente) ? ajustes.leidosEn : Math.max(vigente, ajustes.leidosEn);
  const sugerido = paraCampoFechaHora(new Date(Math.min(vencimientoEn(base, ajustes.valores.horasDeReserva).getTime(), maximo)));
  const venceVisible = venceTexto ?? sugerido;

  async function extender(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!user) return;
    const vence = deCampoFechaHora(venceVisible);
    if (!vence) {
      setError("Elegí la fecha y la hora de vencimiento.");
      return;
    }
    if (!vencimientoValido(vence, maximo)) {
      setError(MENSAJE_VENCIMIENTO);
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      await extenderReserva(await user.getIdToken(), celular.id, vence.toISOString());
      onListo(`Reserva extendida hasta el ${fecha(vence.toISOString())}.`);
    } catch (e) {
      const resultado = errorDeReserva(e, "No se pudo extender la reserva. Intentá de nuevo.");
      if (resultado.recargar) onDesactualizado(resultado.mensaje);
      else setError(resultado.mensaje);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="client-form" aria-label="Extender reserva" onSubmit={(e) => void extender(e)} noValidate>
      <h3 className="client-form-title">Extender reserva</h3>
      {ajustes.porDefecto && <AvisoAjustesPorDefecto />}
      <div className="field">
        <label htmlFor={idVence}>Nuevo vencimiento</label>
        <input
          id={idVence}
          type="datetime-local"
          value={venceVisible}
          max={paraCampoFechaHora(new Date(maximo))}
          disabled={enviando}
          onChange={(e) => setVenceTexto(e.target.value)}
        />
      </div>
      <p className="client-meta">Puede vencer como máximo el {fecha(new Date(maximo).toISOString())}.</p>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="form-actions">
        <button type="submit" className="btn" disabled={enviando || !puedeGuardar} title={tituloSinConexion(puedeGuardar)}>
          {enviando ? "Guardando…" : "Guardar vencimiento"}
        </button>
        <button type="button" className="btn btn-quiet" disabled={enviando} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </form>
  );
}

/** Cancelar una reserva activa: motivo obligatorio; la seña queda por decidir. */
function DialogoCancelarReserva({ celular, reserva, onListo, onCancelar, onDesactualizado }: PropsDeFormulario & { reserva: Reserva }) {
  const { user } = useAuth();
  const idMotivo = useId();
  const [motivo, setMotivo] = useState("");
  const [enviando, setEnviando] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const mensajeMotivo = `Escribí el motivo de la cancelación (entre ${LIMITES_RESERVA.motivoMin} y ${LIMITES_RESERVA.motivoMax} caracteres).`;

  async function cancelar() {
    if (!user) return;
    const texto = motivo.trim();
    if (texto.length < LIMITES_RESERVA.motivoMin || texto.length > LIMITES_RESERVA.motivoMax) {
      setError(mensajeMotivo);
      return;
    }
    setError(null);
    setEnviando(true);
    try {
      await cancelarReserva(await user.getIdToken(), celular.id, texto);
      onListo("Reserva cancelada: el celular quedó fuera de la tienda y la seña queda por decidir.");
    } catch (e) {
      const resultado = errorDeReserva(e, "No se pudo cancelar la reserva. Intentá de nuevo.");
      if (resultado.recargar) onDesactualizado(resultado.mensaje);
      else setError(resultado.mensaje);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <DialogoConfirmacion
      titulo={`¿Cancelar la reserva de ${reserva.cliente.nombre}?`}
      textoConfirmar="Sí, cancelar reserva"
      ocupado={enviando}
      textoOcupado="Cancelando…"
      onConfirmar={() => void cancelar()}
      onVolver={onCancelar}
    >
      <p>
        El celular queda fuera de la tienda hasta que se vuelva a publicar y la seña de{" "}
        {formatearMonto(reserva.montoSena)} queda por decidir: después marcá si la devolviste o la retuviste.
      </p>
      <div className="field">
        <label htmlFor={idMotivo}>Motivo</label>
        <textarea
          id={idMotivo}
          value={motivo}
          maxLength={LIMITES_RESERVA.motivoMax}
          required
          aria-invalid={error ? true : undefined}
          onChange={(e) => setMotivo(e.target.value)}
        />
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </DialogoConfirmacion>
  );
}

/** Cliente con enlace a su ficha y, si el teléfono sirve, a WhatsApp. */
function ClienteConContacto({ cliente, mensaje }: { cliente: ClienteDeReserva; mensaje: string }) {
  const whatsapp = linkDeWhatsApp(mensaje, numeroWhatsapp(cliente.telefono));
  return (
    <>
      <EnlaceEnTexto href={`/clientes/${cliente.id}`}>{cliente.nombre}</EnlaceEnTexto>
      <span className="client-meta"> · {cliente.telefono}</span>
      {whatsapp && (
        <>
          {" · "}
          <EnlaceEnTexto href={whatsapp} target="_blank" rel="noopener noreferrer">
            Escribir por WhatsApp
          </EnlaceEnTexto>
        </>
      )}
    </>
  );
}

function TarjetaReserva({ celular, reserva, ahora }: { celular: Celular; reserva: Reserva; ahora: number }) {
  const vence = textoDeVencimientoDeReserva(reserva.venceEn, ahora);
  return (
    <dl className="detail-list" aria-label="Reserva activa">
      <div>
        <dt>Cliente</dt>
        <dd>
          <ClienteConContacto
            cliente={reserva.cliente}
            mensaje={`Hola ${reserva.cliente.nombre}, te escribimos de Punto iOS por tu reserva del ${nombreDelEquipo(celular)}.`}
          />
        </dd>
      </div>
      <div>
        <dt>Seña</dt>
        <dd>
          {formatearMonto(reserva.montoSena)} · {nombreDeMetodoDePago(reserva.metodoPagoSena)}
        </dd>
      </div>
      <div>
        <dt>Precio acordado</dt>
        <dd>{formatearMonto(reserva.precioAcordado)}</dd>
      </div>
      <div>
        <dt>Vence</dt>
        <dd>
          {fecha(reserva.venceEn)}
          {vence && (
            <>
              {" · "}
              <span className="pedido-vence" data-vencido={vence === "vencida" || undefined}>
                {vence}
              </span>
            </>
          )}
        </dd>
      </div>
      <div>
        <dt>Reservado</dt>
        <dd>{fecha(reserva.creadaEn)}</dd>
      </div>
      <div>
        <dt>Nota</dt>
        <dd className="texto-largo">{reserva.nota ?? "—"}</dd>
      </div>
    </dl>
  );
}

/** Número del pedido, con enlace a su ficha si el rol puede ver los pedidos. */
function NumeroDePedido({ pedido, puedeVerPedidos }: { pedido: PedidoDelCelular; puedeVerPedidos: boolean }) {
  return puedeVerPedidos ? <EnlaceEnTexto href={`/pedidos/${pedido.id}`}>{pedido.numero}</EnlaceEnTexto> : pedido.numero;
}

function ResumenDeVenta({
  celular,
  venta,
  puedeVerCostos,
  puedeVerPedidos,
}: {
  celular: Celular;
  venta: Venta;
  puedeVerCostos: boolean;
  puedeVerPedidos: boolean;
}) {
  const pedido = venta.pedido ?? null;
  const conCostos = puedeVerCostos && venta.costoTotal !== undefined;
  return (
    <dl className="detail-list" aria-label="Venta">
      <div>
        <dt>Vendido</dt>
        <dd>{fecha(venta.vendidaEn)}</dd>
      </div>
      <div>
        <dt>Cliente</dt>
        <dd>
          {venta.cliente ? (
            <ClienteConContacto
              cliente={venta.cliente}
              mensaje={`Hola ${venta.cliente.nombre}, te escribimos de Punto iOS por el ${nombreDelEquipo(celular)} que compraste.`}
            />
          ) : pedido ? (
            "Compra en la tienda"
          ) : (
            "Consumidor final"
          )}
        </dd>
      </div>
      {pedido && (
        <div>
          <dt>Pedido</dt>
          <dd>
            <NumeroDePedido pedido={pedido} puedeVerPedidos={puedeVerPedidos} />
          </dd>
        </div>
      )}
      <div>
        <dt>Precio final</dt>
        <dd>{formatearMonto(venta.precioFinal)}</dd>
      </div>
      {/* Una venta por pedido se cobró en el pedido: acá no hay seña ni saldo. */}
      {!pedido && (
        <>
          <div>
            <dt>Seña aplicada</dt>
            <dd>{formatearMonto(venta.senaAplicada)}</dd>
          </div>
          <div>
            <dt>Saldo cobrado</dt>
            <dd>
              {formatearMonto(venta.saldo)}
              {venta.metodoPagoSaldo && ` · ${nombreDeMetodoDePago(venta.metodoPagoSaldo)}`}
            </dd>
          </div>
        </>
      )}
      <div>
        <dt>Garantía</dt>
        <dd>
          {nombreDeGarantia(venta.garantia)}
          {venta.garantiaVenceEn && <span className="client-meta"> · vence el {dia(venta.garantiaVenceEn)}</span>}
        </dd>
      </div>
      {conCostos && (
        <>
          <div>
            <dt>Costo total</dt>
            <dd>
              {typeof venta.costoTotal === "number"
                ? formatearMonto(venta.costoTotal)
                : (celular.costos?.costoCompra ?? null) === null
                  ? "Sin costo cargado"
                  : "Falta recalcular la ganancia"}
            </dd>
          </div>
          {typeof venta.ganancia === "number" ? (
            <FilaDeGanancia ganancia={venta.ganancia} />
          ) : (
            <div>
              <dt>Ganancia</dt>
              <dd>—</dd>
            </div>
          )}
        </>
      )}
    </dl>
  );
}

/** Aviso de una reserva vencida o cancelada cuya seña todavía no se decidió. */
function AvisoSenaPorDecidir({
  reserva,
  puedeVender,
  onHecho,
  onRecargar,
}: {
  reserva: Reserva;
  puedeVender: boolean;
  onHecho: (mensaje: string) => void;
  onRecargar: () => void;
}) {
  const que = reserva.estado === "cancelada" ? "se canceló" : `venció el ${fecha(reserva.venceEn)}`;
  return (
    <div className="dup-warning sena-por-decidir" role="group" aria-label={`Seña por decidir de ${reserva.cliente.nombre}`}>
      <p>
        <strong>Seña por decidir.</strong> La reserva de {reserva.cliente.nombre} {que}: decidí qué hacer con la seña de{" "}
        {formatearMonto(reserva.montoSena)} ({nombreDeMetodoDePago(reserva.metodoPagoSena)}).
      </p>
      {reserva.motivoCancelacion && <p className="client-meta texto-largo">Motivo: {reserva.motivoCancelacion}</p>}
      {puedeVender && <AccionesDeSena reserva={reserva} onDecidida={onHecho} onRecargar={onRecargar} />}
    </div>
  );
}

type Modo = "reservar" | "vender" | "extender" | "cancelar" | null;

/**
 * Sección "Reserva y venta" de la ficha: según el estado, reservar o vender (disponible), la reserva activa con sus
 * acciones (reservado), el resumen de la venta (vendido) y los avisos de seña por decidir. Las acciones piden
 * `celulares.vender`; costo y ganancia de la venta, `celulares.ver_costos`. Lo que reservó un pedido de la tienda no
 * tiene acciones acá: se entrega o se cancela desde el pedido.
 */
export function ReservaYVenta({
  celular,
  ahora,
  puedeVender,
  puedeDefinirPrecio,
  venderEnMostrador,
  puedeVerCostos,
  puedeVerPedidos,
  onHecho,
  onRecargar,
}: {
  celular: Celular;
  /** Momento en que se leyó la ficha (ms): el "vence en X h" se calcula contra él. */
  ahora: number;
  puedeVender: boolean;
  /** `precios.definir`: vender a otro precio que el puesto. */
  puedeDefinirPrecio: boolean;
  /** Un disponible se vende en Vender, junto con lo demás que se lleve el cliente. Los reservados, siempre acá. */
  venderEnMostrador: boolean;
  puedeVerCostos: boolean;
  /** `pedidos.ver`: el número del pedido es un enlace. */
  puedeVerPedidos: boolean;
  /** Acción terminada: mensaje para mostrar arriba; la ficha se vuelve a leer. */
  onHecho: (mensaje: string) => void;
  onRecargar: () => void;
}) {
  const [modo, setModo] = useState<Modo>(null);
  const [error, setError] = useState<string | null>(null);

  const reservaActiva = celular.reservaActiva ?? null;
  const reservadoPorPedido = celular.reservadoPorPedido ?? null;
  const venta = celular.venta ?? null;
  const porDecidir = (celular.reservas ?? []).filter((r) => r.destinoSena === "por_decidir");
  const disponible = celular.estado === "disponible";
  const reservado = celular.estado === "reservado";
  const vendido = celular.estado === "vendido";

  if (!(disponible && puedeVender) && !reservado && !vendido && porDecidir.length === 0) return null;

  function abrir(nuevo: Modo) {
    setError(null);
    setModo(nuevo);
  }

  function listo(mensaje: string) {
    setModo(null);
    setError(null);
    onHecho(mensaje);
  }

  function desactualizado(mensaje: string) {
    setModo(null);
    setError(mensaje);
    onRecargar();
  }

  const propsFormulario = { celular, onListo: listo, onCancelar: () => setModo(null), onDesactualizado: desactualizado };

  return (
    <section aria-label="Reserva y venta" className="history">
      <h2 className="client-form-title">Reserva y venta</h2>

      {porDecidir.map((r) => (
        <AvisoSenaPorDecidir
          key={r.id}
          reserva={r}
          puedeVender={puedeVender}
          onHecho={listo}
          onRecargar={onRecargar}
        />
      ))}

      {disponible &&
        puedeVender &&
        (celular.precioVenta === null ? (
          <p className="list-count">
            Para reservarlo o venderlo hace falta el precio de venta.{!puedeDefinirPrecio && ` ${FALTA_EL_PRECIO}`}
          </p>
        ) : modo === "reservar" ? (
          <FormularioReserva {...propsFormulario} />
        ) : modo === "vender" ? (
          <FormularioVenta {...propsFormulario} reserva={null} puedeDefinirPrecio={puedeDefinirPrecio} />
        ) : (
          <div className="form-actions">
            <button type="button" className="btn" onClick={() => abrir("reservar")}>
              Reservar
            </button>
            {venderEnMostrador ? (
              <Link href={`/mostrador?celular=${celular.id}`} className="btn btn-quiet">
                Vender
              </Link>
            ) : (
              <button type="button" className="btn btn-quiet" onClick={() => abrir("vender")}>
                Vender
              </button>
            )}
          </div>
        ))}

      {reservado &&
        (reservadoPorPedido ? (
          <div className="dup-warning">
            <p>
              Reservado por el pedido <NumeroDePedido pedido={reservadoPorPedido} puedeVerPedidos={puedeVerPedidos} />.
            </p>
            <p>Se entrega o se cancela desde ese pedido.</p>
          </div>
        ) : reservaActiva ? (
          <>
            <TarjetaReserva celular={celular} reserva={reservaActiva} ahora={ahora} />
            {puedeVender &&
              (modo === "vender" ? (
                <FormularioVenta {...propsFormulario} reserva={reservaActiva} puedeDefinirPrecio={puedeDefinirPrecio} />
              ) : modo === "extender" ? (
                <FormularioExtender {...propsFormulario} reserva={reservaActiva} ahora={ahora} />
              ) : modo === "cancelar" ? (
                <DialogoCancelarReserva {...propsFormulario} reserva={reservaActiva} />
              ) : (
                <div className="form-actions">
                  <button type="button" className="btn" onClick={() => abrir("vender")}>
                    Vender
                  </button>
                  <button type="button" className="btn btn-quiet" onClick={() => abrir("extender")}>
                    Extender
                  </button>
                  <button type="button" className="btn btn-quiet" onClick={() => abrir("cancelar")}>
                    Cancelar reserva
                  </button>
                </div>
              ))}
          </>
        ) : (
          <p className="list-count">No se pudo leer la reserva activa. Actualizá la página.</p>
        ))}

      {vendido &&
        (venta ? (
          <ResumenDeVenta
            celular={celular}
            venta={venta}
            puedeVerCostos={puedeVerCostos}
            puedeVerPedidos={puedeVerPedidos}
          />
        ) : (
          <p className="list-count">No se pudo leer la venta. Actualizá la página.</p>
        ))}

      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
