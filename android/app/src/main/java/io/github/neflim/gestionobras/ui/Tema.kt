package io.github.neflim.gestionobras.ui

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.ReadOnlyComposable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color

/** Los mismos colores que la web (wwwroot/css/site.css), en claro y en oscuro. */
data class Colores(
    val oscuro: Boolean,
    /** La barra de arriba: el azul del menú de la web. */
    val barra: Color,
    val barraTexto: Color,
    val barraSuave: Color,
    val fondo: Color,
    val tarjeta: Color,
    val cabecera: Color,
    val borde: Color,
    val texto: Color,
    val suave: Color,
    /** El color de los botones principales: azul en claro, naranja en oscuro (igual que la web). */
    val primario: Color,
    val primarioTexto: Color,
    val enlace: Color,
    val naranja: Color,
    val campo: Color,
    val okSuave: Color,
    val okTexto: Color,
    val ambarSuave: Color,
    val ambarTexto: Color,
    val rojoSuave: Color,
    val rojoTexto: Color,
    val azulSuave: Color,
    val azulTexto: Color,
)

val Claro = Colores(
    oscuro = false,
    barra = Color(0xFF0B3A66),
    barraTexto = Color(0xFFFFFFFF),
    barraSuave = Color(0xFFAFC2D6),
    fondo = Color(0xFFF3F5F8),
    tarjeta = Color(0xFFFFFFFF),
    cabecera = Color(0xFFF6F8FB),
    borde = Color(0xFFDDE3EA),
    texto = Color(0xFF16222F),
    suave = Color(0xFF566676),
    primario = Color(0xFF0E4A86),
    primarioTexto = Color(0xFFFFFFFF),
    enlace = Color(0xFF0E4A86),
    naranja = Color(0xFFF07A1A),
    campo = Color(0xFFFFFFFF),
    okSuave = Color(0xFFE3F4EA),
    okTexto = Color(0xFF17603A),
    ambarSuave = Color(0xFFFFF3D6),
    ambarTexto = Color(0xFF8A5A00),
    rojoSuave = Color(0xFFFDECEA),
    rojoTexto = Color(0xFFB42318),
    azulSuave = Color(0xFFE5EEF8),
    azulTexto = Color(0xFF0E4A86),
)

val Oscuro = Colores(
    oscuro = true,
    barra = Color(0xFF07101A),
    barraTexto = Color(0xFFE6EDF5),
    barraSuave = Color(0xFF8FA5BB),
    fondo = Color(0xFF0B1622),
    tarjeta = Color(0xFF122231),
    cabecera = Color(0xFF0F1D2B),
    borde = Color(0xFF22374B),
    texto = Color(0xFFE6EDF5),
    suave = Color(0xFF9CB0C4),
    primario = Color(0xFFF28C38),
    primarioTexto = Color(0xFF1A0E03),
    enlace = Color(0xFF86BDF0),
    naranja = Color(0xFFF28C38),
    campo = Color(0xFF0F1D2B),
    okSuave = Color(0xFF123424),
    okTexto = Color(0xFF7FDCA6),
    ambarSuave = Color(0xFF3A2C10),
    ambarTexto = Color(0xFFF5C36B),
    rojoSuave = Color(0xFF3D1715),
    rojoTexto = Color(0xFFFF8A80),
    azulSuave = Color(0xFF16304A),
    azulTexto = Color(0xFF9CCAF5),
)

/** Cómo eligió verse la app: como el celular, siempre claro o siempre oscuro. */
enum class ModoTema(val nombre: String) { Sistema("Como el celular"), Claro("Claro"), Oscuro("Oscuro") }

private val LocalColores = staticCompositionLocalOf { Claro }

/** Los colores del tema actual. */
val colores: Colores
    @Composable @ReadOnlyComposable get() = LocalColores.current

@Composable
fun Tema(modo: ModoTema, contenido: @Composable () -> Unit) {
    val oscuro = when (modo) {
        ModoTema.Sistema -> isSystemInDarkTheme()
        ModoTema.Claro -> false
        ModoTema.Oscuro -> true
    }
    TemaFijo(if (oscuro) Oscuro else Claro, contenido)
}

@Composable
fun TemaFijo(c: Colores, contenido: @Composable () -> Unit) {
    val esquema = if (c.oscuro) {
        darkColorScheme(
            primary = c.primario, onPrimary = c.primarioTexto,
            background = c.fondo, onBackground = c.texto,
            surface = c.tarjeta, onSurface = c.texto, onSurfaceVariant = c.suave,
            outline = c.borde, error = c.rojoTexto,
        )
    } else {
        lightColorScheme(
            primary = c.primario, onPrimary = c.primarioTexto,
            background = c.fondo, onBackground = c.texto,
            surface = c.tarjeta, onSurface = c.texto, onSurfaceVariant = c.suave,
            outline = c.borde, error = c.rojoTexto,
        )
    }
    CompositionLocalProvider(LocalColores provides c) {
        MaterialTheme(colorScheme = esquema, content = contenido)
    }
}
