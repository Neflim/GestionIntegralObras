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

@Composable
fun PantallaAjustes(vm: ObrasViewModel) {
    val c = colores
    val usuario = vm.usuario
    Column(Modifier.fillMaxSize()) {
        Barra("Ajustes", alVolver = vm::volver)
        Contenido {
            Mensajes(vm)
            Tarjeta {
                Titulo("Tu cuenta")
                if (usuario != null) {
                    Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        Text(usuario.nombre, color = c.texto, fontSize = 15.sp)
                        Nota("Usuario «${usuario.usuario}» · ${usuario.rol}")
                    }
                }
                Boton("Cambiar contraseña", vm::irACambiarClave, Modifier.fillMaxWidth(), icono = Iconos.Llave)
                Boton("Salir", vm::salir, Modifier.fillMaxWidth(), icono = Iconos.Salir, color = c.rojoTexto)
            }
            Tarjeta {
                Titulo("Servidor")
                Nota(vm.direccion ?: "-")
                Boton("Cambiar servidor", vm::irAServidor, Modifier.fillMaxWidth(), icono = Iconos.Servidor)
            }
            Tarjeta {
                Titulo("Aspecto")
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    for (modo in ModoTema.entries) {
                        val icono = when (modo) {
                            ModoTema.Sistema -> Iconos.SolLuna
                            ModoTema.Claro -> Iconos.Sol
                            ModoTema.Oscuro -> Iconos.Luna
                        }
                        val elegido = vm.tema == modo
                        val forma = RoundedCornerShape(10.dp)
                        Column(
                            Modifier
                                .weight(1f)
                                .clip(forma)
                                .background(if (elegido) c.azulSuave else c.tarjeta)
                                .border(if (elegido) 2.dp else 1.dp, if (elegido) c.primario else c.borde, forma)
                                .clickable { vm.elegirTema(modo) }
                                .testTag("tema-${modo.name}")
                                .padding(vertical = 12.dp, horizontal = 6.dp),
                            horizontalAlignment = Alignment.CenterHorizontally,
                            verticalArrangement = Arrangement.spacedBy(6.dp),
                        ) {
                            Icon(icono, null, Modifier.size(20.dp), tint = if (elegido) c.azulTexto else c.suave)
                            Text(
                                modo.nombre,
                                color = if (elegido) c.azulTexto else c.texto,
                                fontSize = 12.sp,
                                fontWeight = if (elegido) FontWeight.SemiBold else FontWeight.Normal,
                            )
                        }
                    }
                }
            }
            Nota(
                (if (vm.permiteHttp) "Versión de prueba " else "Versión ") + vm.version,
                Modifier.fillMaxWidth(),
                centrada = true,
            )
        }
    }
}
