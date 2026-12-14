package io.github.neflim.gestionobras.modulos

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import io.github.neflim.gestionobras.nucleo.EntregaHerramienta
import io.github.neflim.gestionobras.nucleo.Herramienta
import io.github.neflim.gestionobras.nucleo.Obra
import io.github.neflim.gestionobras.nucleo.OpcionesPanol
import io.github.neflim.gestionobras.nucleo.PanolLista
import io.github.neflim.gestionobras.nucleo.Trabajador
import io.github.neflim.gestionobras.nucleo.coincide
import io.github.neflim.gestionobras.nucleo.leerOpcionesPanol
import io.github.neflim.gestionobras.nucleo.leerPanolLista
import io.github.neflim.gestionobras.red.Api
import org.json.JSONObject

/** Qué se está eligiendo en la lista con buscador de la entrega nueva. */
enum class Eleccion(val titulo: String) { Herramienta("Elegí la herramienta"), Trabajador("¿Quién la recibe?"), Obra("¿Para qué obra?") }

/** Entregas y devoluciones de herramientas. Las altas y reparaciones quedan en la web. */
class ModuloPanol(private val t: Tareas, private val alTerminarEntrega: () -> Unit) {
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

    private fun leerLista(api: Api) =
        leerPanolLista(api.conSesion("GET", "/api/panol/entregas" + if (verTodas) "?estado=Todas" else "", null))

    fun cargar() = t.pedir(::leerLista) { lista = it }

    fun reiniciar() {
        lista = null
        opciones = null
        verTodas = false
        busqueda = ""
        paraDevolver = null
        eligiendo = null
    }

    fun cambiarVista(todas: Boolean) {
        if (todas == verTodas) return
        verTodas = todas
        cargar()
    }

    // ---------- Devolución ----------

    fun abrirDevolucion(entrega: EntregaHerramienta) {
        if (entrega.pendiente <= 0) return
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
        val pedido = JSONObject().put("cantidad", cantidad).put("estado", estadoDevolucion)
            .put("observaciones", nota.trim().takeIf { it.isNotEmpty() } ?: JSONObject.NULL)
        t.pedir({ api ->
            api.conSesion("POST", "/api/panol/entregas/${entrega.id}/devolucion", pedido)
            leerLista(api)
        }) {
            paraDevolver = null
            lista = it
            t.avisar("Devolución registrada: ${entrega.herramientaNombre}.")
        }
    }

    // ---------- Entrega nueva ----------

    /** Prepara el formulario y trae herramientas disponibles, trabajadores y obras. */
    fun empezarEntrega(listo: () -> Unit) {
        herramienta = null
        trabajador = null
        obra = null
        cantidad = 1
        estadoInicial = "Buen estado"
        nota = ""
        eligiendo = null
        t.pedir({ api -> leerOpcionesPanol(api.conSesion("GET", "/api/panol/opciones", null)) }) {
            opciones = it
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
        val pedido = JSONObject()
            .put("herramientaId", h.id)
            .put("trabajadorId", quien.id)
            .put("obraId", obra?.id ?: JSONObject.NULL)
            .put("cantidad", cantidad)
            .put("estadoInicial", estadoInicial.trim().take(40))
            .put("observaciones", nota.trim().takeIf { it.isNotEmpty() } ?: JSONObject.NULL)
        t.pedir({ api ->
            api.conSesion("POST", "/api/panol/entregas", pedido)
            leerLista(api)
        }) {
            lista = it
            alTerminarEntrega()
            t.avisar("Entregado: $cantidad × ${h.nombre} a ${quien.nombre}.")
        }
    }
}
