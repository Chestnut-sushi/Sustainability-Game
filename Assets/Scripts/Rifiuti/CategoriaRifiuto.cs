namespace SustainabilityGame.Rifiuti
{
    /// <summary>Waste categories, matching the "categoria" property set in Blender.</summary>
    public enum CategoriaRifiuto
    {
        Carta,
        Plastica,
        Vetro,
        Organico,
        Indifferenziato,
        /// <summary>Only for containers: an ordinary bin that accepts anything.</summary>
        Generico
    }

    public static class CategoriaRifiutoUtil
    {
        /// <summary>Parses the Blender strings ("CARTA", "VETRO", "INDIFFERENZIATO"...).</summary>
        public static CategoriaRifiuto DaTesto(string testo)
        {
            switch ((testo ?? "").Trim().ToUpperInvariant())
            {
                case "CARTA": return CategoriaRifiuto.Carta;
                case "PLASTICA": return CategoriaRifiuto.Plastica;
                case "VETRO": return CategoriaRifiuto.Vetro;
                case "ORGANICO": return CategoriaRifiuto.Organico;
                case "INDIFFERENZIATO":
                case "INDIFF": return CategoriaRifiuto.Indifferenziato;
                default: return CategoriaRifiuto.Generico;
            }
        }
    }
}
