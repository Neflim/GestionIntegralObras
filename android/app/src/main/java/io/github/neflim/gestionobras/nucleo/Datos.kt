package io.github.neflim.gestionobras.nucleo

import org.json.JSONArray
import org.json.JSONObject
import java.text.Normalizer

// Lo que devuelve la API para viandas, asistencia y pañol (ver ViewModels/Api/ApiDtos.cs en la web).
// Fechas como "yyyy-MM-dd" y horas como "HH:mm", en texto.

/** A los trabajadores la web los manda solo con esto: nunca DNI ni CUIL. */
data class Trabajador(val id: Int, val nombre: String, val legajo: String, val sector: String)

// ---------- Viandas ----------

data class Jornada(
    val id: Int,
    val recibidas: Int,
    val entregadas: Int,
    val sobrantes: Int,
    val faltantes: Int,
    val cerrada: Boolean,
    val observaciones: String?,
    /** Hay cambios del día (recibidas, cierre) anotados sin señal, que todavía no llegaron a la web. */
    val sinEnviar: Boolean = false,
)

data class EntregaVianda(
    val id: Int,
    val trabajador: Trabajador,
    val estado: String,
    val hora: String?,
    val observaciones: String?,
    /** Cambiada sin señal: todavía no llegó a la web. */
    val sinEnviar: Boolean = false,
)

data class TotalesViandas(val pendientes: Int, val entregadas: Int, val noCorresponde: Int, val incidencias: Int)

data class ViandasDia(
    val fecha: String,
    val turno: String,
    val turnos: List<String>,
    val puedeEditar: Boolean,
    val jornada: Jornada?,
    val entregas: List<EntregaVianda>,
    val totales: TotalesViandas,
) {
    /** Se puede cambiar algo: el usuario puede editar, el control empezó y el día no está cerrado. */
    val editable get() = puedeEditar && jornada != null && !jornada.cerrada
}

// ---------- Asistencia ----------

data class RegistroAsistencia(
    val id: Int,
    val trabajador: Trabajador,
    val estado: String,
    val entrada: String?,
    val salida: String?,
    val observaciones: String?,
    /** Cargado sin señal: todavía no llegó a la web. Si además [id] es negativo, la web todavía no lo conoce. */
    val sinEnviar: Boolean = false,
) {
    /** La web solo deja marcar la salida de quien trabajó, y una sola vez. */
    val faltaSalida get() = (estado == "Presente" || estado == "Tardanza") && salida == null

    /** Para marcar la salida hace falta que la web ya tenga la entrada (si no, no hay a qué registro mandarla). */
    val salidaPosible get() = faltaSalida && id > 0
}

data class AsistenciaDia(
    val fecha: String,
    val puedeEditar: Boolean,
    val estados: List<String>,
    val registros: List<RegistroAsistencia>,
    val sinCargar: List<Trabajador>,
)

// ---------- Pañol ----------

data class EntregaHerramienta(
    val id: Int,
    val herramientaCodigo: String,
    val herramientaNombre: String,
    val trabajador: Trabajador,
    val obra: String?,
    val cantidad: Int,
    val devuelta: Int,
    val pendiente: Int,
    val fechaHora: String,
    val estadoInicial: String,
    val estado: String,
    val observaciones: String?,
    /** Cargada o devuelta sin señal: todavía no llegó a la web. Si además [id] es negativo, es una entrega nueva. */
    val sinEnviar: Boolean = false,
)

data class PanolLista(val puedeEditar: Boolean, val entregas: List<EntregaHerramienta>)

data class Herramienta(val id: Int, val codigo: String, val nombre: String, val categoria: String, val disponible: Int)

data class Obra(val id: Int, val codigo: String, val nombre: String)

data class OpcionesPanol(val herramientas: List<Herramienta>, val trabajadores: List<Trabajador>, val obras: List<Obra>)

// ---------- Lectura del JSON ----------

/** `optString` de org.json devuelve el texto "null" para los null de JSON: esto devuelve null de verdad. */
private fun JSONObject.texto(clave: String): String? =
    if (isNull(clave)) null else optString(clave).takeIf { it.isNotEmpty() }

private fun <T> JSONArray?.lista(leer: (JSONObject) -> T): List<T> =
    if (this == null) emptyList() else List(length()) { leer(getJSONObject(it)) }

private fun JSONArray?.textos(): List<String> = if (this == null) emptyList() else List(length()) { getString(it) }

fun leerTrabajador(js: JSONObject) =
    Trabajador(js.getInt("id"), js.optString("nombre"), js.texto("legajo") ?: "", js.texto("sector") ?: "")

