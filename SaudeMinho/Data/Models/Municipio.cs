using NetTopologySuite.Geometries;

namespace SaudeMinho.Data.Models
{
    public class Municipio
    {
        public long Id { get; set; }
        public string? Municipio1 { get; set; }
        public string? DistritoIlha { get; set; }
        public double? AreaHa { get; set; }
        public Geometry? Geom { get; set; }
    }
}