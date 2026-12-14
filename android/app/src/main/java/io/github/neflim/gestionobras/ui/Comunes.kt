package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.modulos.Confirmacion
import java.time.LocalDate

/** Rayita de «cargando» debajo de la barra (ocupa siempre el mismo alto, para que nada salte). */
@Composable
fun Cargando(activo: Boolean) {
    Box(Modifier.fillMaxWidth().height(3.dp)) {
        if (activo) {
            LinearProgressIndicator(Modifier.fillMaxSize().testTag("cargando"), color = colores.naranja, trackColor = Color.Transparent)
        }
    }
}

/** Lista con scroll que deja lugar al teclado y a la barra de navegación del celular. */
@Composable
fun Lista(contenido: LazyListScope.() -> Unit) {
    LazyColumn(
        Modifier.fillMaxSize().imePadding(),
        contentPadding = PaddingValues(start = 16.dp, end = 16.dp, top = 12.dp, bottom = 32.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
        content = {
            contenido()
            item { Spacer(Modifier.navigationBarsPadding()) }
        },
    )
}

/** Día anterior / hoy / día siguiente. No deja pasar de hoy. */
@Composable
fun SelectorFecha(fecha: LocalDate, esHoy: Boolean, alMover: (Long) -> Unit, alHoy: () -> Unit) {
    val c = colores
    val forma = RoundedCornerShape(12.dp)
    Row(
        Modifier.fillMaxWidth().clip(forma).background(c.tarjeta).border(1.dp, c.borde, forma).padding(4.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        BotonIcono(Iconos.Anterior, "Día anterior", { alMover(-1) }, color = c.texto)
        Column(Modifier.weight(1f), horizontalAlignment = Alignment.CenterHorizontally) {
            Text(hoyEnPalabras(fecha), color = c.texto, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
            if (esHoy) {
                Text("Hoy", color = c.okTexto, fontSize = 12.sp, fontWeight = FontWeight.Medium)
            } else {
                Text(
                    "Volver a hoy",
                    Modifier.clip(RoundedCornerShape(6.dp)).clickable(onClick = alHoy).testTag("volver-a-hoy").padding(horizontal = 6.dp),
                    color = c.enlace,
                    fontSize = 12.sp,
                    fontWeight = FontWeight.SemiBold,
                )
            }
        }
        if (esHoy) {
            Spacer(Modifier.size(44.dp))
        } else {
            BotonIcono(Iconos.Siguiente, "Día siguiente", { alMover(1) }, color = c.texto)
        }
    }
}

/** Botones chicos para elegir uno (turnos, filtros). Se deslizan de costado si no entran. */
@Composable
fun Opciones(opciones: List<Pair<String, String>>, elegida: String?, alElegir: (String) -> Unit, etiqueta: String) {
    val c = colores
    Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        for ((valor, texto) in opciones) {
            val si = valor == elegida
            val forma = RoundedCornerShape(20.dp)
            Text(
                texto,
                Modifier
                    .clip(forma)
                    .background(if (si) c.primario else c.tarjeta)
                    .border(1.dp, if (si) c.primario else c.borde, forma)
                    .clickable { alElegir(valor) }
                    .testTag("$etiqueta-$valor")
                    .padding(horizontal = 14.dp, vertical = 8.dp),
                color = if (si) c.primarioTexto else c.texto,
                fontSize = 14.sp,
                fontWeight = if (si) FontWeight.SemiBold else FontWeight.Normal,
            )
        }
    }
}

/** Una opción con su círculo, para elegir el estado en los diálogos. */
@Composable
fun OpcionRadio(texto: String, elegida: Boolean, alTocar: () -> Unit, etiqueta: String, detalle: String? = null) {
    val c = colores
    val forma = RoundedCornerShape(10.dp)
    Row(
        Modifier
            .fillMaxWidth()
            .clip(forma)
            .background(if (elegida) c.azulSuave else c.tarjeta)
            .border(if (elegida) 2.dp else 1.dp, if (elegida) c.primario else c.borde, forma)
            .clickable(onClick = alTocar)
            .testTag(etiqueta)
            .padding(horizontal = 12.dp, vertical = 10.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        Box(
            Modifier.size(18.dp).clip(RoundedCornerShape(50)).border(2.dp, if (elegida) c.primario else c.suave, RoundedCornerShape(50)),
            contentAlignment = Alignment.Center,
        ) {
            if (elegida) Box(Modifier.size(9.dp).clip(RoundedCornerShape(50)).background(c.primario))
        }
        Column(Modifier.weight(1f)) {
            Text(texto, color = c.texto, fontSize = 15.sp, fontWeight = if (elegida) FontWeight.SemiBold else FontWeight.Normal)
            if (detalle != null) Nota(detalle)
        }
    }
}

/** Ventana encima de la pantalla, con título y botón para cerrar. */
@Composable
fun Dialogo(titulo: String, subtitulo: String?, alCerrar: () -> Unit, contenido: @Composable () -> Unit) {
    val c = colores
    Dialog(onDismissRequest = alCerrar, properties = DialogProperties(usePlatformDefaultWidth = false)) {
        val forma = RoundedCornerShape(16.dp)
        Column(
            Modifier
                .padding(16.dp)
                .fillMaxWidth()
                .heightIn(max = 640.dp)
                .clip(forma)
                .background(c.tarjeta)
                .border(1.dp, c.borde, forma)
                .verticalScroll(rememberScrollState())
                .imePadding()
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            Row(verticalAlignment = Alignment.Top) {
                Column(Modifier.weight(1f)) {
                    Text(titulo, color = c.texto, fontSize = 18.sp, fontWeight = FontWeight.Bold)
                    if (subtitulo != null) Nota(subtitulo)
                }
                BotonIcono(Iconos.Cerrar, "Cerrar", alCerrar)
            }
            contenido()
        }
    }
}

/** La pregunta antes de algo que no se deshace fácil. */
@Composable
fun DialogoConfirmacion(confirmacion: Confirmacion, alResponder: (Boolean) -> Unit) {
    Dialogo(confirmacion.titulo, null, { alResponder(false) }) {
        Text(confirmacion.texto, color = colores.texto, fontSize = 15.sp, lineHeight = 21.sp)
        Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
            Boton("Cancelar", { alResponder(false) }, Modifier.weight(1f))
            BotonPrincipal(confirmacion.boton, { alResponder(true) }, Modifier.weight(1f), etiqueta = "confirmar")
        }
    }
}

/** Buscador: filtra la lista mientras se escribe. */
@Composable
fun Buscador(valor: String, alCambiar: (String) -> Unit, ayuda: String) {
    Campo(valor, alCambiar, titulo = "", etiqueta = "buscar", ayuda = ayuda, icono = Iconos.Buscar, ultimo = true, sinTitulo = true)
}

/** Cantidad con − y +. */
@Composable
fun Cantidad(valor: Int, maximo: Int, alCambiar: (Int) -> Unit, titulo: String) {
    val c = colores
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text(titulo, color = c.texto, fontSize = 14.sp, fontWeight = FontWeight.Medium)
        Row(verticalAlignment = Alignment.CenterVertically) {
            val forma = RoundedCornerShape(10.dp)
            Row(
                Modifier.clip(forma).border(1.dp, c.borde, forma).background(c.campo),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                BotonIcono(Iconos.Menos, "Uno menos", { alCambiar(-1) }, color = if (valor > 1) c.texto else c.borde)
                Text(
                    valor.toString(),
                    Modifier.width(48.dp).testTag("cantidad"),
                    color = c.texto,
                    fontSize = 18.sp,
                    fontWeight = FontWeight.SemiBold,
                    textAlign = androidx.compose.ui.text.style.TextAlign.Center,
                )
                BotonIcono(Iconos.Mas, "Uno más", { alCambiar(1) }, color = if (valor < maximo) c.texto else c.borde)
            }
            Spacer(Modifier.width(12.dp))
            Nota("Máximo $maximo")
        }
    }
}

enum class Tono { Bien, Atencion, Mal, Neutro, Azul }

/** Etiqueta de color para un estado. */
@Composable
fun EstadoChip(texto: String, tono: Tono) {
    val c = colores
    val (fondo, color) = when (tono) {
        Tono.Bien -> c.okSuave to c.okTexto
        Tono.Atencion -> c.ambarSuave to c.ambarTexto
        Tono.Mal -> c.rojoSuave to c.rojoTexto
        Tono.Azul -> c.azulSuave to c.azulTexto
        Tono.Neutro -> c.cabecera to c.suave
    }
    Text(
        texto,
        Modifier.clip(RoundedCornerShape(6.dp)).background(fondo).padding(horizontal = 8.dp, vertical = 3.dp),
        color = color,
        fontSize = 12.sp,
        fontWeight = FontWeight.SemiBold,
        maxLines = 1,
    )
}

/** Fila de una lista: datos a la izquierda, estado y botón a la derecha. */
@Composable
fun Fila(
    titulo: String,
    detalle: String,
    etiqueta: String,
    alTocar: (() -> Unit)?,
    extra: String? = null,
    derecha: @Composable () -> Unit = {},
) {
    val c = colores
    val forma = RoundedCornerShape(12.dp)
    Row(
        Modifier
            .fillMaxWidth()
            .clip(forma)
            .background(c.tarjeta)
            .border(1.dp, c.borde, forma)
            .then(if (alTocar != null) Modifier.clickable(onClick = alTocar) else Modifier)
            .testTag(etiqueta)
            .padding(horizontal = 14.dp, vertical = 12.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(titulo, color = c.texto, fontSize = 15.sp, fontWeight = FontWeight.SemiBold, maxLines = 2, overflow = TextOverflow.Ellipsis)
            if (detalle.isNotBlank()) Text(detalle, color = c.suave, fontSize = 13.sp, maxLines = 3, overflow = TextOverflow.Ellipsis)
            if (!extra.isNullOrBlank()) Text(extra, color = c.ambarTexto, fontSize = 13.sp, maxLines = 3, overflow = TextOverflow.Ellipsis)
        }
        derecha()
    }
}

/** Botón chico para dentro de una fila. */
@Composable
fun BotonChico(texto: String, alTocar: () -> Unit, etiqueta: String, principal: Boolean = true, icono: ImageVector? = null) {
    val c = colores
    val forma = RoundedCornerShape(8.dp)
    Row(
        Modifier
            .clip(forma)
            .background(if (principal) c.primario else c.tarjeta)
            .border(1.dp, if (principal) c.primario else c.borde, forma)
            .clickable(onClick = alTocar)
            .testTag(etiqueta)
            .padding(horizontal = 12.dp, vertical = 8.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        if (icono != null) Icon(icono, null, Modifier.size(16.dp), tint = if (principal) c.primarioTexto else c.texto)
        Text(texto, color = if (principal) c.primarioTexto else c.texto, fontSize = 13.sp, fontWeight = FontWeight.SemiBold)
    }
}

/** Título de una sección de la lista, con la cantidad. */
@Composable
fun Seccion(texto: String, modifier: Modifier = Modifier) {
    Text(texto, modifier.padding(top = 6.dp), color = colores.suave, fontSize = 13.sp, fontWeight = FontWeight.SemiBold)
}

/** Un número grande con su nombre, para los resúmenes. */
@Composable
fun Numero(valor: Int, nombre: String, modifier: Modifier = Modifier, color: Color = colores.texto) {
    Column(modifier, horizontalAlignment = Alignment.CenterHorizontally) {
        Text(valor.toString(), color = color, fontSize = 22.sp, fontWeight = FontWeight.Bold)
        Text(nombre, color = colores.suave, fontSize = 12.sp, maxLines = 1)
    }
}

/** Recargar y avisos comunes de las pantallas de cada parte. */
@Composable
fun BarraModulo(vm: ObrasViewModel, titulo: String, subtitulo: String?) {
    Barra(titulo, subtitulo, alVolver = vm::volver) {
        BotonIcono(Iconos.Recargar, "Recargar", vm::recargar, color = colores.barraTexto)
    }
    Cargando(vm.ocupado)
}

/** Marca chiquita para lo cargado sin señal que todavía no llegó a la web. */
@Composable
fun MarcaSinEnviar() {
    val c = colores
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(4.dp)) {
        Icon(Iconos.Reloj, null, Modifier.size(13.dp), tint = c.ambarTexto)
        Text("Sin enviar", color = c.ambarTexto, fontSize = 11.sp, fontWeight = FontWeight.SemiBold)
    }
}

private val HoraCorta = java.time.format.DateTimeFormatter.ofPattern("HH:mm")
private val DiaYHora = java.time.format.DateTimeFormatter.ofPattern("dd/MM 'a las' HH:mm")

fun horaDe(milisegundos: Long): String =
    java.time.Instant.ofEpochMilli(milisegundos).atZone(java.time.ZoneId.systemDefault()).format(HoraCorta)

fun diaYHoraDe(milisegundos: Long): String =
    java.time.Instant.ofEpochMilli(milisegundos).atZone(java.time.ZoneId.systemDefault()).format(DiaYHora)

/**
 * Arriba de cada pantalla: si se muestra lo guardado por falta de señal, y cuántos cambios esperan para enviarse.
 */
@Composable
fun EstadoEnvios(vm: ObrasViewModel) {
    val c = colores
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        vm.sinSenalDesde?.let {
            Aviso(
                "Sin señal: se muestra lo guardado a las ${horaDe(it)}. Lo que cargues se manda solo cuando vuelva.",
                TipoAviso.Advertencia,
                etiqueta = "sin-senal",
            )
        }
        val esperan = vm.cantidadSinEnviar
        val rechazados = vm.cantidadRechazados
        if (esperan > 0 || rechazados > 0) {
            val forma = RoundedCornerShape(12.dp)
            val mal = rechazados > 0
            Row(
                Modifier
                    .fillMaxWidth()
                    .clip(forma)
                    .background(if (mal) c.rojoSuave else c.ambarSuave)
                    .clickable(onClick = vm::irAPendientes)
                    .testTag("ver-sin-enviar")
                    .padding(horizontal = 14.dp, vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(10.dp),
            ) {
                Icon(if (mal) Iconos.Alerta else Iconos.Reloj, null, Modifier.size(18.dp), tint = if (mal) c.rojoTexto else c.ambarTexto)
                Text(
                    listOfNotNull(
                        esperan.takeIf { it > 0 }?.let { "$it sin enviar" },
                        rechazados.takeIf { it > 0 }?.let { "$it no se pudieron enviar" },
                    ).joinToString(" · "),
                    Modifier.weight(1f),
                    color = if (mal) c.rojoTexto else c.ambarTexto,
                    fontSize = 14.sp,
                    fontWeight = FontWeight.SemiBold,
                )
                Text("Ver", color = if (mal) c.rojoTexto else c.ambarTexto, fontSize = 14.sp, fontWeight = FontWeight.Bold)
            }
        }
    }
}
