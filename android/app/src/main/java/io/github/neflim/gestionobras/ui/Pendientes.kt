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
import androidx.compose.ui.unit.dp
import io.github.neflim.gestionobras.ObrasViewModel

/** Lo cargado sin señal que todavía no llegó a la web, en el orden en que se va a mandar. */
@Composable
fun PantallaPendientes(vm: ObrasViewModel) {
    Column(Modifier.fillMaxSize()) {
        Barra("Sin enviar", "Se manda solo cuando hay señal", alVolver = vm::volver)
        Cargando(vm.enviando)
        Lista {
            item { Mensajes(vm) }
            val lista = vm.sinEnviar
            if (lista.isEmpty()) {
                item {
                    Tarjeta {
                        Titulo("Todo enviado")
                        Nota("No queda nada cargado sin señal: todo llegó a la web.")
                    }
                }
                return@Lista
            }
            item {
                Tarjeta {
                    Titulo("${vm.cantidadSinEnviar} esperando señal")
                    Nota(
                        "Se mandan solos cuando vuelve la señal, aunque cierres la app. Si querés probar ya, tocá «Enviar ahora». " +
                            "Si salís de tu usuario antes de que se manden, se pierden.",
                    )
                    BotonPrincipal("Enviar ahora", { vm.enviarAhora() }, trabajando = vm.enviando, etiqueta = "enviar-ahora")
                }
            }
            items(lista, key = { it.id }) { e ->
                Fila(
                    titulo = e.descripcion,
                    detalle = "Anotado el ${diaYHoraDe(e.creado)}",
                    etiqueta = "envio-${e.id}",
                    alTocar = null,
                    extra = e.rechazo?.let { "La web no lo aceptó: $it" },
                ) {
                    Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                        if (e.pendiente) {
                            EstadoChip("Esperando", Tono.Atencion)
                        } else {
                            BotonChico("Reintentar", { vm.reintentar(e) }, "reintentar-${e.id}", principal = false, icono = Iconos.Recargar)
                        }
                        BotonChico("Descartar", { vm.descartar(e) }, "descartar-${e.id}", principal = false, icono = Iconos.Cerrar)
                    }
                }
            }
            item {
                Row(Modifier.fillMaxWidth()) {
                    Nota("Lo que la web no aceptó (por ejemplo, porque el día ya se cerró desde la web) no se vuelve a mandar solo: reintentalo o descartalo.")
                }
            }
        }
    }
}
