package io.github.neflim.gestionobras.modulos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import io.github.neflim.gestionobras.nucleo.EntregaHerramienta
import io.github.neflim.gestionobras.nucleo.Etiquetas
import io.github.neflim.gestionobras.nucleo.Herramienta
import io.github.neflim.gestionobras.nucleo.Obra
import io.github.neflim.gestionobras.nucleo.OpcionesPanol
import io.github.neflim.gestionobras.nucleo.PanolLista
import io.github.neflim.gestionobras.nucleo.Trabajador
import io.github.neflim.gestionobras.nucleo.coincide
import io.github.neflim.gestionobras.nucleo.leerOpcionesPanol
import io.github.neflim.gestionobras.nucleo.leerPanolLista
import io.github.neflim.gestionobras.nucleo.superponerOpciones
import io.github.neflim.gestionobras.nucleo.superponerPanol
import io.github.neflim.gestionobras.red.Cambio
import org.json.JSONObject

/** Qué se está eligiendo en la lista con buscador de la entrega nueva. */
enum class Eleccion(val titulo: String) { Herramienta("Elegí la herramienta"), Trabajador("¿Quién la recibe?"), Obra("¿Para qué obra?") }

/** Entregas y devoluciones de herramientas. Las altas y reparaciones quedan en la web. */
class ModuloPanol(private val t: Tareas, private val alTerminarEntrega: () -> Unit) {
    companion object {
        /** Todo el pañol es una sola pantalla para lo sin enviar. */
        const val VISTA = "panol"
    }

    private var base: PanolLista? = null

    /** Lo que se ve: lo último de la web con las entregas y devoluciones sin enviar encima. */
    var lista by mutableStateOf<PanolLista?>(null)
        private set

    /** false: solo las que tienen algo sin devolver. true: todas. */
    var verTodas by mutableStateOf(false)
        private set
    var busqueda by mutableStateOf("")

    // Devolución
    var paraDevolver by mutableStateOf<EntregaHerramienta?>(null)
        private set
    var cantidad by mutableIntStateOf(1)
    var estadoDevolucion by mutableStateOf("BuenEstado")
    var nota by mutableStateOf("")

    // Entrega nueva
    private var opcionesBase: OpcionesPanol? = null
    var opciones by mutableStateOf<OpcionesPanol?>(null)
        private set
    var herramienta by mutableStateOf<Herramienta?>(null)
        private set
    var trabajador by mutableStateOf<Trabajador?>(null)
        private set
    var obra by mutableStateOf<Obra?>(null)
        private set
    var estadoInicial by mutableStateOf("Buen estado")
    var eligiendo by mutableStateOf<Eleccion?>(null)
        private set
    var busquedaEleccion by mutableStateOf("")

    val visibles: List<EntregaHerramienta>
        get() = lista?.entregas.orEmpty().filter {
            coincide(busqueda, it.herramientaCodigo, it.herramientaNombre, it.trabajador.nombre, it.obra ?: "")
        }

    fun refrescar() {
        val pendientes = t.pendientesDe(VISTA)
        lista = base?.let { superponerPanol(it, pendientes) }
        opciones = opcionesBase?.let { superponerOpciones(it, pendientes) }
    }

    fun cargar() = t.leer(
        "panol:" + if (verTodas) "todas" else "pendientes",
        "/api/panol/entregas" + if (verTodas) "?estado=Todas" else "",
        ::leerPanolLista,
    ) {
        base = it
        refrescar()
    }

    fun reiniciar() {
        base = null
        lista = null
        opcionesBase = null
        opciones = null
        verTodas = false
        busqueda = ""
        paraDevolver = null
        eligiendo = null
    }

    private fun despues(enviado: Boolean) = if (enviado) cargar() else refrescar()

    fun cambiarVista(todas: Boolean) {
        if (todas == verTodas) return
        verTodas = todas
        cargar()
    }

    // ---------- Devolución ----------

    fun abrirDevolucion(entrega: EntregaHerramienta) {
        // Una entrega cargada sin señal todavía no existe en la web: se puede devolver cuando llegue
        if (entrega.pendiente <= 0 || entrega.id <= 0) return
        paraDevolver = entrega
        cantidad = entrega.pendiente
        estadoDevolucion = "BuenEstado"
        nota = ""
    }

    fun cerrarDialogo() {
        paraDevolver = null
    }