fun leerViandasDia(js: JSONObject): ViandasDia {
    val j = js.optJSONObject("jornada")
    val t = js.getJSONObject("totales")
    return ViandasDia(
        fecha = js.getString("fecha"),
        turno = js.getString("turno"),
        turnos = js.optJSONArray("turnos").textos(),
        puedeEditar = js.optBoolean("puedeEditar"),
        jornada = j?.let {
            Jornada(
                it.getInt("id"), it.optInt("recibidas"), it.optInt("entregadas"), it.optInt("sobrantes"),
                it.optInt("faltantes"), it.optBoolean("cerrada"), it.texto("observaciones"),
            )
        },
        entregas = js.optJSONArray("entregas").lista {
            EntregaVianda(it.getInt("id"), leerTrabajador(it.getJSONObject("trabajador")), it.getString("estado"), it.texto("hora"), it.texto("observaciones"))
        },
        totales = TotalesViandas(t.optInt("pendientes"), t.optInt("entregadas"), t.optInt("noCorresponde"), t.optInt("incidencias")),
    )
}

fun leerAsistenciaDia(js: JSONObject) = AsistenciaDia(
    fecha = js.getString("fecha"),
    puedeEditar = js.optBoolean("puedeEditar"),
    estados = js.optJSONArray("estados").textos(),
    registros = js.optJSONArray("registros").lista {
        RegistroAsistencia(
            it.getInt("id"), leerTrabajador(it.getJSONObject("trabajador")), it.getString("estado"),
            it.texto("entrada"), it.texto("salida"), it.texto("observaciones"),
        )
    },
    sinCargar = js.optJSONArray("sinCargar").lista(::leerTrabajador),
)

fun leerEntregaHerramienta(js: JSONObject) = EntregaHerramienta(
    id = js.getInt("id"),
    herramientaCodigo = js.optString("herramientaCodigo"),
    herramientaNombre = js.optString("herramientaNombre"),
    trabajador = leerTrabajador(js.getJSONObject("trabajador")),
    obra = js.texto("obra"),
    cantidad = js.optInt("cantidad"),
    devuelta = js.optInt("devuelta"),
    pendiente = js.optInt("pendiente"),
    fechaHora = js.optString("fechaHora"),
    estadoInicial = js.optString("estadoInicial"),
    estado = js.optString("estado"),
    observaciones = js.texto("observaciones"),
)

fun leerPanolLista(js: JSONObject) =
    PanolLista(js.optBoolean("puedeEditar"), js.optJSONArray("entregas").lista(::leerEntregaHerramienta))

fun leerOpcionesPanol(js: JSONObject) = OpcionesPanol(
    herramientas = js.optJSONArray("herramientas").lista {
        Herramienta(it.getInt("id"), it.optString("codigo"), it.optString("nombre"), it.optString("categoria"), it.optInt("disponible"))
    },
    trabajadores = js.optJSONArray("trabajadores").lista(::leerTrabajador),
    obras = js.optJSONArray("obras").lista { Obra(it.getInt("id"), it.optString("codigo"), it.optString("nombre")) },
)

// ---------- Nombres para mostrar (los mismos que usa la web) ----------

object Etiquetas {
    val EstadosVianda = listOf("Entregada", "Pendiente", "NoCorresponde", "Incidencia")
    val EstadosDevolucion = listOf("BuenEstado", "Danada", "Perdida")

    fun vianda(estado: String) = when (estado) {
        "Entregada" -> "Entregada"
        "Pendiente" -> "Pendiente"
        "NoCorresponde" -> "No le corresponde"
        "Incidencia" -> "Problema"
        else -> estado
    }

    fun devolucion(estado: String) = when (estado) {
        "BuenEstado" -> "Buen estado"
        "Danada" -> "Dañada"
        "Perdida" -> "Perdida"
        else -> estado
    }

    fun detalleDevolucion(estado: String) = when (estado) {
        "BuenEstado" -> "Vuelve al stock del pañol."
        "Danada" -> "Queda fuera de uso hasta repararla."
        "Perdida" -> "Se descuenta del total."
        else -> ""
    }

    fun entregaHerramienta(estado: String) = when (estado) {
        "DevueltaTotal" -> "Devuelta"
        "DevueltaParcial" -> "Devuelta en parte"
        "Danada" -> "Con daños"
        "Perdida" -> "Con pérdidas"
        else -> "Pendiente"
    }
}

// ---------- Búsqueda ----------

/** Minúsculas y sin acentos, para buscar «nunez» y encontrar «Núñez». */
fun sinAcentos(texto: String): String =
    Normalizer.normalize(texto.lowercase(), Normalizer.Form.NFD).replace(Regex("\\p{M}+"), "")

/** Si todas las palabras buscadas aparecen en alguno de los campos. Búsqueda vacía: todo coincide. */
fun coincide(busqueda: String, vararg campos: String): Boolean {
    val palabras = sinAcentos(busqueda).split(' ').filter { it.isNotBlank() }
    if (palabras.isEmpty()) return true
    val donde = sinAcentos(campos.joinToString(" "))
    return palabras.all { donde.contains(it) }
}
