package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import io.github.neflim.gestionobras.ObrasViewModel

/** Columna con scroll que deja lugar al teclado y a la barra de navegación del celular. */
@Composable
fun Contenido(modifier: Modifier = Modifier, contenido: @Composable () -> Unit) {
    Column(
        modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .imePadding()
            .navigationBarsPadding()
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp),
    ) { contenido() }
}

/** Error y aviso de la última acción. */
@Composable
fun Mensajes(vm: ObrasViewModel) {
    vm.error?.let { Aviso(it, TipoAviso.Error, etiqueta = "error") }
    vm.aviso?.let { Aviso(it, TipoAviso.Bien, etiqueta = "aviso") }
}

/** Dónde está la web. Se pide la primera vez y cuando se quiere cambiar. */
@Composable
fun PantallaServidor(vm: ObrasViewModel) {
    Column(Modifier.fillMaxSize()) {
        Barra("Servidor", "Dónde está la web de Gestión Obras", alVolver = if (vm.puedeVolver) vm::volver else null)
        Contenido {
            Tarjeta {
                Titulo("Dirección de la web")
                if (vm.permiteHttp) {
                    Nota(
                        "Para probar contra tu PC: en Visual Studio iniciá la web con el perfil «Celular (Wi-Fi)» " +
                            "y escribí acá la dirección que muestra abrir-puerto-celular.cmd. El celular tiene que estar en el mismo Wi-Fi.",
                    )
                } else {
                    Nota("Escribí la dirección de la web, la misma que usás en el navegador (empieza con https).")
                }
                Campo(
                    vm.campoDireccion,
                    { vm.campoDireccion = it },
                    titulo = "Dirección del servidor",
                    etiqueta = "direccion",
                    ayuda = if (vm.permiteHttp) "192.168.0.10:5280" else "obras.ejemplo.com",
                    icono = Iconos.Servidor,
                    teclado = KeyboardType.Uri,
                    ultimo = true,
                    alTerminar = vm::probarServidor,
                )
                Mensajes(vm)
                BotonPrincipal("Conectar", vm::probarServidor, trabajando = vm.ocupado, etiqueta = "conectar")
            }
            Nota(
                if (vm.permiteHttp) "Versión de prueba ${vm.version}: permite http para la PC en el Wi-Fi."
                else "Versión ${vm.version}",
                Modifier.fillMaxWidth(),
                centrada = true,
            )
        }
    }
}

/** Usuario y contraseña, los mismos de la web. */
@Composable
fun PantallaIngreso(vm: ObrasViewModel) {
    val c = colores
    Column(Modifier.fillMaxSize()) {
        // Cabecera azul con el logo, como la pantalla de ingreso de la web
        Column(Modifier.fillMaxWidth().background(c.barra)) {
            Column(
                Modifier.fillMaxWidth().statusBarsPadding().padding(top = 28.dp, bottom = 24.dp),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                Logo(tamano = 64)
                Text("Gestión Obras", color = c.barraTexto, fontSize = 24.sp, fontWeight = FontWeight.Bold)
                Text("Viandas, asistencia y pañol", color = c.barraSuave, fontSize = 14.sp)
            }
            Box(Modifier.fillMaxWidth().height(3.dp).background(c.naranja))
        }
        Contenido {
            Tarjeta {
                Titulo("Ingresar")
                Campo(
                    vm.campoUsuario,
                    { vm.campoUsuario = it },
                    titulo = "Usuario",
                    etiqueta = "usuario",
                    ayuda = "Tu usuario de la web",
                    icono = Iconos.Persona,
                )
                Campo(
                    vm.campoClave,
                    { vm.campoClave = it },
                    titulo = "Contraseña",
                    etiqueta = "clave",
                    icono = Iconos.Candado,
                    clave = true,
                    ultimo = true,
                    alTerminar = vm::ingresar,
                )
                Mensajes(vm)
                BotonPrincipal("Ingresar", vm::ingresar, trabajando = vm.ocupado, etiqueta = "ingresar")
            }
            Row(
                Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.Center,
            ) {
                Nota("Servidor: ${vm.direccion ?: "-"}  ·  ")
                Text(
                    "Cambiar",
                    Modifier.clickable(onClick = vm::irAServidor).testTag("cambiar-servidor").padding(vertical = 8.dp),
                    color = c.enlace,
                    fontSize = 13.sp,
                    fontWeight = FontWeight.SemiBold,
                )
            }
        }
    }
}

/** Obligatoria con la contraseña inicial; también se llega desde Ajustes. */
@Composable
fun PantallaCambiarClave(vm: ObrasViewModel) {
    val obligatoria = vm.usuario?.debeCambiarClave != false
    Column(Modifier.fillMaxSize()) {
        Barra("Cambiar contraseña", vm.usuario?.nombre, alVolver = if (vm.puedeVolver) vm::volver else null)
        Contenido {
            if (obligatoria) {
                Aviso(
                    "Estás usando la contraseña inicial. Elegí una nueva para seguir: también vas a usarla en la web.",
                    TipoAviso.Info,
                    etiqueta = "obligatoria",
                )
            }
            Tarjeta {
                Campo(
                    vm.claveActual,
                    { vm.claveActual = it },
                    titulo = "Contraseña actual",
                    etiqueta = "clave-actual",
                    icono = Iconos.Candado,
                    clave = true,
                )
                Campo(
                    vm.claveNueva,
                    { vm.claveNueva = it },
                    titulo = "Contraseña nueva",
                    etiqueta = "clave-nueva",
                    icono = Iconos.Llave,
                    clave = true,
                )
                Campo(
                    vm.claveRepetida,
                    { vm.claveRepetida = it },
                    titulo = "Repetir la contraseña nueva",
                    etiqueta = "clave-repetida",
                    icono = Iconos.Llave,
                    clave = true,
                    ultimo = true,
                    alTerminar = vm::cambiarClave,
                )
                Nota("Al menos 8 caracteres. Al cambiarla se cierran las sesiones abiertas en otros equipos.")
                Mensajes(vm)
                BotonPrincipal("Guardar contraseña", vm::cambiarClave, trabajando = vm.ocupado, etiqueta = "guardar-clave")
            }
            if (obligatoria) Boton("Salir", vm::salir, Modifier.fillMaxWidth(), icono = Iconos.Salir)
        }
    }
}
