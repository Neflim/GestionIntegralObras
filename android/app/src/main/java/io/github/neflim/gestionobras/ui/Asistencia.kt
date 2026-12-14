package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.nucleo.RegistroAsistencia
import io.github.neflim.gestionobras.nucleo.Trabajador

fun tonoAsistencia(estado: String) = when (estado) {
    "Presente" -> Tono.Bien
    "Tardanza" -> Tono.Atencion
    "Ausente" -> Tono.Mal
    else -> Tono.Azul
}

@Composable
fun PantallaAsistencia(vm: ObrasViewModel) {
    val m = vm.asistencia
    val dia = m.dia
    val editable = dia?.puedeEditar == true
    Column(Modifier.fillMaxSize()) {
        BarraModulo(vm, "Asistencia", if (editable || dia == null) null else "Solo consulta")
        Lista {
            item { SelectorFecha(m.fecha, m.esHoy, m::moverDia, m::irAHoy) }
            item { Mensajes(vm) }
            item { EstadoEnvios(vm) }
            if (dia == null) return@Lista

            item {
                Tarjeta {
                    Row(Modifier.fillMaxWidth()) {
                        Numero(dia.registros.count { it.estado == "Presente" || it.estado == "Tardanza" }, "Trabajan", Modifier.weight(1f), colores.okTexto)
                        Numero(dia.registros.count { it.estado == "Ausente" || it.estado == "Justificado" }, "No vinieron", Modifier.weight(1f))
                        Numero(dia.sinCargar.size, "Sin cargar", Modifier.weight(1f), colores.ambarTexto)
                        Numero(dia.registros.count { it.faltaSalida }, "Sin salida", Modifier.weight(1f))
                    }
                }
            }
            item { Buscador(m.busqueda, { m.busqueda = it }, "Buscar por nombre, legajo o sector") }

            val sinCargar = m.sinCargar
            if (dia.sinCargar.isNotEmpty()) {
                item {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Seccion("SIN CARGAR (${dia.sinCargar.size})", Modifier.weight(1f))
                        if (editable && m.esHoy) BotonChico("Presentes a todos", m::presentesTodos, "presentes-todos", principal = false, icono = Iconos.Lista)
                    }
                }
                items(sinCargar, key = { "s${it.id}" }) { t -> FilaSinCargar(t, editable, m::presente, m::abrirEntrada) }
            }

            val registros = m.registros
            item { Seccion("CARGADOS (${dia.registros.size})") }
            if (dia.registros.isEmpty()) item { Nota("Todavía no hay nadie cargado ese día.") }
            items(registros, key = { "r${it.id}" }) { r -> FilaRegistro(r, editable, m::abrirSalida) }
        }
    }

    m.paraEntrada?.let { DialogoEntrada(vm, it) }
    m.paraSalida?.let { DialogoSalida(vm, it) }
}

@Composable
private fun FilaSinCargar(t: Trabajador, editable: Boolean, alPresente: (Trabajador) -> Unit, alOtro: (Trabajador) -> Unit) {
    Fila(
        titulo = t.nombre,
        detalle = listOf(t.legajo, t.sector).filter { it.isNotBlank() }.joinToString(" · "),
        etiqueta = "sin-cargar-${t.id}",
        alTocar = if (editable) ({ alOtro(t) }) else null,
    ) {
        if (editable) BotonChico("Presente", { alPresente(t) }, "presente-${t.id}", icono = Iconos.Listo)
        else EstadoChip("Sin cargar", Tono.Atencion)
    }
}

@Composable
private fun FilaRegistro(r: RegistroAsistencia, editable: Boolean, alSalida: (RegistroAsistencia) -> Unit) {
    val horario = when {
        r.entrada == null -> null
        r.salida == null -> "Entró ${r.entrada}"
        else -> "${r.entrada} a ${r.salida}"
    }
    Fila(
        titulo = r.trabajador.nombre,
        detalle = listOfNotNull(r.trabajador.legajo.takeIf { it.isNotBlank() }, horario).joinToString(" · "),
        etiqueta = "registro-${r.id}",
        alTocar = null,
        extra = r.observaciones,
    ) {
        Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(6.dp)) {
            EstadoChip(r.estado, tonoAsistencia(r.estado))
            if (r.sinEnviar) MarcaSinEnviar()
            // Una entrada cargada sin señal todavía no está en la web: la salida se marca cuando llegue
            if (editable && r.salidaPosible) BotonChico("Salida", { alSalida(r) }, "salida-${r.id}", principal = false, icono = Iconos.Salir)
        }
    }
}

@Composable
private fun DialogoEntrada(vm: ObrasViewModel, t: Trabajador) {
    val m = vm.asistencia
    val estados = m.dia?.estados?.takeIf { it.isNotEmpty() } ?: listOf("Presente", "Tardanza", "Ausente", "Justificado")
    Dialogo(t.nombre, hoyEnPalabras(m.fecha), m::cerrarDialogo) {
        for (e in estados) OpcionRadio(e, m.estado == e, { m.estado = e }, "estado-$e")
        if (m.estado == "Presente" || m.estado == "Tardanza") {
            Campo(m.hora, { m.hora = it.take(5) }, titulo = "Hora de entrada", etiqueta = "hora", ayuda = "08:00", icono = Iconos.Reloj, teclado = KeyboardType.Number)
        } else {
            Nota("Ausente o justificado: va sin hora.")
        }
        Campo(m.nota, { m.nota = it.take(500) }, titulo = "Observaciones (opcional)", etiqueta = "nota", ultimo = true)
        Mensajes(vm)
        BotonPrincipal("Guardar", m::guardarEntrada, trabajando = vm.ocupado, etiqueta = "guardar")
    }
}

@Composable
private fun DialogoSalida(vm: ObrasViewModel, r: RegistroAsistencia) {
    val m = vm.asistencia
    Dialogo("Salida de ${r.trabajador.nombre}", "Entró a las ${r.entrada ?: "-"}", m::cerrarDialogo) {
        Campo(m.hora, { m.hora = it.take(5) }, titulo = "Hora de salida", etiqueta = "hora", ayuda = "17:00", icono = Iconos.Reloj, teclado = KeyboardType.Number)
        Campo(m.nota, { m.nota = it.take(500) }, titulo = "Observaciones (opcional)", etiqueta = "nota", ultimo = true)
        Mensajes(vm)
        BotonPrincipal("Registrar salida", m::guardarSalida, trabajando = vm.ocupado, etiqueta = "guardar")
    }
}
