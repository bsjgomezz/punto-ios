# Mudar las claves de cifrado de la PC a un servidor

El sistema guarda cifradas dos cosas, y nada más:

| Qué | Dónde está | Para qué se descifra |
|---|---|---|
| Código de seguimiento del cliente | `clientes.codigo_seguimiento_cifrado` | Verlo o reenviarlo desde el panel |
| Código o patrón de desbloqueo | `ordenes_reparacion.desbloqueo_cifrado` | "Ver desbloqueo" en la orden |

Las claves con las que se cifran no están en la base. En la PC del local están en
`%LOCALAPPDATA%\ASP.NET\DataProtection-Keys` (archivos `key-….xml`), protegidas por Windows: **solo las puede abrir ese
usuario de Windows en esa PC**. Copiar esos archivos al servidor no alcanza.

## Qué se pierde si se muda la base sin las claves

- **El seguimiento de los clientes sigue andando.** El portal compara una huella del código, no el código cifrado: los links
  y códigos que ya tienen los clientes funcionan igual.
- **Desde el panel no se pueden ver ni reenviar los códigos viejos** ("Ver código" da error). Se arregla regenerando el
  código de ese cliente; el anterior deja de funcionar y hay que mandarle el nuevo.
- **No se pueden ver los desbloqueos de las órdenes abiertas.** Se borran al entregar o cancelar, así que son solo los de los
  equipos que están en el taller ese día.

No se pierde nada más: clientes, órdenes, ventas, plata y fotos no usan estas claves.

## Configuración en el servidor

| Variable | Valor |
|---|---|
| `Cifrado__CarpetaDeClaves` | Carpeta en un disco que no se borre al publicar una versión nueva (por ejemplo `/datos/claves`) |
| `Cifrado__CertificadoRuta` | Ruta del `.pfx` que protege las claves, fuera de esa carpeta |
| `Cifrado__CertificadoClave` | Contraseña del `.pfx`, cargada como secreto del servidor |

Sin configurar nada, todo queda como hoy. Con la carpeta y sin certificado, las claves quedan escritas sin cifrar y la API lo
avisa al arrancar. Si el certificado no se puede abrir, la API no arranca: es a propósito, para no cifrar con otra clave.

El certificado se hace una sola vez (pide la contraseña al exportar):

```
openssl req -x509 -newkey rsa:3072 -sha256 -days 3650 -nodes -subj "/CN=PuntoIOS claves" -keyout claves.key -out claves.crt
openssl pkcs12 -export -inkey claves.key -in claves.crt -out claves.pfx
```

Después se borran `claves.key` y `claves.crt`. **El `.pfx`, su contraseña y la carpeta de claves nunca van al repositorio.** Se
guarda una copia del `.pfx` y la contraseña en un lugar aparte (gestor de contraseñas): sin ellos, un respaldo de la carpeta
no sirve.

## Qué copiar

1. La base (`pg_dump`).
2. La carpeta de archivos: `%LOCALAPPDATA%\PuntoIOS\archivos` (o la de `Archivos:Carpeta`).
3. El `.pfx`, por un medio seguro (no por mail ni WhatsApp).

La carpeta `DataProtection-Keys` de la PC no se copia, pero **no se borra** hasta dar la mudanza por terminada: es la única
que puede leer los datos viejos.

## Camino A: sin recifrar (recomendado)

Alcanza si hay pocas órdenes abiertas.

1. El día anterior, en el panel de la PC, abrir las órdenes sin entregar que tengan desbloqueo y anotarlo en papel (cada
   consulta queda registrada). El papel se destruye al entregar.
2. Mudar la base y los archivos y arrancar el servidor con las tres variables de arriba.
3. Cargar un cliente de prueba, generar su código y verlo; reiniciar la API y verlo de nuevo. Si se ve, las claves persisten.
4. Cuando un cliente viejo pida su código, regenerarlo desde su ficha.

## Camino B: recifrar

Conserva todo, pero hace falta un programa de una sola vez que **todavía no existe**: se escribe y se prueba para la mudanza.
Tiene que correr en la PC del local, con el mismo usuario de Windows que corre la API, porque es el único lugar donde se
pueden leer las claves viejas.

1. Apagar la API y hacer el `pg_dump`. Restaurarlo en una base de prueba y ensayar ahí primero.
2. El programa abre dos cifradores, los dos con nombre de aplicación `PuntoIOS` y propósito `PuntoIOS.CodigoSeguimiento.v1`:
   - el **viejo**, sin configurar carpeta (usa `DataProtection-Keys`);
   - el **nuevo**, con la carpeta nueva (vacía) y el `.pfx`.
3. En una sola transacción, para cada fila con `clientes.codigo_seguimiento_cifrado` y
   `ordenes_reparacion.desbloqueo_cifrado`: descifrar con el viejo, cifrar con el nuevo, volver a descifrar con el nuevo y
   comparar. Si una fila no se puede leer, anotar solo su id y seguir. Nunca escribir los códigos en pantalla ni en archivos.
4. Copiar al servidor la base recifrada, la carpeta nueva y el `.pfx`, y arrancar con las tres variables.
5. Probar "Ver código" con un cliente viejo y "Ver desbloqueo" con una orden abierta.

Si algo sale mal, la PC sigue igual que antes: la base original y `DataProtection-Keys` no se tocaron.

## Después de la mudanza

- La carpeta de claves entra en el respaldo diario junto con la base.
- Las claves se renuevan solas cada 90 días y las viejas quedan en la carpeta: no hay que borrar ninguna.
- Si algún día se cambia el certificado, las claves viejas siguen necesitando el anterior: no se descarta.
