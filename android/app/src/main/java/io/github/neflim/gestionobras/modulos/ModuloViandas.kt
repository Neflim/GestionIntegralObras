package io.github.neflim.gestionobras.modulos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import io.github.neflim.gestionobras.nucleo.EntregaVianda
import io.github.neflim.gestionobras.nucleo.ViandasDia
import io.github.neflim.gestionobras.nucleo.coincide
import io.github.neflim.gestionobras.nucleo.leerViandasDia
import io.github.neflim.gestionobras.red.Api
import org.json.JSONObject
import java.net.URLEncoder

/** Control de viandas de un día y turno. Las mismas reglas que la pantalla de la web. */
class ModuloViandas(private val t: Tareas) {
    var fecha by mutableStateOf(t.hoy())
        private set
    var turno by mutableStateOf("Almuerzo")
        private set
    var dia by mutableStateOf<ViandasDia?>(null)
        private set

    var busqueda by mutableStateOf("")

    /** Ver solo un estado (por ejemplo, las pendientes). null = todas. */
    var filtro by mutableStateOf<String?>(null)

    /** La vianda que se está cambiando (diálogo abierto). */
    var elegida by mutableStateOf<EntregaVianda?>(null)
        private set
    var nota by mutableStateOf("")
    var recibidas by mutableStateOf("")

    val visibles: List<EntregaVianda>
        get() = dia?.entregas.orEmpty()
            .filter { filtro == null || it.estado == filtro }
            .filter { coincide(busqueda, it.trabajador.nombre, it.trabajador.legajo, it.trabajador.sector) }

    val esHoy get() = fecha == t.hoy()

    private fun leerDia(api: Api) = leerViandasDia(
        api.conSesion("GET", "/api/viandas?fecha=$fecha&turno=${URLEncoder.encode(turno, "UTF-8")}", null),
    )

    private fun mostrar(nuevo: ViandasDia) {
        dia = nuevo
        // La web corrige el turno si no se usa en esta obra (por defecto solo Almuerzo)
        turno = nuevo.turno
        recibidas = nuevo.jornada?.recibidas?.toString() ?: ""
    }

    fun cargar() = t.pedir(::leerDia, ::mostrar)

    /** Al salir: nada del usuario anterior queda a la vista. */
    fun reiniciar() {
        fecha = t.hoy()
        turno = "Almuerzo"
        dia = null
        busqueda = ""
        filtro = null
        elegida = null
    }

    /** Un día para atrás o para adelante. No se pasa de hoy: no se cargan viandas de días que no llegaron. */
    fun moverDia(dias: Long) {
        val nueva = fecha.plusDays(dias)
        if (nueva.isAfter(t.hoy())) return
        fecha = nueva
        filtro = null
        cargar()
    }

    fun irAHoy() {
        if (esHoy) return
        fecha = t.hoy()
        cargar()
    }

    fun elegirTurno(nuevo: String) {
        if (nuevo == turno) return
        turno = nuevo
        filtro = null
        cargar()
    }

    fun iniciar() = t.pedir({ api ->
        leerViandasDia(api.conSesion("POST", "/api/viandas/iniciar", JSONObject().put("fecha", fecha.toString()).put("turno", turno)))
    }) {
        mostrar(it)
        t.avisar("Control de $turno iniciado: ${it.entregas.size} trabajador(es).")
    }

    fun abrir(entrega: EntregaVianda) {
        elegida = entrega
        nota = entrega.observaciones ?: ""
    }

    fun cerrarDialogo() {
        elegida = null
    }

    /** El botón rápido de cada fila: entregada, sin tocar la nota que tenía. */
    fun entregar(entrega: EntregaVianda) = marcar(entrega, "Entregada", entrega.observaciones)

    fun marcar(entrega: EntregaVianda, estado: String, textoNota: String?) {
        val limpia = textoNota?.trim()?.takeIf { it.isNotEmpty() }
        if (estado == "Incidencia" && limpia == null) {
            t.mostrarError("Para reportar un problema, escribí en la nota qué pasó.")
            return
        }
        t.pedir({ api ->
            api.conSesion("POST", "/api/viandas/entregas/${entrega.id}", JSONObject().put("estado", estado).put("observaciones", limpia ?: JSONObject.NULL))
            leerDia(api)
        }) {
            elegida = null
            mostrar(it)
        }
    }

    fun guardarRecibidas() {
        val jornada = dia?.jornada ?: return
        val cantidad = recibidas.trim().toIntOrNull()
        if (cantidad == null || cantidad !in 0..10000) {
            t.mostrarError("La cantidad de viandas recibidas tiene que ser un número entre 0 y 10000.")
            return
        }
        t.pedir({ api ->
            api.conSesion("POST", "/api/viandas/jornadas/${jornada.id}/recibidas", JSONObject().put("recibidas", cantidad))
            leerDia(api)
        }) {
            mostrar(it)
            t.avisar("Viandas recibidas: $cantidad.")
        }
    }

    fun marcarPendientes() {
        val d = dia ?: return
        val jornada = d.jornada ?: return
        t.confirmar(
            Confirmacion(
                "Marcar pendientes",
                "Las ${d.totales.pendientes} vianda(s) pendientes van a quedar como entregadas.",
                "Marcar entregadas",
            ) {
                t.pedir({ api ->
                    val r = api.conSesion("POST", "/api/viandas/jornadas/${jornada.id}/marcar-pendientes", JSONObject())
                    r.optString("mensaje") to leerDia(api)
                }) { (mensaje, nuevo) ->
                    mostrar(nuevo)
                    t.avisar(mensaje)
                }
            },
        )
    }

    fun cerrarDia() {
        val jornada = dia?.jornada ?: return
        t.confirmar(
            Confirmacion(
                "Cerrar el día",
                "Después de cerrarlo no se puede cambiar nada desde el celular. Solo un administrador lo puede reabrir desde la web.",
                "Cerrar el día",
            ) {
                t.pedir({ api ->
                    api.conSesion("POST", "/api/viandas/jornadas/${jornada.id}/cerrar", JSONObject())
                    leerDia(api)
                }) {
                    mostrar(it)
                    t.avisar("Día cerrado.")
                }
            },
        )
    }
}
