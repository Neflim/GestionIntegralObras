package io.github.neflim.gestionobras.ui

import android.os.Looper
import androidx.compose.ui.test.junit4.createComposeRule
import com.github.takahirom.roborazzi.captureScreenRoboImage
import io.github.neflim.gestionobras.Modulo
import io.github.neflim.gestionobras.ObrasViewModel
import io.github.neflim.gestionobras.Pantalla
import io.github.neflim.gestionobras.modulos.Eleccion
import io.github.neflim.gestionobras.red.Api
import io.github.neflim.gestionobras.red.ErrorApi
import io.github.neflim.gestionobras.red.SesionEnMemoria
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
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

/**
 * Capturas de viandas, asistencia y pañol con datos reales de la web (base demo, nombres inventados).
 * Necesita la web corriendo: API_PRUEBA=http://127.0.0.1:5280 ./gradlew testPruebaDebugUnitTest -Pcapturas
 * Maneja el ViewModel completo, como si alguien tocara la pantalla.
 */
@RunWith(RobolectricTestRunner::class)
@GraphicsMode(GraphicsMode.Mode.NATIVE)
@Config(sdk = [35], qualifiers = "w393dp-h852dp-xxhdpi")
class CapturasModulosTest {
    @get:Rule
    val compose = createComposeRule()

    private val direccion: String? = System.getenv("API_PRUEBA")?.takeIf { it.isNotBlank() }
    private lateinit var vm: ObrasViewModel

    @Before
    fun preparar() {
        assumeTrue(System.getProperty("capturas") == "true" && direccion != null)
        val guarda = SesionEnMemoria()
        val api = Api(direccion!!, guarda)
        val claves = listOfNotNull(System.getenv("API_PRUEBA_CLAVE"), "Prueba-Api-2026", "Prueba-App-2026", "Admin123!").distinct()
        val sesion = claves.firstNotNullOf { clave ->
            try {
                api.ingresar("admin", clave).let { if (it.usuario.debeCambiarClave) api.cambiarClave(clave, "Prueba-App-2026") else it }
            } catch (e: ErrorApi) {
                if (e.codigo != "clave_incorrecta") throw e
                null
            }
        }
        ObrasViewModel.guardaParaPruebas = guarda
        vm = ObrasViewModel(RuntimeEnvironment.getApplication())
        vm.mostrarParaCaptura(Pantalla.Inicio, sesion.usuario, direccion)
    }

    @After
    fun limpiar() {
        ObrasViewModel.guardaParaPruebas = null
    }

    /** Espera a que vuelva la respuesta de la web (llega por otro hilo). */
    private fun esperar() {
        repeat(400) {
            shadowOf(Looper.getMainLooper()).idle()
            if (!vm.ocupado) {
                compose.waitForIdle()
                return
            }
            Thread.sleep(25)
        }
        throw AssertionError("La web no respondió")
    }

    private fun mostrar(colores: Colores) {
        compose.setContent { TemaFijo(colores) { App(vm) } }
        compose.waitForIdle()
    }

    private fun foto(nombre: String) {
        compose.waitForIdle()
        captureScreenRoboImage("build/capturas/$nombre.png")
    }

    @Test
    fun viandas() {
        mostrar(Claro)
        vm.abrir(Modulo.Viandas)
        esperar()
        assertNull(vm.error)
        assertEquals(Pantalla.Viandas, vm.pantalla)
        foto("6-viandas")
        // Tocar una vianda abre el diálogo para cambiar el estado
        vm.viandas.abrir(vm.viandas.dia!!.entregas.first())
        foto("6-viandas-dialogo")
    }

    @Test
    fun viandasOscuroYConfirmacion() {
        mostrar(Oscuro)
        vm.abrir(Modulo.Viandas)
        esperar()
        vm.viandas.cerrarDia() // pregunta antes; la captura muestra la pregunta (no se confirma)
        assertNotNull(vm.confirmacion)
        foto("6-viandas-oscuro-confirmar")
        vm.responderConfirmacion(false)
    }

    @Test
    fun viandasSinEmpezar() {
        mostrar(Claro)
        vm.abrir(Modulo.Viandas)
        esperar()
        // Para atrás hasta un día que todavía no empezó
        var vueltas = 0
        while (vm.viandas.dia?.jornada != null && vueltas++ < 90) {
            vm.viandas.moverDia(-1)
            esperar()
        }
        foto("6-viandas-sin-empezar")
    }

    @Test
    fun asistencia() {
        mostrar(Claro)
        vm.abrir(Modulo.Asistencia)
        esperar()
        vm.asistencia.moverDia(-46) // un día sin cargar en la base demo
        esperar()
        assertNull(vm.error)
        foto("7-asistencia")
        vm.asistencia.abrirEntrada(vm.asistencia.dia!!.sinCargar.first())
        vm.asistencia.estado = "Tardanza"
        vm.asistencia.hora = "09:20"
        foto("7-asistencia-dialogo")
    }

    @Test
    fun asistenciaOscuro() {
        mostrar(Oscuro)
        vm.abrir(Modulo.Asistencia)
        esperar()
        foto("7-asistencia-oscuro")
    }

    @Test
    fun panol() {
        mostrar(Claro)
        vm.abrir(Modulo.Panol)
        esperar()
        assertNull(vm.error)
        foto("8-panol")
        vm.panol.abrirDevolucion(vm.panol.lista!!.entregas.first { it.pendiente > 0 })
        foto("8-panol-devolucion")
    }

    @Test
    fun nuevaEntrega() {
        mostrar(Claro)
        vm.abrir(Modulo.Panol)
        esperar()
        vm.irANuevaEntrega()
        esperar()
        assertEquals(Pantalla.NuevaEntrega, vm.pantalla)
        val m = vm.panol
        m.elegirHerramienta(m.opciones!!.herramientas.first { it.disponible >= 2 })
        m.elegirTrabajador(m.opciones!!.trabajadores.first())
        m.cantidad = 2
        foto("9-nueva-entrega")
        m.elegir(Eleccion.Trabajador)
        foto("9-elegir-trabajador")
    }
}
