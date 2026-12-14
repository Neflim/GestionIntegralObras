package io.github.neflim.gestionobras.red

import com.sun.net.httpserver.HttpServer
import io.github.neflim.gestionobras.nucleo.ColaEnvios
import io.github.neflim.gestionobras.nucleo.TextoEnMemoria
import org.json.JSONObject
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import java.net.InetSocketAddress

/** Envío de lo pendiente contra un servidor falso que se porta como la web (código único incluido). */
class EnviadorTest {
    private lateinit var servidor: HttpServer
    private lateinit var base: String
    private val guarda = SesionEnMemoria()
    private val cola = ColaEnvios(TextoEnMemoria())

    /** Lo que la web cargó de verdad (una vez por código). */
    private val cargados = mutableListOf<String>()

    /** Códigos ya vistos, como la tabla OperacionesApp. */
    private val vistos = mutableSetOf<String>()

    /** Rutas que la web rechaza con 400, y si «se cae» (503). */
    private val rechaza = mutableSetOf<String>()
    private var caida = false

    @Before
    fun arrancar() {
        servidor = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        servidor.createContext("/") { ex ->
            val ruta = ex.requestURI.path
            val id = ex.requestHeaders.getFirst("X-Operacion-Id")
            val (codigo, cuerpo) = when {
                ruta == "/api/sesion/renovar" -> 401 to """{"error":"La sesión venció.","codigo":"sesion_vencida"}"""
                caida -> 503 to """{"error":"No se pudo acceder a la base de datos.","codigo":"sin_base"}"""
                ruta in rechaza -> 400 to """{"error":"El día está cerrado."}"""
                id != null && id in vistos -> 200 to """{"mensaje":"repetido"}"""
                else -> {
                    if (id != null) vistos += id
                    cargados += ruta
                    200 to """{"mensaje":"ok"}"""
                }
            }
            val bytes = cuerpo.toByteArray()
            ex.responseHeaders.add("Content-Type", "application/json")
            ex.sendResponseHeaders(codigo, bytes.size.toLong())
            ex.responseBody.use { it.write(bytes) }
        }
        servidor.start()
        base = "http://127.0.0.1:${servidor.address.port}"
        // Sesión válida por 8 horas
        guarda.sesion = io.github.neflim.gestionobras.nucleo.Sesion(
            "token", "renovar", System.currentTimeMillis() + 8 * 3_600_000L,
            io.github.neflim.gestionobras.nucleo.Usuario(1, "Ana", "ana", "Administrador", false, io.github.neflim.gestionobras.nucleo.Permisos.Ninguno),
        )
    }

    @After
    fun parar() = servidor.stop(0)

    private val api get() = Api(base, guarda)
    private val sinSenal get() = Api("http://127.0.0.1:" + java.net.ServerSocket(0).use { it.localPort }, guarda)

    private fun cambio(ruta: String) = Cambio("POST", ruta, JSONObject(), "cambio $ruta", "vista")

    @Test
    fun conSenalSaleEnElMomento() {
        val r = Cambios(cola).hacer(api, cambio("/api/a"), "ana")
        assertEquals(ResultadoCambio.Enviado, r)
        assertEquals(listOf("/api/a"), cargados)
        assertTrue(cola.todos().isEmpty())
    }

    @Test
    fun sinSenalQuedaGuardadoYDespuesSaleEnOrden() {
        val cambios = Cambios(cola)
        assertTrue(cambios.hacer(sinSenal, cambio("/api/1"), "ana") is ResultadoCambio.Guardado)
        assertTrue(cambios.hacer(sinSenal, cambio("/api/2"), "ana") is ResultadoCambio.Guardado)
        // Aunque vuelva la señal, el tercero espera su turno detrás de los otros
        assertTrue(cambios.hacer(api, cambio("/api/3"), "ana") is ResultadoCambio.Guardado)
        assertTrue(cargados.isEmpty())

        val r = enviarPendientes(api, cola, "ana")
        assertEquals(3, r.enviados)
        assertNull(r.pausa)
        assertEquals(listOf("/api/1", "/api/2", "/api/3"), cargados)
        assertTrue(cola.todos().isEmpty())
    }

    @Test
    fun siLaRespuestaSePierdeElReenvioNoDuplica() {
        Cambios(cola).hacer(sinSenal, cambio("/api/entrega"), "ana")
        val envio = cola.todos().single()
        // La web lo recibió, pero la respuesta no llegó al celular (se cortó la señal en ese momento)
        api.conSesion("POST", envio.ruta, envio.cuerpoJson(), envio.id)
        assertEquals(1, cargados.size)
        // El celular lo sigue teniendo pendiente y lo reenvía con el mismo código
        enviarPendientes(api, cola, "ana")
        assertEquals("La web lo cargó una sola vez", 1, cargados.size)
        assertTrue(cola.todos().isEmpty())
    }

    @Test
    fun siLaWebRechazaUnoSigueConLosDemas() {
        val cambios = Cambios(cola)
        for (n in 1..3) cambios.hacer(sinSenal, cambio("/api/$n"), "ana")
        rechaza += "/api/2"
        val r = enviarPendientes(api, cola, "ana")
        assertEquals(2, r.enviados)
        assertEquals(1, r.rechazados)
        assertEquals(listOf("/api/1", "/api/3"), cargados)
        val rechazado = cola.todos().single()
        assertEquals("El día está cerrado.", rechazado.rechazo)
        // Un rechazado no se vuelve a mandar solo
        assertEquals(0, enviarPendientes(api, cola, "ana").enviados)
        // Reintentar (por ejemplo, después de reabrir el día desde la web)
        rechaza.clear()
        cola.reintentar(rechazado.id)
        assertEquals(1, enviarPendientes(api, cola, "ana").enviados)
    }

    @Test
    fun sinSenalOWebCaidaParaYEspera() {
        val cambios = Cambios(cola)
        for (n in 1..2) cambios.hacer(sinSenal, cambio("/api/$n"), "ana")
        val r1 = enviarPendientes(sinSenal, cola, "ana")
        assertEquals(0, r1.enviados)
        assertTrue(r1.pausa!!.contains("No se pudo conectar"))
        caida = true
        val r2 = enviarPendientes(api, cola, "ana")
        assertEquals(0, r2.enviados)
        assertEquals(0, r2.rechazados)
        assertEquals("Una caída de la web no los marca como rechazados", 2, cola.pendientes().size)
    }

    @Test
    fun soloMandaLoDelUsuarioActual() {
        val cambios = Cambios(cola)
        cambios.hacer(sinSenal, cambio("/api/de-ana"), "ana")
        cambios.hacer(sinSenal, cambio("/api/de-otro"), "otro")
        enviarPendientes(api, cola, "ana")
        assertEquals(listOf("/api/de-ana"), cargados)
        assertEquals(listOf("otro"), cola.todos().map { it.usuario })
    }

    @Test
    fun unErrorDeDatosNoSeGuarda() {
        rechaza += "/api/mal"
        val r = Cambios(cola).hacer(api, cambio("/api/mal"), "ana")
        assertTrue(r is ResultadoCambio.Rechazado)
        assertEquals("El día está cerrado.", (r as ResultadoCambio.Rechazado).mensaje)
        assertTrue(cola.todos().isEmpty())
    }
}
