import { linkDeWhatsAppGeneral } from "./equipo";

export function PiePublico() {
  const whatsapp = linkDeWhatsAppGeneral();
  return (
    <footer className="cat-pie">
      <p>Punto iOS · San Justo, Santa Fe</p>
      {whatsapp && (
        <p>
          <a href={whatsapp} target="_blank" rel="noopener noreferrer">
            Escribinos por WhatsApp
          </a>
        </p>
      )}
    </footer>
  );
}
