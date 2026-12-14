package io.github.neflim.gestionobras.modulos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import io.github.neflim.gestionobras.nucleo.EntregaVianda
import io.github.neflim.gestionobras.nucleo.Etiquetas
import io.github.neflim.gestionobras.nucleo.ViandasDia
import io.github.neflim.gestionobras.nucleo.coincide
import io.github.neflim.gestionobras.nucleo.leerViandasDia
import io.github.neflim.gestionobras.nucleo.superponerViandas
import io.github.neflim.gestionobras.red.Cambio
import org.json.JSONObject
import java.net.URLEncoder

/** Control de viandas de un día y turno. Las mismas reglas que la pantalla de la web. */
class ModuloViandas(private val t: Tareas) {
    var fecha by mutableStateOf(t.hoy())
        private set
    var turno by mutableStateOf("Almuerzo")
        private set

    /** Lo último que mandó la web (o lo guardado, sin señal). */
    private var base: ViandasDia? = null

    /** Lo que se ve: [base] con los cambios sin enviar encima. */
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

    /** La clave de esta pantalla, para lo guardado y lo sin enviar. */
    private val vista get() = "viandas:$fecha:$turno"

    private val ruta get() = "/api/viandas?fecha=$fecha&turno=${URLEncoder.encode(turno, "UTF-8")}"

    private fun mostrar(nuevo: ViandasDia) {
        base = nuevo
        // La web corrige el turno si no se usa en esta obra (por defecto solo Almuerzo)
        turno = nuevo.turno
        refrescar()
        recibidas = dia?.jornada?.recibidas?.toString() ?: ""
    }

    /** Vuelve a poner encima los cambios sin enviar (se llama cuando cambia la lista de pendientes). */
    fun refrescar() {
        dia = base?.let { superponerViandas(it, t.pendientesDe(vista)) }
    }

    fun cargar() = t.leer(vista, ruta, ::leerViandasDia, ::mostrar)

    /** Al salir: nada del usuario anterior queda a la vista. */
    fun reiniciar() {
        fecha = t.hoy()
        turno = "Almuerzo"
        base = null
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

    /** Iniciar necesita señal: la lista de trabajadores la arma la web. */
    fun iniciar() = t.pedir({ api ->
        leerViandasDia(api.conSesion("POST", "/api/viandas/iniciar", JSONObject().put("fecha", fecha.toString()).put("turno", turno)))
    }) {
        mostrar(it)
        t.avisar("Control de $turno iniciado: ${it.entregas.size} trabajador(es).")
        cargar() // así queda guardado para usarlo sin señal
    }

    fun abrir(entrega: EntregaVianda) {
        elegida = entrega
        nota = entrega.observaciones ?: ""
    }

    fun cerrarDialogo() {
        elegida = null
    }

    /** Después de un cambio: si llegó a la web, se vuelve a leer; si quedó guardado, se muestra encima. */
    private fun despues(enviado: Boolean) = if (enviado) cargar() else refrescar()

    /** El botón rápido de cada fila: entregada, sin tocar la nota que tenía. */
    fun entregar(entrega: EntregaVianda) = marcar(entrega, "Entregada", entrega.observaciones)

    fun marcar(entrega: EntregaVianda, estado: String, textoNota: String?) {
        val limpia = textoNota?.trim()?.takeIf { it.isNotEmpty() }
        if (estado == "Incidencia" && limpia == null) {
            t.mostrarError("Para reportar un problema, escribí en la nota qué pasó.")
            return
        }
        val cuerpo = JSONObject()
            .put("estado", estado)
            .put("observaciones", limpia ?: JSONObject.NULL)
            // La hora en que se marcó acá: si se manda más tarde, la web guarda esta
            .put("hora", t.ahora().enTexto())
        t.cambiar(
            Cambio("POST", "/api/viandas/entregas/${entrega.id}", cuerpo, "Vianda: ${Etiquetas.vianda(estado)} · ${entrega.trabajador.nombre}", vista),
        ) {
            elegida = null
            despues(it)
        }
    }

    fun guardarRecibidas() {
        val jornada = dia?.jornada ?: return
        val cantidad = recibidas.trim().toIntOrNull()
        if (cantidad == null || cantidad !in 0..10000) {
            t.mostrarError("La cantidad de viandas recibidas tiene que ser un número entre 0 y 10000.")
            return
        }
        t.cambiar(
            Cambio("POST", "/api/viandas/jornadas/${jornada.id}/recibidas", JSONObject().put("recibidas", cantidad), "Viandas recibidas: $cantidad", vista),
        ) {
            despues(it)
            t.avisar("Viandas recibidas: $cantidad.")
        }
    }

    fun marcarPendientes() {
        val d = dia ?: return
        val jornada = d.jornada ?: return
        val cuantas = d.totales.pendientes
        t.confirmar(
            Confirmacion("Marcar pendientes", "Las $cuantas vianda(s) pendientes van a quedar como entregadas.", "Marcar entregadas") {
                t.cambiar(
                    Cambio(
                        "POST", "/api/viandas/jornadas/${jornada.id}/marcar-pendientes",
                        JSONObject().put("hora", t.ahora().enTexto()), "Pendientes marcadas como entregadas ($cuantas)", vista,
                    ),
                ) {
                    despues(it)
                    t.avisar("$cuantas vianda(s) marcadas como entregadas.")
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
                t.cambiar(Cambio("POST", "/api/viandas/jornadas/${jornada.id}/cerrar", JSONObject(), "Cerrar el día de viandas ($fecha)", vista)) {
                    despues(it)
                    t.avisar("Día cerrado.")
                }
            },
        )
    }
}
