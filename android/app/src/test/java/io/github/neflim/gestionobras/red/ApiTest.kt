package io.github.neflim.gestionobras.red

import com.sun.net.httpserver.HttpExchange
import com.sun.net.httpserver.HttpServer
import io.github.neflim.gestionobras.nucleo.Sesion
import org.json.JSONObject
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Before
import org.junit.Test
import java.net.InetSocketAddress
import java.net.ServerSocket

/** Guarda la sesión en memoria, como haría el celular. */
class SesionEnMemoria(var sesion: Sesion? = null) : GuardaSesion {
    override fun leer() = sesion
    override fun guardar(sesion: Sesion?) {
        this.sesion = sesion
    }
}

/** Prueba el cliente contra un servidor falso que responde como la web. */
class ApiTest {
    private lateinit var servidor: HttpServer
    private lateinit var base: String
    private val guarda = SesionEnMemoria()
    private var ahora = 1_000_000L
    private val api get() = Api(base, guarda) { ahora }

    /** Lo que se pidió, en orden: "GET /api/sesion/yo token-1". */
    private val pedidos = mutableListOf<String>()

    /** Token que la web acepta en este momento. */
    private var tokenValido = "token-1"
    private var renovarValido = "renovar-1"
    private var renovaciones = 0

    private fun sesionJson(n: Int) = JSONObject(
        """{"tokenTipo":"Bearer","token":"token-$n","venceEnSegundos":28800,"tokenRenovar":"renovar-$n",
           "usuario":{"id":1,"nombre":"Admin","usuario":"admin","rol":"Administrador","debeCambiarClave":false,
           "permisos":{"verViandas":true,"editarViandas":true,"verAsistencia":true,"editarAsistencia":true,"verPanol":true,"editarPanol":true}}}""",
    )

    private fun responder(ex: HttpExchange, http: Int, cuerpo: String, tipo: String = "application/json") {
        val bytes = cuerpo.toByteArray()
        ex.responseHeaders.add("Content-Type", tipo)
        ex.sendResponseHeaders(http, if (bytes.isEmpty()) -1 else bytes.size.toLong())
        if (bytes.isNotEmpty()) ex.responseBody.use { it.write(bytes) }
        ex.close()
    }

    @Before
    fun arrancar() {
        servidor = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        servidor.createContext("/") { ex ->
            val token = ex.requestHeaders.getFirst("Authorization")?.removePrefix("Bearer ")
            val cuerpo = ex.requestBody.readBytes().toString(Charsets.UTF_8)
            pedidos += "${ex.requestMethod} ${ex.requestURI.path} ${token ?: "-"}"
            when (ex.requestURI.path) {
                "/api/estado" -> responder(ex, 200, """{"app":"Gestión Obras","versionApi":1}""")
                "/api/sesion/ingresar" -> {
                    val js = JSONObject(cuerpo)
                    if (js.getString("clave") == "bien") responder(ex, 200, sesionJson(1).toString())
                    else responder(ex, 401, """{"error":"Usuario o contraseña incorrectos.","codigo":"clave_incorrecta"}""")
                }
                "/api/sesion/renovar" -> {
                    if (JSONObject(cuerpo).getString("tokenRenovar") == renovarValido) {
                        renovaciones++
                        val n = renovaciones + 1
                        tokenValido = "token-$n"
                        renovarValido = "renovar-$n"
                        responder(ex, 200, sesionJson(n).toString())
                    } else {
                        responder(ex, 401, """{"error":"La sesión venció. Volvé a ingresar.","codigo":"sesion_vencida"}""")
                    }
                }
                "/api/sesion/yo" -> {
                    // Como el manejador de tokens de ASP.NET: token vencido = 401 sin cuerpo
                    if (token == tokenValido) responder(ex, 200, sesionJson(1).getJSONObject("usuario").toString())
                    else responder(ex, 401, "")
                }
                "/api/prohibido" -> responder(ex, 403, "")
                "/api/viandas/entregas/9" -> responder(ex, 400, """{"error":"Ese día ya está cerrado."}""")
                "/pagina" -> responder(ex, 200, "<html>hola</html>", "text/html")
                else -> responder(ex, 404, "")
            }
        }
        servidor.start()
        base = "http://127.0.0.1:${servidor.address.port}"
    }

    @After
    fun parar() = servidor.stop(0)

    private fun error(bloque: () -> Unit): ErrorApi {
        try {
            bloque()
        } catch (e: ErrorApi) {
            return e
        }
        fail("Tendría que haber fallado")
        throw IllegalStateException()
    }

    @Test
    fun reconoceLaWeb() {
        api.comprobar()
    }

    @Test
    fun otraCosaEnEsePuerto() {
        val e = error { Api("$base/pagina", guarda).comprobar() }
        assertEquals(Api.NO_ES_EL_SERVIDOR, e.codigo)
    }

    @Test
    fun ingresarGuardaLaSesion() {
        val s = api.ingresar("admin", "bien")
        assertEquals("token-1", s.token)
        assertEquals(ahora + 28_800_000L, s.venceEn)
        assertEquals("token-1", guarda.sesion?.token)
    }

    @Test
    fun claveIncorrectaMuestraElMensajeDeLaWeb() {
        val e = error { api.ingresar("admin", "mal") }
        assertEquals("Usuario o contraseña incorrectos.", e.message)
        assertEquals("clave_incorrecta", e.codigo)
        assertNull(guarda.sesion)
    }

    @Test
    fun tokenVencidoSeRenuevaSoloYReintenta() {
        api.ingresar("admin", "bien")
        tokenValido = "token-que-ya-no-vale" // la web dejó de aceptar token-1
        renovarValido = "renovar-1"
        assertEquals("admin", api.yo().usuario)
        assertEquals(1, renovaciones)
        assertEquals("token-2", guarda.sesion?.token)
        assertEquals(
            listOf("POST /api/sesion/ingresar -", "GET /api/sesion/yo token-1", "POST /api/sesion/renovar -", "GET /api/sesion/yo token-2"),
            pedidos,
        )
    }

    @Test
    fun porVencerSeRenuevaAntesDePedir() {
        api.ingresar("admin", "bien")
        ahora += 28_800_000L - 30_000L // faltan 30 segundos
        api.yo()
        assertEquals(listOf("POST /api/sesion/renovar -", "GET /api/sesion/yo token-2"), pedidos.drop(1))
    }

    @Test
    fun siTampocoSePuedeRenovarSeCierraLaSesion() {
        api.ingresar("admin", "bien")
        tokenValido = "otro"
        renovarValido = "otro" // por ejemplo, le cambiaron la contraseña en la web
        val e = error { api.yo() }
        assertEquals(Api.SESION_VENCIDA, e.codigo)
        assertNull(guarda.sesion)
    }

    @Test
    fun sinSesionGuardadaPideIngresar() {
        assertEquals(Api.SESION_VENCIDA, error { api.yo() }.codigo)
    }

    @Test
    fun erroresDeLaWebYSinPermiso() {
        api.ingresar("admin", "bien")
        assertEquals("Ese día ya está cerrado.", error { api.conSesion("POST", "/api/viandas/entregas/9", JSONObject()) }.message)
        assertEquals("sin_permiso", error { api.conSesion("GET", "/api/prohibido", null) }.codigo)
    }

    @Test
    fun servidorApagado() {
        val libre = ServerSocket(0).use { it.localPort }
        val e = error { Api("http://127.0.0.1:$libre", guarda).comprobar() }
        assertEquals(Api.SIN_CONEXION, e.codigo)
        assertTrue(e.message!!.contains("No se pudo conectar"))
    }
}
