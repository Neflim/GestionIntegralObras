package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.modulos.Eleccion
import io.github.neflim.gestionobras.nucleo.EntregaHerramienta
import io.github.neflim.gestionobras.nucleo.Etiquetas

fun tonoEntrega(estado: String) = when (estado) {
    "DevueltaTotal" -> Tono.Bien
    "Pendiente", "DevueltaParcial" -> Tono.Atencion
    else -> Tono.Mal
}

/** "2026-12-13 08:00" → "13/12 08:00". */
private fun fechaCorta(fechaHora: String): String {
    val partes = fechaHora.split(' ', '-')
    return if (partes.size >= 4) "${partes[2]}/${partes[1]} ${partes[3]}" else fechaHora
}

@Composable
fun PantallaPanol(vm: ObrasViewModel) {
    val m = vm.panol
    val lista = m.lista
    val editable = lista?.puedeEditar == true
    Column(Modifier.fillMaxSize()) {
        BarraModulo(vm, "Pañol", if (editable || lista == null) "Entregas de herramientas" else "Solo consulta")
        Lista {
            item { Mensajes(vm) }
            item { EstadoEnvios(vm) }
            if (editable) {
                item { BotonPrincipal("Nueva entrega", vm::irANuevaEntrega, trabajando = vm.ocupado, etiqueta = "nueva-entrega") }
            }
            item {
                Opciones(
                    listOf("pendientes" to "Sin devolver", "todas" to "Todas"),
                    if (m.verTodas) "todas" else "pendientes",
                    { m.cambiarVista(it == "todas") },
                    "vista",
                )
            }
            item { Buscador(m.busqueda, { m.busqueda = it }, "Buscar herramienta, persona u obra") }
            if (lista == null) return@Lista
            val visibles = m.visibles
            if (visibles.isEmpty()) {
                item {
                    Nota(
                        if (m.verTodas) "No hay entregas para mostrar." else "No hay herramientas sin devolver.",
                        Modifier.fillMaxWidth(),
                        centrada = true,
                    )
                }
            }
            items(visibles, key = { it.id }) { e -> FilaEntrega(e, editable, m::abrirDevolucion) }
        }
    }
    m.paraDevolver?.let { DialogoDevolucion(vm, it) }
}

@Composable
private fun FilaEntrega(e: EntregaHerramienta, editable: Boolean, alDevolver: (EntregaHerramienta) -> Unit) {
    val cuanto = if (e.devuelta > 0) "Entregó ${e.cantidad}, falta ${e.pendiente}" else "Cantidad ${e.cantidad}"
    Fila(
        titulo = e.herramientaNombre,
        // Arriba quién la tiene y para qué obra; abajo código, cantidad y fecha
        detalle = listOfNotNull(e.trabajador.nombre, e.obra).joinToString(" · ") +
            "\n${e.herramientaCodigo} · $cuanto · ${fechaCorta(e.fechaHora)}",
        etiqueta = "entrega-${e.id}",
        alTocar = if (editable && e.pendiente > 0 && e.id > 0) ({ alDevolver(e) }) else null,
        extra = e.observaciones,
    ) {
        Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            // Una entrega cargada sin señal todavía no está en la web: se puede devolver cuando llegue
            if (editable && e.pendiente > 0 && e.id > 0) {
                BotonChico("Devolver", { alDevolver(e) }, "devolver-${e.id}", principal = false, icono = Iconos.Devolver)
            } else {
                EstadoChip(Etiquetas.entregaHerramienta(e.estado), tonoEntrega(e.estado))
            }
            if (e.sinEnviar) MarcaSinEnviar()
        }
    }
}

@Composable
private fun DialogoDevolucion(vm: ObrasViewModel, e: EntregaHerramienta) {
    val m = vm.panol
    Dialogo("Devolver ${e.herramientaNombre}", "${e.trabajador.nombre} · faltan ${e.pendiente}", m::cerrarDialogo) {
        Cantidad(m.cantidad, e.pendiente, { m.cambiarCantidad(it, e.pendiente) }, "¿Cuántas devuelve?")
        Text("¿En qué estado vuelve?", color = colores.texto, fontSize = 14.sp, fontWeight = FontWeight.Medium)
        for (estado in Etiquetas.EstadosDevolucion) {
            OpcionRadio(
                Etiquetas.devolucion(estado),
                m.estadoDevolucion == estado,
                { m.estadoDevolucion = estado },
                "devolucion-$estado",
                detalle = Etiquetas.detalleDevolucion(estado),
            )
        }
        Campo(m.nota, { m.nota = it.take(500) }, titulo = "Observaciones (opcional)", etiqueta = "nota", ultimo = true)
        Mensajes(vm)
        BotonPrincipal("Registrar devolución", m::guardarDevolucion, trabajando = vm.ocupado, etiqueta = "guardar")
    }
}

