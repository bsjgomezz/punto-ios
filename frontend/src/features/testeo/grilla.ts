/** Grilla de la prueba táctil: cuadros de unos 44 px, más chicos que un dedo, para que una zona muerta se note. */
const LADO = 44;

export type Grilla = { ancho: number; alto: number; columnas: number; filas: number };

export function crearGrilla(ancho: number, alto: number): Grilla {
  return { ancho, alto, columnas: Math.max(1, Math.round(ancho / LADO)), filas: Math.max(1, Math.round(alto / LADO)) };
}

export type Punto = { x: number; y: number };

/** Los cuadros por los que pasó el dedo de un punto al otro: si se mueve rápido, los del medio también cuentan. */
export function cuadrosEntre(g: Grilla, desde: Punto, hasta: Punto): number[] {
  const pasos = Math.max(1, Math.ceil(Math.hypot(hasta.x - desde.x, hasta.y - desde.y) / 8));
  const cuadros = new Set<number>();
  for (let i = 0; i <= pasos; i++) {
    const x = desde.x + ((hasta.x - desde.x) * i) / pasos;
    const y = desde.y + ((hasta.y - desde.y) * i) / pasos;
    const columna = Math.min(g.columnas - 1, Math.max(0, Math.floor((x / g.ancho) * g.columnas)));
    const fila = Math.min(g.filas - 1, Math.max(0, Math.floor((y / g.alto) * g.filas)));
    cuadros.add(fila * g.columnas + columna);
  }
  return [...cuadros];
}
