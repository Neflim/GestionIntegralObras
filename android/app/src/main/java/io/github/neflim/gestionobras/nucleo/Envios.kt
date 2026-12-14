package io.github.neflim.gestionobras.nucleo

import org.json.JSONArray
import org.json.JSONObject
import java.util.concurrent.CopyOnWriteArrayList

/**
 * Un cambio anotado en el celular que todavía no llegó a la web (por ejemplo, una vianda entregada sin señal).
 *
 * @param id código único del envío: viaja en el encabezado X-Operacion-Id, así la web no lo carga dos veces.
 * @param vista a qué pantalla pertenece («viandas:2026-12-13:Almuerzo», «asistencia:2026-12-13», «panol»),
 *              para mostrarlo encima de los datos de esa pantalla mientras no se envíe.
 * @param extra datos para mostrarlo (por ejemplo, nombres de una entrega nueva de pañol), en JSON.
 * @param rechazo si la web lo rechazó, el motivo. Los rechazados no se vuelven a mandar solos.
 */
data class Envio(
    val id: String,
    val metodo: String,
    val ruta: String,
    val cuerpo: String,
    val descripcion: String,
    val vista: String,
    val extra: String?,
    val creado: Long,
    val usuario: String,
    val rechazo: String? = null,
) {
    val pendiente get() = rechazo == null
    fun cuerpoJson() = JSONObject(cuerpo)
    fun extraJson() = extra?.let { JSONObject(it) } ?: JSONObject()
}

/** Dónde se guarda un texto (en el celular, un archivo privado de la app; en las pruebas, memoria). */
interface AlmacenTexto {
    fun leer(): String?
    fun escribir(texto: String)
}

class TextoEnMemoria(private var texto: String? = null) : AlmacenTexto {
    override fun leer() = texto
    override fun escribir(texto: String) {
        this.texto = texto
    }
}

/**
 * Lo que quedó sin enviar, en el orden en que se cargó. Se guarda en el celular en cada cambio,
 * así no se pierde si se cierra la app o se apaga el teléfono. La usan la pantalla y el envío en segundo plano.
 */
class ColaEnvios(private val almacen: AlmacenTexto) {
    private val candado = Any()
    private var lista: List<Envio> = cargar()
    private val oyentes = CopyOnWriteArrayList<() -> Unit>()

    fun todos(): List<Envio> = synchronized(candado) { lista }

    fun pendientes(): List<Envio> = todos().filter { it.pendiente }

    fun pendientesDe(usuario: String): List<Envio> = pendientes().filter { it.usuario == usuario }

    /** Los que se muestran encima de una pantalla (solo los que siguen esperando, no los rechazados). */
    fun deVista(vista: String): List<Envio> = pendientes().filter { it.vista == vista }

    fun agregar(envio: Envio) = cambiar { it + envio }

    fun quitar(id: String) = cambiar { l -> l.filterNot { it.id == id } }

    fun rechazar(id: String, motivo: String) = cambiar { l -> l.map { if (it.id == id) it.copy(rechazo = motivo) else it } }

    /** Vuelve a la espera un rechazado (por ejemplo, después de reabrir el día desde la web). */
    fun reintentar(id: String) = cambiar { l -> l.map { if (it.id == id) it.copy(rechazo = null) else it } }

    fun vaciar() = cambiar { emptyList() }

    /** Borra todo lo de un usuario (cuando sale descartando lo que no se envió). */
    fun quitarDe(usuario: String) = cambiar { l -> l.filterNot { it.usuario == usuario } }

    fun alCambiar(oyente: () -> Unit) {
        oyentes += oyente
    }

    fun dejarDeAvisar(oyente: () -> Unit) {
        oyentes -= oyente
    }

    private fun cambiar(cambio: (List<Envio>) -> List<Envio>) {
        synchronized(candado) {
            lista = cambio(lista)
            almacen.escribir(aJson(lista))
        }
        oyentes.forEach { it() }
    }

    private fun cargar(): List<Envio> {
        val texto = almacen.leer() ?: return emptyList()
        return try {
            val js = JSONArray(texto)
            List(js.length()) { i ->
                val o = js.getJSONObject(i)
                Envio(
                    id = o.getString("id"),
                    metodo = o.getString("metodo"),
                    ruta = o.getString("ruta"),
                    cuerpo = o.getString("cuerpo"),
                    descripcion = o.getString("descripcion"),
                    vista = o.getString("vista"),
                    extra = if (o.isNull("extra")) null else o.optString("extra"),
                    creado = o.getLong("creado"),
                    usuario = o.getString("usuario"),
                    rechazo = if (o.isNull("rechazo")) null else o.optString("rechazo"),
                )
            }
        } catch (_: Exception) {
            emptyList() // archivo dañado: mejor empezar de cero que no abrir la app
        }
    }

    private fun aJson(l: List<Envio>): String {
        val js = JSONArray()
        for (e in l) {
            js.put(
                JSONObject()
                    .put("id", e.id).put("metodo", e.metodo).put("ruta", e.ruta).put("cuerpo", e.cuerpo)
                    .put("descripcion", e.descripcion).put("vista", e.vista).put("extra", e.extra ?: JSONObject.NULL)
                    .put("creado", e.creado).put("usuario", e.usuario).put("rechazo", e.rechazo ?: JSONObject.NULL),
            )
        }
        return js.toString()
    }
}

/** Lo último que se vio de cada pantalla, para mostrarlo sin señal. */
data class Guardado(val json: String, val cuando: Long)

interface Guardados {
    fun guardar(clave: String, json: String, cuando: Long)
    fun leer(clave: String): Guardado?
    fun borrarTodo()
}

class GuardadosEnMemoria : Guardados {
    private val mapa = mutableMapOf<String, Guardado>()
    override fun guardar(clave: String, json: String, cuando: Long) {
        mapa[clave] = Guardado(json, cuando)
    }
    override fun leer(clave: String) = mapa[clave]
    override fun borrarTodo() = mapa.clear()
}
