"use client";

import { crearCliente, vincularCuentaWeb, type Cliente, type Coincidencia, type CuentaWeb } from "./api";
import { ClienteForm } from "./cliente-form";

type Props = {
  /** Si se crea la ficha de una cuenta web: precarga sus datos y la ficha nueva queda unida a esa cuenta. */
  cuentaWeb?: CuentaWeb;
  /** Rol con `clientes.anular`: ante un teléfono duplicado deja anular la ficha anterior. */
  puedeAnular: boolean;
  onCreado: (cliente: Cliente) => void;
  /** "Usar esta ficha" ante un duplicado (con una cuenta web, ya quedó unida a esa ficha). */
  onFichaElegida: (ficha: Coincidencia) => void;
  onCancelar: () => void;
};

/** Alta de cliente, en blanco o desde una cuenta web. */
export function NuevoClienteForm({ cuentaWeb, puedeAnular, onCreado, onFichaElegida, onCancelar }: Props) {
  return (
    <ClienteForm
      titulo="Nuevo cliente"
      etiqueta="Nuevo cliente"
      etiquetaGuardar="Guardar cliente"
      ayuda={cuentaWeb ? `La ficha va a quedar unida a la cuenta web ${cuentaWeb.email}.` : undefined}
      inicial={
        cuentaWeb
          ? { nombre: cuentaWeb.nombre, apellido: cuentaWeb.apellido, telefono: cuentaWeb.telefono, email: cuentaWeb.email }
          : undefined
      }
      mensajeSinPermiso="Tu rol no permite registrar clientes."
      conEquipo
      duplicado={{
        puedeAnular,
        usarFicha: async (token, ficha) => {
          if (cuentaWeb) await vincularCuentaWeb(token, ficha.id, cuentaWeb.id);
          onFichaElegida(ficha);
        },
      }}
      guardar={(token, datos) => crearCliente(token, cuentaWeb ? { ...datos, cuentaWebId: cuentaWeb.id } : datos)}
      onGuardado={onCreado}
      onCancelar={onCancelar}
    />
  );
}
