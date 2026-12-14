package io.github.neflim.gestionobras.ui

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTagsAsResourceId
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.Pantalla

@OptIn(ExperimentalComposeUiApi::class)
@Composable
fun App(vm: ObrasViewModel) {
    BackHandler(enabled = vm.puedeVolver) { vm.volver() }

    Surface(
        // testTagsAsResourceId: la prueba en el emulador encuentra los botones por su etiqueta
        Modifier.fillMaxSize().semantics { testTagsAsResourceId = true },
        color = colores.fondo,
        contentColor = colores.texto,
    ) {
        when (vm.pantalla) {
            Pantalla.Servidor -> PantallaServidor(vm)
            Pantalla.Ingreso -> PantallaIngreso(vm)
            Pantalla.CambiarClave -> PantallaCambiarClave(vm)
            Pantalla.Inicio -> PantallaInicio(vm)
            Pantalla.Ajustes -> PantallaAjustes(vm)
            Pantalla.Viandas -> PantallaViandas(vm)
            Pantalla.Asistencia -> PantallaAsistencia(vm)
            Pantalla.Panol -> PantallaPanol(vm)
            Pantalla.NuevaEntrega -> PantallaNuevaEntrega(vm)
            Pantalla.Pendientes -> PantallaPendientes(vm)
        }
        vm.confirmacion?.let { DialogoConfirmacion(it, vm::responderConfirmacion) }
    }
}
