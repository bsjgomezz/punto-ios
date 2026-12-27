# Testeo rápido de iPhone — diseño

**Aprobado por el dueño el 2026-12-27.** Pidió algo que compruebe rápido que al iPhone le andan la cámara, el sonido, el
micrófono y lo demás, y lo usa en tres momentos: al recibir un usado en canje, al recibir un equipo para reparar y al
recibir equipos para vender.

## Qué es
En la ficha de la orden, del canje o del celular en venta se toca **Testear equipo** y aparece un QR. Se escanea con el
iPhone a probar, se abren las pruebas en Safari (sin instalar nada ni ingresar) y el resultado queda guardado en esa ficha.

## Reglas
- **Un solo testeo para los tres lugares.** Cada testeo apunta a una orden, un canje o un celular.
- **Código corto (10 caracteres).** Va en el QR y también a la vista: si justo no anda la cámara, se entra a `/testeo` y se
  escribe a mano. Vence a las 2 horas, sirve para un solo resultado y pedir otro anula el que quedó sin usar.
- **El código va después del `#`** (no llega a los registros del servidor) y viaja en el cuerpo de los pedidos. En la base
  solo queda su huella.
- **Lo que no se probó nunca figura como que anda.** Cada prueba queda "Anda", "Falla" o "Sin probar".
- **Las fotos y los audios no salen del iPhone.** Solo se guardan los resultados y una nota opcional.
- La página del testeo muestra solo el modelo: ni cliente, ni IMEI, ni precios.
- La cámara y el micrófono se habilitan solo en `/testeo`; en el resto del sitio siguen bloqueados.
- Los resultados se ven con el permiso de ver la ficha. Testear: `reparaciones.recepcion` o `reparaciones.trabajo_tecnico`,
  `canjes.gestionar` y `celulares.gestionar`. No hay permisos nuevos.
- El checklist de ingreso de la orden no se toca: es lo que se anotó al recibir. El testeo se muestra aparte.

## Pruebas
Con ayuda de la página: táctil, pantalla, cámara trasera (con cada lente), cámara frontal, parlante, micrófono, sensor de
movimiento y Wi-Fi. Guiadas: auricular, Face ID o Touch ID, botones, vibración, señal y carga. Siempre decide la persona.

## Límites
Una página web no puede leer la salud de la batería ni saber si se cambiaron piezas. La franja de las barras de Safari queda
afuera de la prueba táctil. El equipo tiene que encender, estar desbloqueado y tener internet.

## Formas de hacerlo
1. **Página web con QR (elegida).** No se instala nada y usa lo que ya hay.
2. App de iPhone. Llega a más (volumen, proximidad), pero hay que instalarla en cada equipo que entra y mantenerla en Apple.
3. Lista para marcar a mano. Es lo que ya había: no prueba nada.

## Afuera por ahora
Testear un equipo que todavía no tiene ficha, comparar dos testeos y mostrarle el resultado al cliente.

## Plan
1. Dominio y casos de uso (`Testeo`, `CodigoDeTesteo`), con pruebas unitarias.
2. Tabla `testeos`, migración, endpoints del panel y públicos, con pruebas de integración.
3. Página `/testeo` con las 14 pruebas, y permiso de cámara y micrófono solo ahí.
4. Sección "Testeo del equipo" con el QR en las tres fichas.
5. Prueba en navegador de punta a punta, documentación y pull request.
