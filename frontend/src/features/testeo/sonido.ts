/** `navigator.audioSession` (Safari 16.4+): con "playback" el sonido sale aunque el iPhone esté en silencio. */
export function sesionDeAudio(tipo: "auto" | "playback") {
  const sesion = (navigator as Navigator & { audioSession?: { type: string } }).audioSession;
  if (sesion) sesion.type = tipo;
}

const MUESTRAS_POR_SEGUNDO = 22050;
const NOTAS = [262, 330, 392, 523, 1047, 2093];
const SEGUNDOS_POR_NOTA = 0.45;

/**
 * WAV con notas de grave a aguda. Va en un `<audio>` y no en Web Audio, que en un iPhone en silencio no suena: parecería que
 * el parlante no anda.
 */
export function crearSonidoDePrueba(): Blob {
  const porNota = Math.floor(MUESTRAS_POR_SEGUNDO * SEGUNDOS_POR_NOTA);
  const total = porNota * NOTAS.length;
  const datos = new DataView(new ArrayBuffer(44 + total * 2));
  const texto = (posicion: number, valor: string) =>
    [...valor].forEach((c, i) => datos.setUint8(posicion + i, c.charCodeAt(0)));

  texto(0, "RIFF");
  datos.setUint32(4, 36 + total * 2, true);
  texto(8, "WAVEfmt ");
  datos.setUint32(16, 16, true);
  datos.setUint16(20, 1, true); // PCM
  datos.setUint16(22, 1, true); // mono
  datos.setUint32(24, MUESTRAS_POR_SEGUNDO, true);
  datos.setUint32(28, MUESTRAS_POR_SEGUNDO * 2, true);
  datos.setUint16(32, 2, true);
  datos.setUint16(34, 16, true);
  texto(36, "data");
  datos.setUint32(40, total * 2, true);

  for (let i = 0; i < total; i++) {
    const enLaNota = i % porNota;
    // Entrada y salida suaves: sin esto cada cambio de nota hace un chasquido que parece un parlante roto.
    const volumen = Math.min(1, enLaNota / 400, (porNota - enLaNota) / 400);
    const onda = Math.sin((2 * Math.PI * NOTAS[Math.floor(i / porNota)] * i) / MUESTRAS_POR_SEGUNDO);
    datos.setInt16(44 + i * 2, onda * volumen * 0.8 * 32767, true);
  }
  return new Blob([datos.buffer], { type: "audio/wav" });
}
