package io.github.neflim.gestionobras.nucleo

import java.net.URI
import java.net.URISyntaxException

/** Pasa a un formato fijo la dirección del servidor que escribió la persona. */
object Direccion {
    /**
     * Acepta cosas como `192.168.0.10:5280`, `http://192.168.0.10:5280/`, `obras.ejemplo.com`
     * o la dirección con `/api` al final, y devuelve `http(s)://servidor[:puerto][/carpeta]`.
     * Si no sirve, tira [IllegalArgumentException] con el motivo para mostrar.
     *
     * @param permiteHttp `true` en la versión «prueba» (la PC en el Wi-Fi); en la «final» solo vale https.
     */
    fun normalizar(texto: String, permiteHttp: Boolean): String {
        var limpio = texto.trim()
        require(limpio.isNotEmpty()) { "Escribí la dirección del servidor." }
        require(!limpio.contains(' ')) { "La dirección no puede tener espacios." }

        if (!limpio.contains("://")) limpio = (if (permiteHttp) "http://" else "https://") + limpio

        val uri = try {
            URI(limpio)
        } catch (_: URISyntaxException) {
            throw IllegalArgumentException("La dirección no es válida.")
        }
        val esquema = uri.scheme?.lowercase()
        require(esquema == "http" || esquema == "https") { "La dirección tiene que empezar con http:// o https://." }
        require(!uri.host.isNullOrBlank()) { "Falta el nombre o la IP del servidor." }
        if (esquema == "http" && !permiteHttp) {
            throw IllegalArgumentException(
                "Esta versión de la app solo se conecta por https. Para probar contra tu PC usá la versión «prueba».",
            )
        }
        require(uri.rawQuery == null && uri.rawFragment == null) { "La dirección no puede tener «?» ni «#»." }

        var carpeta = (uri.rawPath ?: "").trimEnd('/')
        if (carpeta.endsWith("/api", ignoreCase = true)) carpeta = carpeta.dropLast(4).trimEnd('/')
        val puerto = if (uri.port == -1) "" else ":${uri.port}"
        return "$esquema://${uri.host.lowercase()}$puerto$carpeta"
    }
}
