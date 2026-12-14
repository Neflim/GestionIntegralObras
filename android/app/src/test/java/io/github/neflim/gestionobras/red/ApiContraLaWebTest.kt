package io.github.neflim.gestionobras.red

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test

/**
 * Prueba el cliente contra la web de verdad, si hay una corriendo con la base demo.
 * Se activa con la variable API_PRUEBA (por ejemplo http://127.0.0.1:5280). Si no está, se saltea.
 * Usa el usuario «supervisor», que solo consulta: no carga nada en la base.
 */
class ApiContraLaWebTest {
    private val direccion: String? = System.getenv("API_PRUEBA")?.takeIf { it.isNotBlank() }

    @Test
    fun ingresaYLeeConUnSupervisor() {
        assumeTrue("Sin API_PRUEBA: no hay una web para probar", direccion != null)
        val guarda = SesionEnMemoria()
        val api = Api(direccion!!, guarda)
        api.comprobar()

        // La contraseña puede ser la inicial o la que dejaron otras pruebas
        // Primero la más probable: cada intento fallido cuenta para el bloqueo de la web (5 en 15 minutos)
        val probadas = listOfNotNull(System.getenv("API_PRUEBA_CLAVE"), "Prueba-Api-2026", "Prueba-App-2026", "Admin123!").distinct()
        val sesion = probadas.firstNotNullOf { clave ->
            try {
                val s = api.ingresar("supervisor", clave)
                // Base demo recién creada: se cambia la contraseña inicial, como haría la app
                if (s.usuario.debeCambiarClave) api.cambiarClave(clave, "Prueba-App-2026") else s
            } catch (e: ErrorApi) {
                if (e.codigo != "clave_incorrecta") throw e
                null
            }
        }
        assertFalse(sesion.usuario.debeCambiarClave)
        assertEquals("Supervisor", sesion.usuario.rol)

        val p = api.yo().permisos
        assertTrue(p.verViandas && p.verAsistencia && p.verPanol)
        assertFalse(p.editarViandas || p.editarAsistencia || p.editarPanol)

        // Lo que van a usar las pantallas de la etapa 4
        val viandas = api.conSesion("GET", "/api/viandas", null)
        assertFalse(viandas.getBoolean("puedeEditar"))
        assertTrue(api.conSesion("GET", "/api/panol/entregas", null).has("entregas"))

        // Lo que no puede hacer un supervisor llega como error en español
        val e = try {
            api.conSesion("GET", "/api/panol/opciones", null)
            null
        } catch (e: ErrorApi) {
            e
        }
        assertEquals(403, e?.http)
    }
}
