using Microsoft.EntityFrameworkCore;
using SaudeMinho.Data.Models;
using NetTopologySuite;

namespace SaudeMinho.Data.Context
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Freguesia> Freguesias { get; set; }
        public DbSet<Municipio> Municipios { get; set; }
        public DbSet<ServicoSaude> Hospitais { get; set; }
        public DbSet<ServicoSaude> Urgencias { get; set; }
        public DbSet<ServicoSaude> CentrosSaude { get; set; }
        public DbSet<ServicoSaude> Farmacias { get; set; }
        public DbSet<Paragem> ParagensAutocarro { get; set; }
        public DbSet<Paragem> EstacoesComboio { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasPostgresExtension("postgis");

            modelBuilder.Entity<Freguesia>(entity =>
            {
                entity.ToTable("freguesias_minho");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Freguesia1).HasColumnName("freguesia");
                entity.Property(e => e.Municipio).HasColumnName("municipio");
                entity.Property(e => e.DistritoIlha).HasColumnName("distrito_ilha");
                entity.Property(e => e.AreaHa).HasColumnName("area_ha");
                entity.Property(e => e.Geom).HasColumnName("geom");
            });

            modelBuilder.Entity<Municipio>(entity =>
            {
                entity.ToTable("municipios_minho");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Municipio1).HasColumnName("municipio");
                entity.Property(e => e.DistritoIlha).HasColumnName("distrito_ilha");
                entity.Property(e => e.AreaHa).HasColumnName("area_ha");
                entity.Property(e => e.Geom).HasColumnName("geom");
            });

            modelBuilder.Entity<ServicoSaude>(entity =>
            {
                entity.ToTable("hospital");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).HasColumnName("name");
                entity.Property(e => e.Amenity).HasColumnName("amenity");
                entity.Property(e => e.Geom).HasColumnName("geom");
            });

            modelBuilder.Entity<Paragem>(entity =>
            {
                entity.ToTable("paragens_autocarro");
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Name).HasColumnName("name");
                entity.Property(e => e.Operator).HasColumnName("operator");
                entity.Property(e => e.Geom).HasColumnName("geom");
            });
        }
    }
}