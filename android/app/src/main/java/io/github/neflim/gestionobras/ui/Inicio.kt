package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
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
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import io.github.neflim.gestionobras.Modulo
import io.github.neflim.gestionobras.ObrasViewModel
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.util.Locale

private val FormatoDia = DateTimeFormatter.ofPattern("EEEE d 'de' MMMM", Locale.forLanguageTag("es-AR"))

/** Hoy en palabras: «Domingo 13 de diciembre». */
fun hoyEnPalabras(dia: LocalDate = LocalDate.now()): String =
    dia.format(FormatoDia).replaceFirstChar { it.titlecase(Locale.forLanguageTag("es-AR")) }

/** El menú: solo las partes que el rol del usuario puede ver. */
@Composable
fun PantallaInicio(vm: ObrasViewModel) {
    val usuario = vm.usuario ?: return
    val p = usuario.permisos
    Column(Modifier.fillMaxSize()) {
        Barra("Gestión Obras", "${usuario.nombre} · ${usuario.rol}") {
            BotonIcono(Iconos.Ajustes, "Ajustes", vm::irAAjustes, color = colores.barraTexto)
        }
        Contenido {
            if (vm.sinConexion) {
                Aviso("Sin conexión con el servidor. Se muestra lo último que quedó guardado.", TipoAviso.Advertencia, etiqueta = "sin-conexion")
                Boton("Reintentar", vm::actualizarUsuario, Modifier.fillMaxWidth(), icono = Iconos.Recargar)
            }
            Mensajes(vm)
            EstadoEnvios(vm)
            Titulo(hoyEnPalabras(), color = colores.suave)
            if (p.verViandas) {
                TarjetaModulo(Iconos.Viandas, Modulo.Viandas.nombre, "Control de entregas del día, por turno.", !p.editarViandas) {
                    vm.abrir(Modulo.Viandas)
                }
            }
            if (p.verAsistencia) {
                TarjetaModulo(Iconos.Asistencia, Modulo.Asistencia.nombre, "Entradas, presentes y salidas del día.", !p.editarAsistencia) {
                    vm.abrir(Modulo.Asistencia)
                }
            }
            if (p.verPanol) {
                TarjetaModulo(Iconos.Panol, Modulo.Panol.nombre, "Entregas y devoluciones de herramientas.", !p.editarPanol) {
                    vm.abrir(Modulo.Panol)
                }
            }
            if (!p.alguno) {
                Aviso(
                    "Tu rol (${usuario.rol}) no tiene tareas en el celular. Lo tuyo se maneja desde la web.",
                    TipoAviso.Info,
                    etiqueta = "sin-modulos",
                )
            }
        }
    }
}

@Composable
private fun TarjetaModulo(icono: ImageVector, titulo: String, detalle: String, soloConsulta: Boolean, alTocar: () -> Unit) {
    val c = colores
    val forma = RoundedCornerShape(14.dp)
    Row(
        Modifier
            .fillMaxWidth()
            .clip(forma)
            .background(c.tarjeta)
            .border(1.dp, c.borde, forma)
            .clickable(onClick = alTocar)
            .testTag("modulo-$titulo")
            .padding(16.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Box(
            Modifier.size(48.dp).clip(RoundedCornerShape(12.dp)).background(c.azulSuave),
            contentAlignment = Alignment.Center,
        ) {
            Icon(icono, null, Modifier.size(24.dp), tint = c.azulTexto)
        }
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(3.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(titulo, color = c.texto, fontSize = 17.sp, fontWeight = FontWeight.SemiBold)
                if (soloConsulta) Etiqueta("Solo consulta")
            }
            Nota(detalle)
        }
        // Barrita naranja a la derecha, como el ítem activo del menú de la web
        Box(Modifier.size(width = 4.dp, height = 28.dp).clip(RoundedCornerShape(2.dp)).background(c.naranja))
    }
}

@Composable
fun Etiqueta(texto: String) {
    val c = colores
    Text(
        texto,
        Modifier.clip(RoundedCornerShape(6.dp)).background(c.ambarSuave).padding(horizontal = 7.dp, vertical = 2.dp),
        color = c.ambarTexto,
        fontSize = 11.sp,
        fontWeight = FontWeight.SemiBold,
    )
}
