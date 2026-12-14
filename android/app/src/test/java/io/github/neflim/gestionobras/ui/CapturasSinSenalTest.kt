package io.github.neflim.gestionobras.ui

import android.os.Looper
import androidx.compose.ui.test.junit4.createComposeRule
import com.github.takahirom.roborazzi.captureScreenRoboImage
import io.github.neflim.gestionobras.Modulo
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.Pantalla
import io.github.neflim.gestionobras.nucleo.ColaEnvios
import io.github.neflim.gestionobras.nucleo.GuardadosEnMemoria
import io.github.neflim.gestionobras.nucleo.TextoEnMemoria
import io.github.neflim.gestionobras.red.Api
import io.github.neflim.gestionobras.red.ErrorApi
import io.github.neflim.gestionobras.red.SesionEnMemoria
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import java.net.ServerSocket

/**
 * La app completa (ViewModel y pantallas) perdiendo la señal y recuperándola, contra la web real con la base demo.
 * Necesita la web corriendo: API_PRUEBA=http://127.0.0.1:5280 ./gradlew testPruebaDebugUnitTest -Pcapturas
 */
@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [35], qualifiers = "w393dp-h852dp-xxhdpi")
class CapturasSinSenalTest {
    @get:Rule
    val compose = createComposeRule()

    private val direccion: String? = System.getenv("API_PRUEBA")?.takeIf { it.isNotBlank() }
    private val sinNadie = "http://127.0.0.1:" + ServerSocket(0).use { it.localPort }
    private lateinit var vm: ObrasViewModel
    private val cola = ColaEnvios(TextoEnMemoria())

    @Before
    fun preparar() {
        assumeTrue(System.getProperty("capturas") == "true" && direccion != null)
        val guarda = SesionEnMemoria()
        val api = Api(direccion!!, guarda)
        val claves = listOfNotNull(System.getenv("API_PRUEBA_CLAVE"), "Prueba-Api-2026", "Prueba-App-2026", "Admin123!").distinct()
        val sesion = claves.firstNotNullOf { clave ->
            try {
                api.ingresar("viandas", clave).let { if (it.usuario.debeCambiarClave) api.cambiarClave(clave, "Prueba-App-2026") else it }
            } catch (e: ErrorApi) {
                if (e.codigo != "clave_incorrecta") throw e
                null
            }
        }
        ObrasViewModel.guardaParaPruebas = guarda
        ObrasViewModel.colaParaPruebas = cola
        ObrasViewModel.guardadosParaPruebas = GuardadosEnMemoria()
        vm = ObrasViewModel(RuntimeEnvironment.getApplication())
        vm.mostrarParaCaptura(Pantalla.Inicio, sesion.usuario, direccion)
    }

    @After
    fun limpiar() {
        ObrasViewModel.guardaParaPruebas = null
        ObrasViewModel.colaParaPruebas = null
        ObrasViewModel.guardadosParaPruebas = null
    }

    private fun esperar() {
        repeat(600) {
            shadowOf(Looper.getMainLooper()).idle()
            if (!vm.ocupado && !vm.enviando) {
                compose.waitForIdle()
                return
            }
            Thread.sleep(25)
        }
        throw AssertionError("La web no respondió")
    }

    private fun foto(nombre: String) {
        compose.waitForIdle()
        captureScreenRoboImage("build/capturas/$nombre.png")
    }

    @Test
    fun viandasSinSenalYDespuesConSenal() {
        compose.setContent { TemaFijo(Claro) { App(vm) } }
        vm.abrir(Modulo.Viandas)
        esperar()
        // Si hoy no empezó, se inicia con señal (iniciar necesita la web)
        if (vm.viandas.dia?.jornada == null) {
            vm.viandas.iniciar()
            esperar()
            esperar()
        }
        val pendiente = vm.viandas.dia!!.entregas.firstOrNull { it.estado == "Pendiente" }
        assumeTrue("Hoy no quedan viandas pendientes en la base demo", pendiente != null)

        // Se corta la señal
        vm.cambiarDireccionParaPrueba(sinNadie)
        vm.recargar()
        esperar()
        assertNotNull("Muestra lo guardado y desde cuándo", vm.sinSenalDesde)
        vm.viandas.entregar(pendiente!!)
        esperar()
        assertEquals(1, cola.pendientes().size)
        assertEquals(1, vm.cantidadSinEnviar)
        assertEquals("Sin cartel verde: todavía no llegó a la web", null, vm.aviso)
        val vista = vm.viandas.dia!!.entregas.first { it.id == pendiente.id }
        assertEquals("Entregada", vista.estado)
        assertTrue(vista.sinEnviar)
        vm.viandas.busqueda = pendiente.trabajador.nombre
        foto("10-viandas-sin-senal")
        vm.viandas.busqueda = ""

        // Salir con algo sin enviar pregunta antes
        vm.salir()
        assertNotNull(vm.confirmacion)
        vm.responderConfirmacion(false)
        assertEquals(Pantalla.Viandas, vm.pantalla)

        vm.irAPendientes()
        foto("10-pendientes")

        // Vuelve la señal
        vm.cambiarDireccionParaPrueba(direccion!!)
        vm.enviarAhora()
        esperar()
        esperar()
        assertTrue(cola.todos().isEmpty())
        assertEquals(0, vm.cantidadSinEnviar)
        assertTrue(vm.aviso!!.contains("Se enviaron 1"))
        foto("10-pendientes-enviado")
        vm.volver()
        esperar()
        val enLaWeb = vm.viandas.dia!!.entregas.first { it.id == pendiente.id }
        assertEquals("Entregada", enLaWeb.estado)
        assertTrue(!enLaWeb.sinEnviar)
    }
}
