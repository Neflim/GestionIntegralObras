package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** Barra de arriba, azul como el menú de la web, con una línea naranja abajo. */
@Composable
fun Barra(
    titulo: String,
    subtitulo: String? = null,
    alVolver: (() -> Unit)? = null,
    acciones: @Composable RowScope.() -> Unit = {},
) {
    val c = colores
    Column(Modifier.fillMaxWidth().background(c.barra)) {
        Row(
            Modifier.fillMaxWidth().statusBarsPadding().padding(start = 6.dp, end = 6.dp, top = 6.dp, bottom = 8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            if (alVolver != null) {
                BotonIcono(Iconos.Volver, "Volver", alVolver, color = c.barraTexto)
            } else {
                Spacer(Modifier.width(10.dp))
            }
            Column(Modifier.weight(1f).padding(horizontal = 4.dp)) {
                Text(titulo, color = c.barraTexto, fontSize = 19.sp, fontWeight = FontWeight.Bold, maxLines = 1)
                if (subtitulo != null) Text(subtitulo, color = c.barraSuave, fontSize = 12.sp, maxLines = 1)
            }
            acciones()
        }
        Box(Modifier.fillMaxWidth().height(3.dp).background(c.naranja))
    }
}

@Composable
fun Tarjeta(modifier: Modifier = Modifier, contenido: @Composable ColumnScope.() -> Unit) {
    val c = colores
    val forma = RoundedCornerShape(14.dp)
    Column(
        modifier
            .fillMaxWidth()
            .clip(forma)
            .background(c.tarjeta)
            .border(1.dp, c.borde, forma)
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
        content = contenido,
    )
}

@Composable
fun Titulo(texto: String, modifier: Modifier = Modifier, color: Color = colores.texto) {
    Text(texto, modifier, color = color, fontSize = 16.sp, fontWeight = FontWeight.SemiBold)
}

@Composable
fun Nota(texto: String, modifier: Modifier = Modifier, color: Color = colores.suave, centrada: Boolean = false) {
    Text(
        texto,
        modifier,
        color = color,
        fontSize = 13.sp,
        lineHeight = 18.sp,
        textAlign = if (centrada) TextAlign.Center else null,
    )
}

enum class TipoAviso { Error, Advertencia, Bien, Info }

/** Cartel de color, como las alertas de la web. */
@Composable
fun Aviso(texto: String, tipo: TipoAviso, modifier: Modifier = Modifier, etiqueta: String = "aviso") {
    val c = colores
    val (fondo, color, icono) = when (tipo) {
        TipoAviso.Error -> Triple(c.rojoSuave, c.rojoTexto, Iconos.Alerta)
        TipoAviso.Advertencia -> Triple(c.ambarSuave, c.ambarTexto, Iconos.SinSenal)
        TipoAviso.Bien -> Triple(c.okSuave, c.okTexto, Iconos.Listo)
        TipoAviso.Info -> Triple(c.azulSuave, c.azulTexto, Iconos.Alerta)
    }
    Row(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(12.dp))
            .background(fondo)
            .testTag(etiqueta)
            .padding(horizontal = 14.dp, vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        Icon(icono, null, Modifier.size(18.dp).padding(top = 1.dp), tint = color)
        Text(texto, color = color, fontSize = 14.sp, lineHeight = 19.sp, modifier = Modifier.weight(1f))
    }
}

/** Campo de texto con su título arriba. Con [clave] = true oculta lo escrito y tiene el botón del ojo. */
@Composable
fun Campo(
    valor: String,
    alCambiar: (String) -> Unit,
    titulo: String,
    etiqueta: String,
    modifier: Modifier = Modifier,
    ayuda: String = "",
    icono: ImageVector? = null,
    teclado: KeyboardType = KeyboardType.Text,
    clave: Boolean = false,
    ultimo: Boolean = false,
    alTerminar: (() -> Unit)? = null,
    sinTitulo: Boolean = false,
) {
    val c = colores
    val foco = LocalFocusManager.current
    val forma = RoundedCornerShape(10.dp)
    var mostrar by remember { mutableStateOf(false) }
    Column(modifier, verticalArrangement = Arrangement.spacedBy(6.dp)) {
        if (!sinTitulo) Text(titulo, color = c.texto, fontSize = 14.sp, fontWeight = FontWeight.Medium)
        BasicTextField(
            value = valor,
            onValueChange = alCambiar,
            modifier = Modifier.fillMaxWidth().testTag(etiqueta).semantics { contentDescription = titulo.ifEmpty { ayuda } },
            singleLine = true,
            textStyle = TextStyle(color = c.texto, fontSize = 16.sp),
            cursorBrush = SolidColor(c.primario),
            visualTransformation = if (clave && !mostrar) PasswordVisualTransformation() else VisualTransformation.None,
            keyboardOptions = KeyboardOptions(
                keyboardType = if (clave) KeyboardType.Password else teclado,
                imeAction = if (ultimo) ImeAction.Done else ImeAction.Next,
                autoCorrectEnabled = false,
            ),
            keyboardActions = KeyboardActions(
                onDone = {
                    foco.clearFocus()
                    alTerminar?.invoke()
                },
            ),
            decorationBox = { interior ->
                Row(
                    Modifier
                        .clip(forma)
                        .background(c.campo)
                        .border(1.dp, c.borde, forma)
                        .padding(start = 12.dp, end = if (clave) 2.dp else 12.dp, top = 2.dp, bottom = 2.dp),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(10.dp),
                ) {
                    if (icono != null) Icon(icono, null, Modifier.size(18.dp), tint = c.suave)
                    Box(Modifier.weight(1f).padding(vertical = 11.dp)) {
                        if (valor.isEmpty()) Text(ayuda, color = c.suave.copy(alpha = 0.7f), fontSize = 16.sp, maxLines = 1)
                        interior()
                    }
                    if (clave) {
                        BotonIcono(
                            if (mostrar) Iconos.Ocultar else Iconos.Ver,
                            if (mostrar) "Ocultar contraseña" else "Mostrar contraseña",
                            { mostrar = !mostrar },
                        )
                    }
                }
            },
        )
    }
}

@Composable
fun BotonPrincipal(
    texto: String,
    alTocar: () -> Unit,
    modifier: Modifier = Modifier,
    trabajando: Boolean = false,
    etiqueta: String = texto,
) {
    val c = colores
    Box(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(10.dp))
            .background(if (trabajando) c.primario.copy(alpha = 0.7f) else c.primario)
            .clickable(enabled = !trabajando, onClick = alTocar)
            .testTag(etiqueta)
            .padding(horizontal = 18.dp, vertical = 14.dp),
        contentAlignment = Alignment.Center,
    ) {
        if (trabajando) {
            CircularProgressIndicator(Modifier.size(20.dp), color = c.primarioTexto, strokeWidth = 2.dp)
        } else {
            Text(texto, color = c.primarioTexto, fontSize = 15.sp, fontWeight = FontWeight.SemiBold)
        }
    }
}

