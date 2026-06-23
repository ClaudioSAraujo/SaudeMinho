using Microsoft.EntityFrameworkCore;
using SaudeMinho.Data.Context;
using SaudeMinho.Data.Models;
using NetTopologySuite.Geometries;

namespace SaudeMinho.Services
{
    public class GeoService
    {
        private readonly AppDbContext _db;

        public GeoService(AppDbContext db)
        {
            _db = db;
        }

        // Buscar todas as freguesias do Minho
        public async Task<List<Freguesia>> GetFreguesiasAsync()
        {
            return await _db.Freguesias.ToListAsync();
        }

        // Buscar todos os municípios do Minho
        public async Task<List<Municipio>> GetMunicipiosAsync()
        {
            return await _db.Municipios.ToListAsync();
        }

        // Buscar todos os hospitais
        public async Task<List<ServicoSaude>> GetHospitaisAsync()
        {
            return await _db.Hospitais.ToListAsync();
        }

        // Buscar todas as farmácias
        public async Task<List<ServicoSaude>> GetFarmaciasAsync()
        {
            return await _db.Farmacias.ToListAsync();
        }

        // Buscar paragens de autocarro
        public async Task<List<Paragem>> GetParagensAutocarroAsync()
        {
            return await _db.ParagensAutocarro.ToListAsync();
        }

        // Análise espacial — serviços num raio (em metros) a partir de um ponto
        public async Task<List<ServicoSaude>> GetServicosNoRaioAsync(double lat, double lon, double raioMetros)
        {
            var ponto = new Point(lon, lat) { SRID = 4326 };

            return await _db.Hospitais
                .Where(h => h.Geom != null &&
                    h.Geom.IsWithinDistance(ponto, raioMetros / 111320.0))
                .ToListAsync();
        }

        // Análise espacial — serviço mais próximo de um ponto
        public async Task<ServicoSaude?> GetHospitalMaisProximoAsync(double lat, double lon)
        {
            var ponto = new Point(lon, lat) { SRID = 4326 };

            return await _db.Hospitais
                .OrderBy(h => h.Geom!.Distance(ponto))
                .FirstOrDefaultAsync();
        }
        public async Task<List<ParagemProxima>> GetParagensProximasAsync(double lat, double lng, int raioMetros = 1000)
        {
            var connString = "Host=localhost;Port=5432;Database=saudeminho;Username=admin;Password=admin123";
            var result = new List<ParagemProxima>();

            var sql = $@"
        SELECT
            p.name,
            ST_Y(ST_Transform(p.geom, 4326)) AS lat,
            ST_X(ST_Transform(p.geom, 4326)) AS lng,
            ROUND(ST_Distance(
                ST_Transform(p.geom, 3763),
                ST_Transform(ST_SetSRID(ST_MakePoint({lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}), 4326), 3763)
            ))::int AS distancia_metros
        FROM paragens_autocarro p
        WHERE ST_DWithin(
            ST_Transform(p.geom, 3763),
            ST_Transform(ST_SetSRID(ST_MakePoint({lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}, {lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}), 4326), 3763),
            {raioMetros}
        )
        ORDER BY distancia_metros
        LIMIT 20";

            await using var conn = new Npgsql.NpgsqlConnection(connString);
            await conn.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                result.Add(new ParagemProxima
                {
                    Name = reader.IsDBNull(0) ? "Paragem s/nome" : reader.GetString(0),
                    Lat = reader.GetDouble(1),
                    Lng = reader.GetDouble(2),
                    DistanciaMetros = reader.GetInt32(3)
                });
            }

