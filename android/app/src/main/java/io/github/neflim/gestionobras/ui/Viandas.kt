package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.nucleo.EntregaVianda
import io.github.neflim.gestionobras.nucleo.Etiquetas

fun tonoVianda(estado: String) = when (estado) {
    "Entregada" -> Tono.Bien
    "Pendiente" -> Tono.Atencion
    "Incidencia" -> Tono.Mal
    else -> Tono.Neutro
}

@Composable
fun PantallaViandas(vm: ObrasViewModel) {
    val m = vm.viandas
    val dia = m.dia
    Column(Modifier.fillMaxSize()) {
        BarraModulo(vm, "Viandas", m.turno)
        Lista {
            item { SelectorFecha(m.fecha, m.esHoy, m::moverDia, m::irAHoy) }
            // Con un solo turno (lo normal: Almuerzo) no se muestra nada para elegir
            val turnos = dia?.turnos.orEmpty()
            if (turnos.size > 1) {
                item { Opciones(turnos.map { it to it }, m.turno, m::elegirTurno, "turno") }
            }
            item { Mensajes(vm) }
            item { EstadoEnvios(vm) }
            if (dia == null) return@Lista

            val jornada = dia.jornada
            if (jornada == null) {
                item {
                    Tarjeta {
                        Titulo("El control de ${dia.turno.lowercase()} no empezó")
                        if (dia.puedeEditar) {
                            Nota("Al iniciarlo se arma la lista con todos los trabajadores activos.")
                            BotonPrincipal("Iniciar control", m::iniciar, trabajando = vm.ocupado, etiqueta = "iniciar")
                        } else {
                            Nota("Lo inicia el responsable de viandas.")
                        }
                    }
                }
                return@Lista
            }

            item {
                Tarjeta {
                    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                        Titulo("Resumen", Modifier.weight(1f))
                        if (jornada.sinEnviar) MarcaSinEnviar()
                        if (jornada.cerrada) EstadoChip("Día cerrado", Tono.Neutro)
                        else if (!dia.puedeEditar) EstadoChip("Solo consulta", Tono.Atencion)
                    }
                    Row(Modifier.fillMaxWidth()) {
                        Numero(jornada.recibidas, "Recibidas", Modifier.weight(1f))
                        Numero(dia.totales.entregadas, "Entregadas", Modifier.weight(1f), colores.okTexto)
                        Numero(dia.totales.pendientes, "Pendientes", Modifier.weight(1f), colores.ambarTexto)
                        if (jornada.faltantes > 0) Numero(jornada.faltantes, "Faltan", Modifier.weight(1f), colores.rojoTexto)
                        else Numero(jornada.sobrantes, "Sobran", Modifier.weight(1f))
                    }
                    if (dia.editable) {
                        Row(verticalAlignment = Alignment.Bottom, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                            Campo(
                                m.recibidas,
                                { m.recibidas = it.filter(Char::isDigit).take(5) },
                                titulo = "Viandas recibidas",
                                etiqueta = "recibidas",
                                modifier = Modifier.weight(1f),
                                teclado = KeyboardType.Number,
                                ultimo = true,
                                alTerminar = m::guardarRecibidas,
                            )
                            Boton("Guardar", m::guardarRecibidas)
                        }
                    }
                }
            }

            item {
                val t = dia.totales
                Opciones(
                    listOf(
                        "" to "Todas (${dia.entregas.size})",
                        "Pendiente" to "Pendientes (${t.pendientes})",
                        "Entregada" to "Entregadas (${t.entregadas})",
                        "Incidencia" to "Problemas (${t.incidencias})",
                        "NoCorresponde" to "No le corresponde (${t.noCorresponde})",
                    ),
                    m.filtro ?: "",
                    { m.filtro = it.ifEmpty { null } },
                    "filtro",
                )
            }
            item { Buscador(m.busqueda, { m.busqueda = it }, "Buscar por nombre, legajo o sector") }

            val visibles = m.visibles
            if (visibles.isEmpty()) item { Nota("No hay viandas para mostrar con ese filtro.", Modifier.fillMaxWidth(), centrada = true) }
            items(visibles, key = { it.id }) { e -> FilaVianda(e, dia.editable, m::abrir, m::entregar) }

            if (dia.editable) {
                item {
                    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                        if (dia.totales.pendientes > 0) {
                            Boton("Marcar pendientes como entregadas", m::marcarPendientes, Modifier.fillMaxWidth(), icono = Iconos.Lista)
                        }
                        Boton("Cerrar el día", m::cerrarDia, Modifier.fillMaxWidth(), icono = Iconos.Candado)
                    }
                }
            }
        }
    }

    m.elegida?.let { DialogoVianda(vm, it) }
}

@Composable
private fun FilaVianda(e: EntregaVianda, editable: Boolean, alAbrir: (EntregaVianda) -> Unit, alEntregar: (EntregaVianda) -> Unit) {
    val t = e.trabajador
    Fila(
        titulo = t.nombre,
        detalle = listOf(t.legajo, t.sector, e.hora?.let { "a las $it" }).filter { !it.isNullOrBlank() }.joinToString(" · "),
        etiqueta = "vianda-${e.id}",
        alTocar = if (editable) ({ alAbrir(e) }) else null,
        extra = e.observaciones,
    ) {
        Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            if (editable && e.estado == "Pendiente") {
                BotonChico("Entregar", { alEntregar(e) }, "entregar-${e.id}", icono = Iconos.Listo)
            } else {
                EstadoChip(Etiquetas.vianda(e.estado), tonoVianda(e.estado))
            }
            if (e.sinEnviar) MarcaSinEnviar()
        }
    }
}

@Composable
private fun DialogoVianda(vm: ObrasViewModel, e: EntregaVianda) {
    val m = vm.viandas
    var estado by remember(e.id) { mutableStateOf(e.estado) }
    Dialogo(e.trabajador.nombre, listOf(e.trabajador.legajo, e.trabajador.sector).filter { it.isNotBlank() }.joinToString(" · "), m::cerrarDialogo) {
        for (opcion in Etiquetas.EstadosVianda) {
            OpcionRadio(Etiquetas.vianda(opcion), estado == opcion, { estado = opcion }, "estado-$opcion")
        }
        Campo(
            m.nota,
            { m.nota = it.take(500) },
            titulo = if (estado == "Incidencia") "Nota (obligatoria: qué pasó)" else "Nota (opcional)",
            etiqueta = "nota",
            ultimo = true,
        )
        Mensajes(vm)
        BotonPrincipal("Guardar", { m.marcar(e, estado, m.nota) }, trabajando = vm.ocupado, etiqueta = "guardar")
    }
}
