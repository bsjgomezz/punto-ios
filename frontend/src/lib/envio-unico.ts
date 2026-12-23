import { ApiError } from "@/lib/api/client";

/** Lo que suma un envío que no se tiene que registrar dos veces. */
export type ConOperacion = { operacionId?: string };

export const MENSAJE_EN_DUDA =
  "No sabemos si llegó a guardarse. Tocá de nuevo el botón para reintentar: no se guarda dos veces.";

/** Corte de red (también a mitad de la respuesta) o 5xx: pudo haberse guardado o no. */
export const quedoEnDuda = (error: unknown) => !(error instanceof ApiError) || error.status >= 500;

/** UUID v4. `crypto.randomUUID` no existe si se entra por http con la IP de la computadora. */
export function nuevoIdDeOperacion(): string {
  if (typeof crypto.randomUUID === "function") return crypto.randomUUID();
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hexa = Array.from(bytes, (b) => b.toString(16).padStart(2, "0")).join("");
  return [hexa.slice(0, 8), hexa.slice(8, 12), hexa.slice(12, 16), hexa.slice(16, 20), hexa.slice(20)].join("-");
}

/**
 * El id de operación de un formulario: nace al abrirlo y viaja en cada envío, así el servidor reconoce un reintento y
 * devuelve lo que ya registró. Cambia al guardar bien, y si se cambian los datos después de un rechazo claro. Mientras un
 * envío haya quedado en duda se conserva aunque se cambien los datos: si aquel se guardó, el servidor avisa
 * (`operacion_repetida`) en lugar de cargarlo otra vez.
 */
export class EnvioUnico {
  private id = nuevoIdDeOperacion();
  /** Lo que se mandó en el último rechazo claro. */
  private rechazado: string | null = null;
  private duda = false;

  /** Un envío quedó sin respuesta y todavía no se sabe si se guardó. */
  get enDuda() {
    return this.duda;
  }

  private renovar() {
    this.id = nuevoIdDeOperacion();
    this.rechazado = null;
    this.duda = false;
  }

  async enviar<D extends object, T>(datos: D, mandar: (datos: D & ConOperacion) => Promise<T>): Promise<T> {
    const contenido = JSON.stringify(datos);
    if (this.rechazado !== null && this.rechazado !== contenido) this.renovar();
    try {
      const respuesta = await mandar({ ...datos, operacionId: this.id });
      this.renovar();
      return respuesta;
    } catch (error) {
      if (quedoEnDuda(error)) {
        this.duda = true;
      } else if ((error as ApiError).problem?.codigo === "operacion_repetida") {
        // Lo que se había mandado antes sí se guardó, con otros datos; esto, no. Si la persona insiste, es otra operación.
        this.renovar();
      } else {
        // Un 409 lo contesta quien ya miró el id: lo anterior no se había guardado. Los demás rechazos no lo aclaran.
        if ((error as ApiError).status === 409) this.duda = false;
        if (!this.duda) this.rechazado = contenido;
      }
      throw error;
    }
  }
}
