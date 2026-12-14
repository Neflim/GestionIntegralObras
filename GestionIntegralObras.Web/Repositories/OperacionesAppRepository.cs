using GestionIntegralObras.Web.Data;
using Microsoft.Data.SqlClient;

namespace GestionIntegralObras.Web.Repositories
{
    /// <summary>Un envío del celular ya recibido. <see cref="CodigoHttp"/> es null mientras se está procesando.</summary>
    public record OperacionApp(Guid Id, int UsuarioId, string Ruta, int? CodigoHttp, string? Respuesta);

    /// <summary>
    /// Envíos del celular (tabla OperacionesApp, script ActualizarBase-AppSinSenal.sql), para no cargar dos veces
    /// lo mismo cuando la app reenvía algo que la web ya había guardado.
    /// </summary>
    public interface IOperacionesAppRepository
    {
        /// <summary>Reserva el código para procesarlo. Devuelve null si es nuevo; si ya llegó antes, lo que se guardó.</summary>
        Task<OperacionApp?> ReservarAsync(Guid id, int usuarioId, string ruta);

        /// <summary>Guarda lo que contestó la web, para devolver lo mismo si el envío se repite.</summary>
        Task GuardarRespuestaAsync(Guid id, int codigoHttp, string respuesta);

        /// <summary>Borra la reserva (cuando falló por un problema de la web y el celular tiene que poder reintentar).</summary>
        Task LiberarAsync(Guid id);
    }

    public class OperacionesAppRepository : IOperacionesAppRepository
    {
        private readonly Conexion _conexion;

        public OperacionesAppRepository(Conexion conexion)
        {
            _conexion = conexion;
        }

        public async Task<OperacionApp?> ReservarAsync(Guid id, int usuarioId, string ruta)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            try
            {
                // De paso se borran los de más de 30 días (hay un índice por fecha)
                const string sql = @"
                    DELETE FROM dbo.OperacionesApp WHERE Recibida < DATEADD(day, -30, SYSDATETIME());
                    INSERT INTO dbo.OperacionesApp (Id, UsuarioId, Ruta) VALUES (@Id, @UsuarioId, @Ruta);";
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Id", id);
                cmd.Parameters.AddWithValue("@UsuarioId", usuarioId);
                cmd.Parameters.AddWithValue("@Ruta", ruta.Length > 200 ? ruta[..200] : ruta);
                await cmd.ExecuteNonQueryAsync();
                return null;
            }
            catch (SqlException ex) when (ex.Number is 2627 or 2601)
            {
                // Ya había llegado: se devuelve lo guardado
                using var cmd = new SqlCommand(
                    "SELECT Id, UsuarioId, Ruta, CodigoHttp, Respuesta FROM dbo.OperacionesApp WHERE Id = @Id", conn);
                cmd.Parameters.AddWithValue("@Id", id);
                using var r = await cmd.ExecuteReaderAsync();
                if (!await r.ReadAsync()) return null;
                return new OperacionApp(
                    r.GetGuid(0), r.GetInt32(1), r.GetString(2),
                    r.IsDBNull(3) ? null : r.GetInt32(3),
                    r.IsDBNull(4) ? null : r.GetString(4));
            }
        }

        public async Task GuardarRespuestaAsync(Guid id, int codigoHttp, string respuesta)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand(
                "UPDATE dbo.OperacionesApp SET CodigoHttp = @Codigo, Respuesta = @Respuesta WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@Codigo", codigoHttp);
            cmd.Parameters.AddWithValue("@Respuesta", respuesta);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task LiberarAsync(Guid id)
        {
            using var conn = await _conexion.AbrirConexionAsync();
            using var cmd = new SqlCommand("DELETE FROM dbo.OperacionesApp WHERE Id = @Id AND CodigoHttp IS NULL", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
