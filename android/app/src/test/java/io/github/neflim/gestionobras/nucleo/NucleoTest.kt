package io.github.neflim.gestionobras.nucleo

import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

class NucleoTest {
    private fun falla(texto: String, permiteHttp: Boolean, contiene: String) {
        try {
            Direccion.normalizar(texto, permiteHttp)
            fail("«$texto» tendría que fallar")
        } catch (e: IllegalArgumentException) {
            assertTrue("Mensaje: ${e.message}", e.message!!.contains(contiene))
        }
    }

    @Test
    fun direccionDeLaPcEnElWifi() {
        assertEquals("http://192.168.0.10:5280", Direccion.normalizar("192.168.0.10:5280", true))
        assertEquals("http://192.168.0.10:5280", Direccion.normalizar("  http://192.168.0.10:5280/ ", true))
        assertEquals("http://192.168.0.10:5280", Direccion.normalizar("http://192.168.0.10:5280/api", true))
        assertEquals("http://192.168.0.10:5280", Direccion.normalizar("http://192.168.0.10:5280/api/", true))
    }

    @Test
    fun direccionHosteada() {
        assertEquals("https://obras.ejemplo.com", Direccion.normalizar("obras.ejemplo.com", false))
        assertEquals("https://obras.ejemplo.com", Direccion.normalizar("HTTPS://Obras.Ejemplo.com/", false))
        // Si la web está en una carpeta del hosting, se respeta
        assertEquals("https://ejemplo.com/obras", Direccion.normalizar("https://ejemplo.com/obras/api", false))
        // En la versión de prueba también se puede usar https
        assertEquals("https://obras.ejemplo.com", Direccion.normalizar("https://obras.ejemplo.com", true))
    }

    @Test
    fun direccionesQueNoSirven() {
        falla("", true, "Escribí")
        falla("192.168.0.10 :5280", true, "espacios")
        falla("http://192.168.0.10:5280", false, "solo se conecta por https")
        falla("ftp://servidor", true, "http://")
        falla("http://servidor/?a=1", true, "«?»")
        falla("http://", true, "")
    }

    @Test
    fun leeLaSesionComoLaMandaLaWeb() {
        // Copiado de una respuesta real de /api/sesion/ingresar (base demo)
        val js = JSONObject(
            """{"tokenTipo":"Bearer","token":"abc","venceEnSegundos":28800,"tokenRenovar":"def",
               "usuario":{"id":5,"nombre":"Responsable Viandas","usuario":"viandas","rol":"Responsable de viandas",
               "debeCambiarClave":true,"permisos":{"verViandas":true,"editarViandas":true,"verAsistencia":false,
               "editarAsistencia":false,"verPanol":false,"editarPanol":false}}}""",
        )
        val s = leerSesion(js, ahora = 1_000)
        assertEquals("abc", s.token)
        assertEquals("def", s.tokenRenovar)
        assertEquals(1_000 + 28_800_000L, s.venceEn)
        assertEquals("viandas", s.usuario.usuario)
        assertTrue(s.usuario.debeCambiarClave)
        assertTrue(s.usuario.permisos.verViandas && s.usuario.permisos.editarViandas)
        assertFalse(s.usuario.permisos.verAsistencia || s.usuario.permisos.verPanol)
        assertTrue(s.usuario.permisos.alguno)
    }

    @Test
    fun elUsuarioGuardadoVuelveIgual() {
        val u = Usuario(1, "Ana Prueba", "ana", "Supervisor", false, Permisos(true, false, true, false, true, false))
        assertEquals(u, leerUsuario(JSONObject(u.aJson().toString())))
    }

    @Test
    fun sinPermisosNoHayModulos() {
        assertFalse(leerPermisos(null).alguno)
        assertFalse(leerPermisos(JSONObject("{}")).alguno)
    }
}