/** Botón de contorno, para lo secundario. */
@Composable
fun Boton(texto: String, alTocar: () -> Unit, modifier: Modifier = Modifier, icono: ImageVector? = null, color: Color = colores.texto) {
    val c = colores
    val forma = RoundedCornerShape(10.dp)
    Row(
        modifier
            .clip(forma)
            .background(c.tarjeta)
            .border(1.dp, c.borde, forma)
            .clickable(onClick = alTocar)
            .testTag(texto)
            .padding(horizontal = 14.dp, vertical = 11.dp),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(8.dp, Alignment.CenterHorizontally),
    ) {
        if (icono != null) Icon(icono, null, Modifier.size(18.dp), tint = color)
        Text(texto, color = color, fontSize = 14.sp, fontWeight = FontWeight.Medium)
    }
}

@Composable
fun BotonIcono(
    icono: ImageVector,
    descripcion: String,
    alTocar: () -> Unit,
    modifier: Modifier = Modifier,
    color: Color = colores.suave,
) {
    Box(
        modifier.size(44.dp).clip(RoundedCornerShape(10.dp)).clickable(onClick = alTocar).testTag(descripcion),
        contentAlignment = Alignment.Center,
    ) {
        Icon(icono, descripcion, Modifier.size(22.dp), tint = color)
    }
}

/** El dibujo del ícono de la app (el mismo de la web): triángulo blanco con un punto naranja sobre azul. */
@Composable
fun Logo(modifier: Modifier = Modifier, tamano: Int = 56) {
    val c = colores
    Canvas(modifier.size(tamano.dp).clip(RoundedCornerShape((tamano / 4.5f).dp)).background(c.barra)) {
        // Mismas proporciones que ic_launcher_foreground.xml (lienzo de 108, dibujo entre 34 y 74)
        val u = size.width / 60f
        val triangulo = Path().apply {
            moveTo(10 * u, 46 * u)
            lineTo(30 * u, 10 * u)
            lineTo(50 * u, 46 * u)
            close()
        }
        drawPath(triangulo, Color.White, style = Stroke(width = 4.5f * u, join = StrokeJoin.Round))
        drawCircle(Color(0xFFFFB347), radius = 5 * u, center = Offset(30 * u, 36 * u))
    }
}