    fun cambiarCantidad(delta: Int, maximo: Int) {
        cantidad = (cantidad + delta).coerceIn(1, maxOf(1, maximo))
    }

    fun guardarDevolucion() {
        val entrega = paraDevolver ?: return
        if (cantidad !in 1..entrega.pendiente) {
            t.mostrarError("La cantidad tiene que estar entre 1 y ${entrega.pendiente}.")
            return
        }
        val cuantas = cantidad
        val pedido = JSONObject().put("cantidad", cuantas).put("estado", estadoDevolucion)
            .put("observaciones", nota.trim().takeIf { it.isNotEmpty() } ?: JSONObject.NULL)
            .put("fechaHora", momento())
        val texto = "Devolución: $cuantas × ${entrega.herramientaNombre} (${Etiquetas.devolucion(estadoDevolucion).lowercase()}) · ${entrega.trabajador.nombre}"
        t.cambiar(Cambio("POST", "/api/panol/entregas/${entrega.id}/devolucion", pedido, texto, VISTA)) {
            paraDevolver = null
            despues(it)
            t.avisar("Devolución registrada: ${entrega.herramientaNombre}.")
        }
    }

    // ---------- Entrega nueva ----------

    /** Prepara el formulario con las herramientas disponibles, trabajadores y obras (sin señal, las últimas guardadas). */
    fun empezarEntrega(listo: () -> Unit) {
        herramienta = null
        trabajador = null
        obra = null
        cantidad = 1
        estadoInicial = "Buen estado"
        nota = ""
        eligiendo = null
        t.leer("panol:opciones", "/api/panol/opciones", ::leerOpcionesPanol) {
            opcionesBase = it
            refrescar()
            listo()
        }
    }

    fun elegir(que: Eleccion?) {
        eligiendo = que
        busquedaEleccion = ""
    }

    fun elegirHerramienta(h: Herramienta) {
        herramienta = h
        cantidad = cantidad.coerceIn(1, maxOf(1, h.disponible))
        eligiendo = null
    }

    fun elegirTrabajador(x: Trabajador) {
        trabajador = x
        eligiendo = null
    }

    fun elegirObra(o: Obra?) {
        obra = o
        eligiendo = null
    }

    val herramientasVisibles get() = opciones?.herramientas.orEmpty().filter { coincide(busquedaEleccion, it.codigo, it.nombre, it.categoria) }
    val trabajadoresVisibles get() = opciones?.trabajadores.orEmpty().filter { coincide(busquedaEleccion, it.nombre, it.legajo, it.sector) }
    val obrasVisibles get() = opciones?.obras.orEmpty().filter { coincide(busquedaEleccion, it.codigo, it.nombre) }

    fun registrarEntrega() {
        val h = herramienta ?: return t.mostrarError("Elegí la herramienta.")
        val quien = trabajador ?: return t.mostrarError("Elegí quién la recibe.")
        if (cantidad !in 1..h.disponible) return t.mostrarError("Hay ${h.disponible} disponible(s) de esa herramienta.")
        if (estadoInicial.isBlank()) return t.mostrarError("Escribí en qué estado se entrega.")
        val cuantas = cantidad
        val pedido = JSONObject()
            .put("herramientaId", h.id)
            .put("trabajadorId", quien.id)
            .put("obraId", obra?.id ?: JSONObject.NULL)
            .put("cantidad", cuantas)
            .put("estadoInicial", estadoInicial.trim().take(40))
            .put("observaciones", nota.trim().takeIf { it.isNotEmpty() } ?: JSONObject.NULL)
            .put("fechaHora", momento())
        // Para mostrarla en la lista mientras no se envía
        val extra = JSONObject()
            .put("herramientaCodigo", h.codigo)
            .put("herramientaNombre", h.nombre)
            .put("trabajadorNombre", quien.nombre)
            .put("obra", obra?.nombre ?: JSONObject.NULL)
        t.cambiar(Cambio("POST", "/api/panol/entregas", pedido, "Entrega: $cuantas × ${h.nombre} a ${quien.nombre}", VISTA, extra)) {
            despues(it)
            alTerminarEntrega()
            t.avisar("Entregado: $cuantas × ${h.nombre} a ${quien.nombre}.")
        }
    }

    /** Cuándo se cargó, para que quede esa hora aunque se envíe más tarde por falta de señal. */
    private fun momento() = "${t.hoy()} ${t.ahora().enTexto()}"
}
