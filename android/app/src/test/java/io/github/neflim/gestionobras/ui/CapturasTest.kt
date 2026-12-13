package io.github.neflim.gestionobras.ui

import com.github.takahirom.roborazzi.captureRoboImage
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.Pantalla
import io.github.neflim.gestionobras.nucleo.Permisos
import io.github.neflim.gestionobras.nucleo.Usuario
import org.junit.Assume.assumeTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode

/**
 * Saca capturas de las pantallas en la PC, sin emulador, para revisar el diseño.
 * Solo corre con: ./gradlew testPruebaDebugUnitTest -Pcapturas  (quedan en app/build/capturas/)
 * Los nombres y usuarios son inventados.
 */
@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [35], qualifiers = "w393dp-h852dp-xxhdpi")
class CapturasTest {
    private val todos = Permisos(true, true, true, true, true, true)
    private val admin = Usuario(1, "Carlos Méndez", "admin", "Administrador", false, todos)
    private val supervisor = Usuario(6, "Rubén Ejemplo", "supervisor", "Supervisor", false, Permisos(true, false, true, false, true, false))
    private val nuevo = admin.copy(debeCambiarClave = true)
    private val servidor = "http://192.168.0.10:5280"

    @Before
    fun soloSiSePidieron() = assumeTrue(System.getProperty("capturas") == "true")

    private fun captura(nombre: String, colores: Colores, preparar: ObrasViewModel.() -> Unit) {
        val vm = ObrasViewModel(RuntimeEnvironment.getApplication())
        vm.preparar()
        captureRoboImage("build/capturas/$nombre.png") { TemaFijo(colores) { App(vm) } }
    }

    @Test
    fun servidor() {
        captura("1-servidor", Claro) { mostrarParaCaptura(Pantalla.Servidor, null, null); campoDireccion = "192.168.0.10:5280" }
    }

    @Test
    fun ingreso() {
        captura("2-ingreso", Claro) { mostrarParaCaptura(Pantalla.Ingreso, null, servidor); campoUsuario = "viandas"; campoClave = "secreta" }
        captura("2-ingreso-oscuro", Oscuro) {
            mostrarParaCaptura(Pantalla.Ingreso, null, servidor, conError = "Usuario o contraseña incorrectos.")
            campoUsuario = "viandas"
        }
    }

    @Test
    fun cambiarClave() {
        captura("3-cambiar-clave", Claro) { mostrarParaCaptura(Pantalla.CambiarClave, nuevo, servidor); claveActual = "Admin123!" }
    }

    @Test
    fun inicio() {
        captura("4-inicio-admin", Claro) { mostrarParaCaptura(Pantalla.Inicio, admin, servidor) }
        captura("4-inicio-admin-oscuro", Oscuro) { mostrarParaCaptura(Pantalla.Inicio, admin, servidor) }
        captura("4-inicio-supervisor-sin-senal", Claro) { mostrarParaCaptura(Pantalla.Inicio, supervisor, servidor, sinSenal = true) }
    }

    @Test
    fun ajustes() {
        captura("5-ajustes", Claro) { mostrarParaCaptura(Pantalla.Ajustes, admin, servidor) }
        captura("5-ajustes-oscuro", Oscuro) { mostrarParaCaptura(Pantalla.Ajustes, admin, servidor) }
    }
}
