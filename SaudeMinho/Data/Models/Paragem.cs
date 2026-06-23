using NetTopologySuite.Geometries;

namespace SaudeMinho.Data.Models
{
    public class Paragem
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Operator { get; set; }
        public Point? Geom { get; set; }
    }
}