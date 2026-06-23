namespace SaudeMinho.Data.Models
{
    public class AnaliseCobertura
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "Sem nome";
        public int NumParagens { get; set; }
        public bool TemTransporte { get; set; }
    }
}