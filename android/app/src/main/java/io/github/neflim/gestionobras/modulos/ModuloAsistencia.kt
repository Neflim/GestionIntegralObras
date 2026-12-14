package io.github.neflim.gestionobras.modulos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import io.github.neflim.gestionobras.nucleo.AsistenciaDia
import io.github.neflim.gestionobras.nucleo.RegistroAsistencia
import io.github.neflim.gestionobras.nucleo.Trabajador
import io.github.neflim.gestionobras.nucleo.coincide
import io.github.neflim.gestionobras.nucleo.leerAsistenciaDia
import io.github.neflim.gestionobras.red.Api
import org.json.JSONObject

/** Asistencia de un día: entradas, presentes de todos y salidas. Corregir o borrar queda en la web. */
class ModuloAsistencia(private val t: Tareas) {
    var fecha by mutableStateOf(t.hoy())
        private set
    var dia by mutableStateOf<AsistenciaDia?>(null)
        private set
    var busqueda by mutableStateOf("")

    // Diálogo de entrada (un trabajador sin cargar)
    var paraEntrada by mutableStateOf<Trabajador?>(null)
        private set
    var estado by mutableStateOf("Presente")
    var hora by mutableStateOf("")
    var nota by mutableStateOf("")

    // Diálogo de salida (un registro sin salida)
    var paraSalida by mutableStateOf<RegistroAsistencia?>(null)
        private set

    val esHoy get() = fecha == t.hoy()

    val sinCargar: List<Trabajador>
        get() = dia?.sinCargar.orEmpty().filter { coincide(busqueda, it.nombre, it.legajo, it.sector) }

    val registros: List<RegistroAsistencia>
        get() = dia?.registros.orEmpty().filter { coincide(busqueda, it.trabajador.nombre, it.trabajador.legajo, it.trabajador.sector) }

    /** La hora que se propone: la del celular si es hoy; otro día, hay que escribirla. */
    private fun horaPropuesta() = if (esHoy) t.ahora().enTexto() else ""

    private fun leerDia(api: Api) = leerAsistenciaDia(api.conSesion("GET", "/api/asistencia?fecha=$fecha", null))

    fun cargar() = t.pedir(::leerDia) { dia = it }

    fun reiniciar() {
        fecha = t.hoy()
        dia = null
        busqueda = ""
        cerrarDialogo()
    }

    /** No se puede cargar asistencia de días que todavía no pasaron. */
    fun moverDia(dias: Long) {
        val nueva = fecha.plusDays(dias)
        if (nueva.isAfter(t.hoy())) return
        fecha = nueva
        cargar()
    }

    fun irAHoy() {
        if (esHoy) return
        fecha = t.hoy()
        cargar()
    }

    /** El botón rápido: presente a la hora del celular (solo hoy; otro día abre el diálogo para poner la hora). */
    fun presente(trabajador: Trabajador) {
        if (!esHoy) {
            abrirEntrada(trabajador)
            return
        }
        enviarEntrada(trabajador, "Presente", t.ahora().enTexto(), null)
    }

    fun abrirEntrada(trabajador: Trabajador) {
        paraEntrada = trabajador
        estado = "Presente"
        hora = horaPropuesta()
        nota = ""
    }

    fun guardarEntrada() {
        val trabajador = paraEntrada ?: return
        val trabaja = estado == "Presente" || estado == "Tardanza"
        val horaLimpia = if (trabaja) {
            horaValida(hora) ?: run {
                t.mostrarError("Escribí la hora de entrada (por ejemplo 08:00).")
                return
            }
        } else {
            null // ausente o justificado: sin hora
        }
        enviarEntrada(trabajador, estado, horaLimpia, nota.trim().takeIf { it.isNotEmpty() })
    }

    private fun enviarEntrada(trabajador: Trabajador, estadoElegido: String, horaElegida: String?, notaElegida: String?) {
        val pedido = JSONObject()
            .put("trabajadorId", trabajador.id)
            .put("fecha", fecha.toString())
            .put("estado", estadoElegido)
            .put("hora", horaElegida ?: JSONObject.NULL)
            .put("observaciones", notaElegida ?: JSONObject.NULL)
        t.pedir({ api ->
            api.conSesion("POST", "/api/asistencia/entradas", pedido)
            leerDia(api)
        }) {
            paraEntrada = null
            dia = it
        }
    }

    fun presentesTodos() {
        val faltan = dia?.sinCargar?.size ?: 0
        if (faltan == 0) return
        if (!esHoy) {
            t.mostrarError("«Presentes a todos» es solo para hoy. Para otro día cargá a cada uno con su hora.")
            return
        }
        t.confirmar(
            Confirmacion(
                "Presentes a todos",
                "Los $faltan trabajador(es) sin cargar van a quedar presentes a las ${t.ahora().enTexto()}.",
                "Marcar presentes",
            ) {
                val horaAhora = t.ahora().enTexto()
                t.pedir({ api ->
                    val r = api.conSesion("POST", "/api/asistencia/presentes", JSONObject().put("fecha", fecha.toString()).put("hora", horaAhora))
                    r.optString("mensaje") to leerDia(api)
                }) { (mensaje, nuevo) ->
                    dia = nuevo
                    t.avisar(mensaje)
                }
            },
        )
    }

    fun abrirSalida(registro: RegistroAsistencia) {
        paraSalida = registro
        hora = horaPropuesta()
        nota = ""
    }

    fun guardarSalida() {
        val registro = paraSalida ?: return
        val horaLimpia = horaValida(hora) ?: run {
            t.mostrarError("Escribí la hora de salida (por ejemplo 17:00).")
            return
        }
        val pedido = JSONObject().put("hora", horaLimpia).put("observaciones", nota.trim().takeIf { it.isNotEmpty() } ?: JSONObject.NULL)
        t.pedir({ api ->
            api.conSesion("POST", "/api/asistencia/${registro.id}/salida", pedido)
            leerDia(api)
        }) {
            paraSalida = null
            dia = it
        }
    }

    fun cerrarDialogo() {
        paraEntrada = null
        paraSalida = null
    }
}