/** Formulario de entrega nueva; para elegir herramienta, persona y obra se abre una lista con buscador. */
@Composable
fun PantallaNuevaEntrega(vm: ObrasViewModel) {
    val m = vm.panol
    val eligiendo = m.eligiendo
    Column(Modifier.fillMaxSize()) {
        Barra(eligiendo?.titulo ?: "Nueva entrega", if (eligiendo == null) "Pañol" else null, alVolver = vm::volver)
        Cargando(vm.ocupado)
        if (eligiendo != null) {
            ListaEleccion(vm, eligiendo)
            return@Column
        }
        Contenido {
            Tarjeta {
                val h = m.herramienta
                Elegible("Herramienta", h?.let { "${it.codigo} · ${it.nombre}" }, h?.let { "${it.disponible} disponible(s) · ${it.categoria}" }, "elegir-herramienta") {
                    m.elegir(Eleccion.Herramienta)
                }
                val t = m.trabajador
                Elegible("Quién la recibe", t?.nombre, t?.let { listOf(it.legajo, it.sector).filter(String::isNotBlank).joinToString(" · ") }, "elegir-trabajador") {
                    m.elegir(Eleccion.Trabajador)
                }
                Elegible("Obra (opcional)", m.obra?.nombre ?: if (m.herramienta != null) "Sin obra" else null, m.obra?.codigo, "elegir-obra") {
                    m.elegir(Eleccion.Obra)
                }
                if (h != null) Cantidad(m.cantidad, h.disponible, { m.cambiarCantidad(it, h.disponible) }, "Cantidad")
                Campo(m.estadoInicial, { m.estadoInicial = it.take(40) }, titulo = "Estado en que se entrega", etiqueta = "estado-inicial", ayuda = "Buen estado")
                Campo(m.nota, { m.nota = it.take(500) }, titulo = "Observaciones (opcional)", etiqueta = "nota", ultimo = true)
                Mensajes(vm)
                BotonPrincipal("Registrar entrega", m::registrarEntrega, trabajando = vm.ocupado, etiqueta = "registrar-entrega")
            }
        }
    }
}

/** Un dato que se elige de una lista: muestra lo elegido o «Elegir». */
@Composable
private fun Elegible(titulo: String, valor: String?, detalle: String?, etiqueta: String, alTocar: () -> Unit) {
    val c = colores
    val forma = RoundedCornerShape(10.dp)
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text(titulo, color = c.texto, fontSize = 14.sp, fontWeight = FontWeight.Medium)
        Row(
            Modifier
                .fillMaxWidth()
                .clip(forma)
                .background(c.campo)
                .border(1.dp, c.borde, forma)
                .clickable(onClick = alTocar)
                .testTag(etiqueta)
                .padding(horizontal = 12.dp, vertical = 12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text(valor ?: "Elegir…", color = if (valor == null) c.suave else c.texto, fontSize = 16.sp)
                if (!detalle.isNullOrBlank()) Nota(detalle)
            }
            Icon(Iconos.Siguiente, null, Modifier.size(20.dp), tint = c.suave)
        }
    }
}

@Composable
private fun ListaEleccion(vm: ObrasViewModel, eligiendo: Eleccion) {
    val m = vm.panol
    Lista {
        item {
            Buscador(
                m.busquedaEleccion,
                { m.busquedaEleccion = it },
                when (eligiendo) {
                    Eleccion.Herramienta -> "Buscar por código, nombre o categoría"
                    Eleccion.Trabajador -> "Buscar por nombre, legajo o sector"
                    Eleccion.Obra -> "Buscar obra"
                },
            )
        }
        when (eligiendo) {
            Eleccion.Herramienta -> {
                val lista = m.herramientasVisibles
                if (lista.isEmpty()) item { Nota("No hay herramientas disponibles con ese nombre.", centrada = true, modifier = Modifier.fillMaxWidth()) }
                items(lista, key = { it.id }) { h ->
                    Fila(h.nombre, "${h.codigo} · ${h.categoria}", "herramienta-${h.id}", { m.elegirHerramienta(h) }) {
                        EstadoChip("${h.disponible} disp.", Tono.Bien)
                    }
                }
            }
            Eleccion.Trabajador -> items(m.trabajadoresVisibles, key = { it.id }) { t ->
                Fila(t.nombre, listOf(t.legajo, t.sector).filter(String::isNotBlank).joinToString(" · "), "trabajador-${t.id}", { m.elegirTrabajador(t) })
            }
            Eleccion.Obra -> {
                item { Fila("Sin obra", "La herramienta no queda asignada a una obra", "obra-ninguna", { m.elegirObra(null) }) }
                items(m.obrasVisibles, key = { it.id }) { o -> Fila(o.nombre, o.codigo, "obra-${o.id}", { m.elegirObra(o) }) }
            }
        }
    }
}