            return result;
        }
        public async Task<List<AnaliseCobertura>> AnalisarCoberturaTransporte(string tipoServico, int raioMetros)
        {
            var sql = $@"
        SELECT 
            s.id,
            s.name,
            COUNT(p.id) as num_paragens,
            CASE WHEN COUNT(p.id) > 0 THEN true ELSE false END as tem_transporte
        FROM {tipoServico} s
        LEFT JOIN paragens_autocarro p 
            ON ST_DWithin(
                ST_Transform(s.geom, 3763),
                ST_Transform(p.geom, 3763),
                {raioMetros}
            )
        GROUP BY s.id, s.name
        ORDER BY s.name";

            var result = new List<AnaliseCobertura>();

            var connString = "Host=localhost;Port=5432;Database=saudeminho;Username=admin;Password=admin123";

            await using var conn = new Npgsql.NpgsqlConnection(connString);
            await conn.OpenAsync();

            await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                result.Add(new AnaliseCobertura
                {
                    Id = reader.IsDBNull(0) ? "" : reader.GetValue(0).ToString()!,
                    Name = reader.IsDBNull(1) ? "Sem nome" : reader.GetString(1),
                    NumParagens = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2)),
                    TemTransporte = reader.IsDBNull(3) ? false : Convert.ToBoolean(reader.GetValue(3))
                });
            }

            return result;
        }

        public async Task<List<CoberturaMunicipio>> GetCoberturaPorMunicipioAsync(List<string> servicos, List<string> transportes, int raioMetros)
        {
            var connString = "Host=localhost;Port=5432;Database=saudeminho;Username=admin;Password=admin123";
            var result = new List<CoberturaMunicipio>();

            var unionServicos = string.Join(" UNION ALL ", servicos.Select(s => $"SELECT id, geom FROM {s}"));
            var unionTransportes = string.Join(" UNION ALL ", transportes.Select(t => $"SELECT id, geom FROM {t}"));

            var sql = $@"
        SELECT municipio, total_servicos, com_transporte
        FROM (
            SELECT
                m.municipio AS municipio,
                COUNT(s.id) AS total_servicos,
                COUNT(CASE WHEN sub.tem_transporte THEN 1 END) AS com_transporte
            FROM municipios_minho m
            LEFT JOIN ({unionServicos}) s
                ON ST_Contains(ST_Transform(m.geom, 4326), s.geom)
            LEFT JOIN LATERAL (
                SELECT EXISTS (
                    SELECT 1 FROM ({unionTransportes}) t
                    WHERE ST_DWithin(
                        ST_Transform(s.geom, 3763),
                        ST_Transform(t.geom, 3763),
                        {raioMetros}
                    )
                ) AS tem_transporte
            ) sub ON true
            GROUP BY m.municipio
        ) AS agregado
        WHERE total_servicos > 0
        ORDER BY com_transporte::float / total_servicos ASC";

            await using var conn = new Npgsql.NpgsqlConnection(connString);
            await conn.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
            await using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var total = reader.GetInt32(1);
                var comTransporte = reader.GetInt32(2);

                result.Add(new CoberturaMunicipio
                {
                    Municipio = reader.GetString(0),
                    TotalServicos = total,
                    ComTransporte = comTransporte,
                    SemTransporte = total - comTransporte,
                    PercentCobertura = total > 0 ? Math.Round(comTransporte * 100.0 / total, 1) : 0
                });
            }

            return result;
        }

        public async Task<List<CoberturaFreguesia>> GetCoberturaPorFreguesiaAsync(List<string> servicos, List<string> transportes, int raioMetros, string nomeMunicipio)
        {
            var connString = "Host=localhost;Port=5432;Database=saudeminho;Username=admin;Password=admin123";
            var result = new List<CoberturaFreguesia>();

            var unionServicos = string.Join(" UNION ALL ", servicos.Select(s => $"SELECT id, geom FROM {s}"));
            var unionTransportes = string.Join(" UNION ALL ", transportes.Select(t => $"SELECT id, geom FROM {t}"));

            var sql = $@"
        SELECT
            f.freguesia,
            COUNT(s.id) AS total_servicos,
            COUNT(CASE WHEN sub.tem_transporte THEN 1 END) AS com_transporte
        FROM freguesias_minho f
        LEFT JOIN ({unionServicos}) s
            ON ST_Contains(ST_Transform(f.geom, 4326), s.geom)
        LEFT JOIN LATERAL (
            SELECT EXISTS (
                SELECT 1 FROM ({unionTransportes}) t
                WHERE ST_DWithin(
                    ST_Transform(s.geom, 3763),
                    ST_Transform(t.geom, 3763),
                    {raioMetros}
                )
            ) AS tem_transporte
        ) sub ON true
        WHERE f.municipio = @municipio
        GROUP BY f.freguesia
        ORDER BY f.freguesia";

            await using var conn = new Npgsql.NpgsqlConnection(connString);
            await conn.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("municipio", nomeMunicipio);
            await using var reader = await cmd.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var total = reader.GetInt32(1);
                var comTransporte = reader.GetInt32(2);

                result.Add(new CoberturaFreguesia
                {
                    Freguesia = reader.GetString(0),
                    TotalServicos = total,
                    ComTransporte = comTransporte,
                    SemTransporte = total - comTransporte,
                    PercentCobertura = total > 0 ? Math.Round(comTransporte * 100.0 / total, 1) : 0
                });
            }

            return result;
        }
        public async Task<double[]?> GetBoundingBoxFreguesiaAsync(string nomeFreguesia, string nomeMunicipio)
        {
            var connString = "Host=localhost;Port=5432;Database=saudeminho;Username=admin;Password=admin123";

            var sql = @"
        SELECT
            ST_XMin(ST_Transform(geom, 4326)) AS min_lng,
            ST_YMin(ST_Transform(geom, 4326)) AS min_lat,
            ST_XMax(ST_Transform(geom, 4326)) AS max_lng,
            ST_YMax(ST_Transform(geom, 4326)) AS max_lat
        FROM freguesias_minho
        WHERE freguesia = @freguesia AND municipio = @municipio
        LIMIT 1";

            await using var conn = new Npgsql.NpgsqlConnection(connString);
            await conn.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("freguesia", nomeFreguesia);
            cmd.Parameters.AddWithValue("municipio", nomeMunicipio);
            await using var reader = await cmd.ExecuteReaderAsync();

            if (await reader.ReadAsync())
            {
                return new double[]
                {
            reader.GetDouble(0), // minLng
            reader.GetDouble(1), // minLat
            reader.GetDouble(2), // maxLng
            reader.GetDouble(3)  // maxLat
                };
            }

            return null;
        }
    }
}