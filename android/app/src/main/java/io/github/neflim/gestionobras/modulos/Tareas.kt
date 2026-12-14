package io.github.neflim.gestionobras.modulos

import io.github.neflim.gestionobras.nucleo.Envio
import io.github.neflim.gestionobras.red.Api
import io.github.neflim.gestionobras.red.Cambio
import org.json.JSONObject
import java.time.LocalDate
import java.time.LocalTime
import java.time.format.DateTimeFormatter

/** Lo que cada parte (viandas, asistencia, pañol) le pide al ViewModel. */
interface Tareas {
    /** Hace [trabajo] con la API en otro hilo y después [listo] en el hilo de la pantalla. Si falla, el error queda a la vista. */
    fun <T> pedir(trabajo: (Api) -> T, listo: (T) -> Unit)

    /**
     * Trae datos de la web ([ruta], un GET) y los guarda en el celular con [clave].
     * Sin señal, usa lo último guardado con esa clave (y la pantalla avisa desde cuándo).
     */
    fun <T> leer(clave: String, ruta: String, convertir: (JSONObject) -> T, listo: (T) -> Unit)

    /**
     * Hace un cambio en la web. Si no hay señal, queda en «Sin enviar» y se manda solo cuando vuelva.
     * [listo] recibe `true` si llegó a la web (conviene volver a leer) o `false` si quedó guardado.
     * Si la web lo rechaza, se muestra el motivo y [listo] no se llama.
     */
    fun cambiar(cambio: Cambio, listo: (enviado: Boolean) -> Unit)

    /** Los cambios sin enviar de una pantalla, para mostrarlos encima de los datos. */
    fun pendientesDe(vista: String): List<Envio>

    fun avisar(texto: String)

    fun mostrarError(texto: String)

    /** Pregunta antes de algo que no se puede deshacer fácil (cerrar el día, marcar a todos). */
    fun confirmar(confirmacion: Confirmacion)

    /** El día de hoy en el celular. En las pruebas, uno fijo. */
    fun hoy(): LocalDate

    fun ahora(): LocalTime
}

data class Confirmacion(val titulo: String, val texto: String, val boton: String, val accion: () -> Unit)

private val FormatoHora = DateTimeFormatter.ofPattern("HH:mm")

fun LocalTime.enTexto(): String = format(FormatoHora)

/** "8:5", "08:05" y "0805" pasan a "08:05"; si no es una hora válida, null. */
fun horaValida(texto: String): String? {
    val limpio = texto.trim()
    val partes = when {
        limpio.contains(':') -> limpio.split(':')
        limpio.length == 4 && limpio.all(Char::isDigit) -> listOf(limpio.take(2), limpio.drop(2))
        else -> return null
    }
    if (partes.size != 2) return null
    val h = partes[0].toIntOrNull() ?: return null
    val m = partes[1].toIntOrNull() ?: return null
    if (h !in 0..23 || m !in 0..59 || partes[1].length != 2) return null
    return "%02d:%02d".format(h, m)
}
