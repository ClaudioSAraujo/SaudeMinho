using NetTopologySuite.Geometries;

namespace SaudeMinho.Data.Models
{
    public class ServicoSaude
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Amenity { get; set; }
        public string? Healthcare { get; set; }
        public string? Phone { get; set; }
        public string? Website { get; set; }
        public Point? Geom { get; set; }
    }
}