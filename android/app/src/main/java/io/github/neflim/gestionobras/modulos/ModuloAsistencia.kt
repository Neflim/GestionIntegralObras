package io.github.neflim.gestionobras.modulos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import io.github.neflim.gestionobras.nucleo.AsistenciaDia
import io.github.neflim.gestionobras.nucleo.RegistroAsistencia
import io.github.neflim.gestionobras.nucleo.Trabajador
import io.github.neflim.gestionobras.nucleo.coincide
import io.github.neflim.gestionobras.nucleo.leerAsistenciaDia
import io.github.neflim.gestionobras.nucleo.superponerAsistencia
import io.github.neflim.gestionobras.red.Cambio
import org.json.JSONObject

/** Asistencia de un día: entradas, presentes de todos y salidas. Corregir o borrar queda en la web. */
class ModuloAsistencia(private val t: Tareas) {
    var fecha by mutableStateOf(t.hoy())
        private set

    private var base: AsistenciaDia? = null

    /** Lo que se ve: lo último de la web con las cargas sin enviar encima. */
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

    private val vista get() = "asistencia:$fecha"

    /** La hora que se propone: la del celular si es hoy; otro día, hay que escribirla. */
    private fun horaPropuesta() = if (esHoy) t.ahora().enTexto() else ""

    fun refrescar() {
        dia = base?.let { superponerAsistencia(it, t.pendientesDe(vista)) }
    }

    fun cargar() = t.leer(vista, "/api/asistencia?fecha=$fecha", ::leerAsistenciaDia) {
        base = it
        refrescar()
    }

    fun reiniciar() {
        fecha = t.hoy()
        base = null
        dia = null
        busqueda = ""
        cerrarDialogo()
    }

    private fun despues(enviado: Boolean) = if (enviado) cargar() else refrescar()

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
        val texto = estadoElegido + (horaElegida?.let { " ($it)" } ?: "")
        t.cambiar(Cambio("POST", "/api/asistencia/entradas", pedido, "Asistencia: $texto · ${trabajador.nombre}", vista)) {
            paraEntrada = null
            despues(it)
        }
    }

    fun presentesTodos() {
        val faltan = dia?.sinCargar?.size ?: 0
        if (faltan == 0) return
        if (!esHoy) {
            t.mostrarError("«Presentes a todos» es solo para hoy. Para otro día cargá a cada uno con su hora.")
            return
        }
        val horaAhora = t.ahora().enTexto()
        t.confirmar(
            Confirmacion("Presentes a todos", "Los $faltan trabajador(es) sin cargar van a quedar presentes a las $horaAhora.", "Marcar presentes") {
                t.cambiar(
                    Cambio(
                        "POST", "/api/asistencia/presentes", JSONObject().put("fecha", fecha.toString()).put("hora", horaAhora),
                        "Asistencia: presentes a todos ($faltan) a las $horaAhora", vista,
                    ),
                ) {
                    despues(it)
                    t.avisar("$faltan trabajador(es) marcados como presentes.")
                }
            },
        )
    }

    fun abrirSalida(registro: RegistroAsistencia) {
        // Una entrada cargada sin señal todavía no existe en la web: la salida se puede marcar cuando llegue
        if (!registro.salidaPosible) return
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
        t.cambiar(Cambio("POST", "/api/asistencia/${registro.id}/salida", pedido, "Salida ($horaLimpia) · ${registro.trabajador.nombre}", vista)) {
            paraSalida = null
            despues(it)
        }
    }

    fun cerrarDialogo() {
        paraEntrada = null
        paraSalida = null
    }
}
