package io.github.neflim.gestionobras.red

import io.github.neflim.gestionobras.nucleo.Sesion
import io.github.neflim.gestionobras.nucleo.Usuario
import io.github.neflim.gestionobras.nucleo.leerSesion
import io.github.neflim.gestionobras.nucleo.leerUsuario
import org.json.JSONException
import org.json.JSONObject
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL

/**
 * Un error para mostrar tal cual. [codigo] es el que manda la web (por ejemplo `sesion_vencida`)
 * o uno propio de la app (`sin_conexion`, `no_es_el_servidor`); [http] es 0 si no hubo respuesta.
 */
class ErrorApi(mensaje: String, val codigo: String?, val http: Int) : Exception(mensaje)

/** Dónde queda guardada la sesión. En el celular, cifrada (ver AlmacenSesion); en las pruebas, en memoria. */
interface GuardaSesion {
    fun leer(): Sesion?
    fun guardar(sesion: Sesion?)
}

/**
 * Habla con la API de la web. Todas las funciones bloquean: hay que llamarlas fuera del hilo de la pantalla.
 * Si el token venció, lo renueva solo una vez con el token de renovar; si tampoco sirve, borra la sesión.
 */
class Api(
    private val base: String,
    private val guarda: GuardaSesion,
    private val reloj: () -> Long = System::currentTimeMillis,
) {
    companion object {
        /** Versión de la API que entiende esta app (la web la informa en /api/estado). */
        const val VERSION_API = 1

        const val SIN_CONEXION = "sin_conexion"
        const val NO_ES_EL_SERVIDOR = "no_es_el_servidor"
        const val SESION_VENCIDA = "sesion_vencida"

        /** Encabezado con el código único de cada cambio: si se reenvía, la web no lo carga dos veces. */
        const val ENCABEZADO_OPERACION = "X-Operacion-Id"

        private const val ESPERA_CONEXION_MS = 8_000
        private const val ESPERA_RESPUESTA_MS = 20_000

        /** Se renueva un poco antes de que venza, para no cortar un pedido a la mitad. */
        private const val MARGEN_RENOVAR_MS = 60_000L
    }

    private class Respuesta(val http: Int, val json: JSONObject?)

    /** Comprueba que en esa dirección esté la web de Gestión Obras y que su API sea compatible. */
    fun comprobar() {
        val r = enviar("GET", "/api/estado", null, null)
        val js = r.json
        if (r.http != 200 || js == null || js.optString("app") != "Gestión Obras") {
            throw ErrorApi("En esa dirección no está la web de Gestión Obras. Revisá la IP y el puerto.", NO_ES_EL_SERVIDOR, r.http)
        }
        if (js.optInt("versionApi") < VERSION_API) {
            throw ErrorApi("La web es más vieja que esta app. Actualizá la web.", "version", r.http)
        }
    }

    fun ingresar(usuario: String, clave: String): Sesion {
        val r = enviar("POST", "/api/sesion/ingresar", JSONObject().put("usuario", usuario).put("clave", clave), null)
        val sesion = leerSesion(exigirOk(r), reloj())
        guarda.guardar(sesion)
        return sesion
    }

    /** Quién es y qué puede hacer, según la web ahora (los permisos pueden haber cambiado). */
    fun yo(): Usuario {
        val usuario = leerUsuario(conSesion("GET", "/api/sesion/yo", null))
        guarda.leer()?.let { guarda.guardar(it.copy(usuario = usuario)) }
        return usuario
    }

    fun cambiarClave(actual: String, nueva: String): Sesion {
        val js = conSesion("POST", "/api/sesion/cambiar-clave", JSONObject().put("claveActual", actual).put("claveNueva", nueva))
        val sesion = leerSesion(js, reloj())
        guarda.guardar(sesion)
        return sesion
    }

    fun salir() = guarda.guardar(null)

    /**
     * Pedido con el token de la sesión guardada. Lo usan las pantallas de viandas, asistencia y pañol.
     * Si el token venció lo renueva y vuelve a probar una vez.
     * [operacionId]: el código único de un cambio (ver [ENCABEZADO_OPERACION]).
     */
    fun conSesion(metodo: String, ruta: String, cuerpo: JSONObject?, operacionId: String? = null): JSONObject {
        var sesion = guarda.leer() ?: throw sesionVencida()
        if (sesion.venceEn - reloj() < MARGEN_RENOVAR_MS) sesion = renovar(sesion)

        var r = enviar(metodo, ruta, cuerpo, sesion.token, operacionId)
        if (r.http == 401) {
            sesion = renovar(sesion)
            r = enviar(metodo, ruta, cuerpo, sesion.token, operacionId)
        }
        if (r.http == 401) {
            guarda.guardar(null)
            throw sesionVencida()
        }
        return exigirOk(r)
    }

    private fun renovar(sesion: Sesion): Sesion {
        val r = enviar("POST", "/api/sesion/renovar", JSONObject().put("tokenRenovar", sesion.tokenRenovar), null)
        if (r.http == 401) {
            guarda.guardar(null)
            throw sesionVencida(r.json?.optString("error"))
        }
        val nueva = leerSesion(exigirOk(r), reloj())
        guarda.guardar(nueva)
        return nueva
    }

    private fun sesionVencida(mensaje: String? = null) =
        ErrorApi(mensaje?.takeIf { it.isNotBlank() } ?: "La sesión venció. Volvé a ingresar.", SESION_VENCIDA, 401)

    /** Devuelve el JSON si salió bien; si no, tira [ErrorApi] con el mensaje en español que mandó la web. */
    private fun exigirOk(r: Respuesta): JSONObject {
        if (r.http in 200..299 && r.json != null) return r.json
        val js = r.json
        val mensaje = js?.optString("error")?.takeIf { it.isNotBlank() }
        val codigo = js?.optString("codigo")?.takeIf { it.isNotBlank() }
        if (mensaje != null) throw ErrorApi(mensaje, codigo, r.http)
        throw when (r.http) {
            401 -> sesionVencida()
            403 -> ErrorApi("Tu usuario no tiene permiso para esto.", "sin_permiso", 403)
            404 -> ErrorApi("En esa dirección no está la web de Gestión Obras, o está desactualizada.", NO_ES_EL_SERVIDOR, 404)
            in 500..599 -> ErrorApi("El servidor tuvo un problema (código ${r.http}). Probá de nuevo en un rato.", "servidor", r.http)
            else -> ErrorApi("Respuesta inesperada del servidor (código ${r.http}).", "inesperado", r.http)
        }
    }

    private fun enviar(metodo: String, ruta: String, cuerpo: JSONObject?, token: String?, operacionId: String? = null): Respuesta {
        val conexion = try {
            URL(base + ruta).openConnection() as HttpURLConnection
        } catch (e: IOException) {
            throw sinConexion(e)
        }
        try {
            conexion.requestMethod = metodo
            conexion.connectTimeout = ESPERA_CONEXION_MS
            conexion.readTimeout = ESPERA_RESPUESTA_MS
            conexion.instanceFollowRedirects = false
            conexion.setRequestProperty("Accept", "application/json")
            if (token != null) conexion.setRequestProperty("Authorization", "Bearer $token")
            if (operacionId != null) conexion.setRequestProperty(ENCABEZADO_OPERACION, operacionId)
            if (cuerpo != null) {
                conexion.doOutput = true
                conexion.setRequestProperty("Content-Type", "application/json; charset=utf-8")
                conexion.outputStream.use { it.write(cuerpo.toString().toByteArray(Charsets.UTF_8)) }
            }
            val http = conexion.responseCode
            val flujo = if (http >= 400) conexion.errorStream else conexion.inputStream
            val texto = flujo?.use { it.readBytes().toString(Charsets.UTF_8) } ?: ""
            val json = if (texto.isBlank()) {
                null
            } else {
                try {
                    JSONObject(texto)
                } catch (_: JSONException) {
                    // Contestó algo que no es la API (una página, otro programa en ese puerto)
                    throw ErrorApi("En esa dirección no está la web de Gestión Obras. Revisá la IP y el puerto.", NO_ES_EL_SERVIDOR, http)
                }
            }
            return Respuesta(http, json)
        } catch (e: IOException) {
            throw sinConexion(e)
        } finally {
            conexion.disconnect()
        }
    }

    private fun sinConexion(e: IOException): ErrorApi {
        val detalle = e.message.orEmpty()
        val mensaje = when {
            detalle.contains("Cleartext", ignoreCase = true) ->
                "Esta versión de la app no permite http. Usá una dirección https o la versión «prueba»."
            e is javax.net.ssl.SSLException ->
                "No se pudo hacer una conexión segura con el servidor (certificado https)."
            else ->
                "No se pudo conectar con el servidor. Revisá la señal o el Wi-Fi, y que la web esté encendida."
        }
        return ErrorApi(mensaje, SIN_CONEXION, 0)
    }
}
