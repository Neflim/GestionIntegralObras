package io.github.neflim.gestionobras.modulos

import io.github.neflim.gestionobras.red.Api
import io.github.neflim.gestionobras.red.ErrorApi
import io.github.neflim.gestionobras.red.SesionEnMemoria
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Before
import org.junit.Test
import java.time.LocalDate
import java.time.LocalTime

/**
 * Maneja viandas, asistencia y pañol igual que la pantalla, contra la web de verdad con la base demo.
 * Se activa con API_PRUEBA (por ejemplo http://127.0.0.1:5280); si no está, se saltea.
 * CARGA DATOS: solo contra una base demo. Usa días de hace 45 días o más, que todavía estén libres,
 * para no pisar lo de hoy y para poder repetirla sobre la misma base.
 */
class ModulosContraLaWebTest {
    private val direccion: String? = System.getenv("API_PRUEBA")?.takeIf { it.isNotBlank() }
    /** El día que la prueba usa como «hoy». Se elige uno libre antes de cada prueba. */
    private var diaDePrueba: LocalDate = LocalDate.now().minusDays(45)

    /** Busca para atrás, desde hace 45 días, el primer día que cumpla [libre]. */
    private fun buscarDia(api: Api, libre: (LocalDate) -> Boolean): LocalDate {
        var d = LocalDate.now().minusDays(45)
        repeat(120) {
            if (libre(d)) return d
            d = d.minusDays(1)
        }
        throw AssertionError("No encontré un día libre en la base demo")
    }

    /** Hace todo en el momento, como si la pantalla esperara cada respuesta. Las confirmaciones se aceptan. */
    private inner class TareasDePrueba(usuario: String) : Tareas {
        val api: Api = Api(direccion!!, SesionEnMemoria())
        var error: String? = null
        var aviso: String? = null
        var confirmaciones = 0

        init {
            ingresar(api, usuario)
        }

        override fun <T> pedir(trabajo: (Api) -> T, listo: (T) -> Unit) {
            error = null
            try {
                listo(trabajo(api))
            } catch (e: ErrorApi) {
                error = e.message
            }
        }

        override fun avisar(texto: String) {
            aviso = texto
        }

        override fun mostrarError(texto: String) {
            error = texto
        }

        override fun confirmar(confirmacion: Confirmacion) {
            confirmaciones++
            confirmacion.accion()
        }

        override fun hoy(): LocalDate = diaDePrueba
        override fun ahora(): LocalTime = LocalTime.of(8, 0)
    }

    /** La contraseña puede ser la inicial o la que dejaron otras pruebas. La inicial se cambia, como en la app. */
    private fun ingresar(api: Api, usuario: String) {
        // Primero la más probable: cada intento fallido cuenta para el bloqueo de la web (5 en 15 minutos)
        val probadas = listOfNotNull(System.getenv("API_PRUEBA_CLAVE"), "Prueba-Api-2026", "Prueba-App-2026", "Admin123!").distinct()
        for (clave in probadas) {
            try {
                val s = api.ingresar(usuario, clave)
                if (s.usuario.debeCambiarClave) api.cambiarClave(clave, "Prueba-App-2026")
                return
            } catch (e: ErrorApi) {
                if (e.codigo != "clave_incorrecta") throw e
            }
        }
        throw AssertionError("No pude ingresar con «$usuario»")
    }

    @Before
    fun hayWeb() = assumeTrue("Sin API_PRUEBA: no hay una web para probar", direccion != null)

    @Test
    fun viandas() {
        val t = TareasDePrueba("viandas")
        diaDePrueba = buscarDia(t.api) { d -> t.api.conSesion("GET", "/api/viandas?fecha=$d&turno=Almuerzo", null).isNull("jornada") }
        val m = ModuloViandas(t)
        m.cargar()
        assertNull(t.error)
        assertEquals(diaDePrueba.toString(), m.dia!!.fecha)
        assertNull("Ese día no tendría que haber empezado", m.dia!!.jornada)

        m.iniciar()
        assertNull(t.error)
        val inicial = m.dia!!
        assertTrue(inicial.editable)
        assertTrue(inicial.entregas.size >= 3)
        assertTrue(t.aviso!!.contains("iniciado"))

        // Entregar con el botón rápido
        val primera = inicial.entregas.first { it.estado == "Pendiente" }
        m.entregar(primera)
        assertEquals("Entregada", m.dia!!.entregas.first { it.id == primera.id }.estado)

        // Problema sin nota: lo frena la app antes de mandar nada
        val segunda = m.dia!!.entregas.first { it.estado == "Pendiente" }
        m.marcar(segunda, "Incidencia", "   ")
        assertTrue(t.error!!.contains("nota"))
        assertEquals("Pendiente", m.dia!!.entregas.first { it.id == segunda.id }.estado)
        m.marcar(segunda, "Incidencia", "Llegó fría")
        assertNull(t.error)
        val conProblema = m.dia!!.entregas.first { it.id == segunda.id }
        assertEquals("Incidencia", conProblema.estado)
        assertEquals("Llegó fría", conProblema.observaciones)

        // Recibidas
        m.recibidas = "abc"
        m.guardarRecibidas()
        assertNotNull(t.error)
        m.recibidas = "25"
        m.guardarRecibidas()
        assertNull(t.error)
        assertEquals(25, m.dia!!.jornada!!.recibidas)

        // Filtro y búsqueda
        m.filtro = "Incidencia"
        assertEquals(listOf(segunda.id), m.visibles.map { it.id })
        m.filtro = null
        m.busqueda = segunda.trabajador.nombre.split(',').first()
        assertTrue(m.visibles.any { it.id == segunda.id })
        m.busqueda = ""

        // Marcar pendientes (pregunta antes) y cerrar
        m.marcarPendientes()
        assertEquals(1, t.confirmaciones)
        assertEquals(0, m.dia!!.totales.pendientes)
        m.cerrarDia()
        assertTrue(m.dia!!.jornada!!.cerrada)
        assertFalse(m.dia!!.editable)

        // Con el día cerrado, la web no deja cambiar y el mensaje llega a la pantalla
        m.marcar(primera, "NoCorresponde", null)
        assertNotNull(t.error)

        // No se puede ir a un día futuro
        m.moverDia(1)
        assertEquals(diaDePrueba, m.fecha)
    }

    @Test
    fun asistencia() {
        val t = TareasDePrueba("personal")
        diaDePrueba = buscarDia(t.api) { d ->
            t.api.conSesion("GET", "/api/asistencia?fecha=$d", null).run { getJSONArray("registros").length() == 0 && getJSONArray("sinCargar").length() >= 3 }
        }
        val m = ModuloAsistencia(t)
        m.cargar()
        assertNull(t.error)
        val faltan = m.dia!!.sinCargar
        assertTrue("Ese día tendría que haber gente sin cargar", faltan.size >= 3)

        // Presente rápido: el día de prueba cuenta como «hoy», va con la hora del celular
        m.presente(faltan[0])
        assertNull(t.error)
        val r0 = m.dia!!.registros.first { it.trabajador.id == faltan[0].id }
        assertEquals("Presente", r0.estado)
        assertEquals("08:00", r0.entrada)

        // Ausente: sin hora
        m.abrirEntrada(faltan[1])
        m.estado = "Ausente"
        m.hora = "99:99" // se ignora: ausente va sin hora
        m.guardarEntrada()
        assertNull(t.error)
        val r1 = m.dia!!.registros.first { it.trabajador.id == faltan[1].id }
        assertEquals("Ausente", r1.estado)
        assertNull(r1.entrada)
        assertFalse(r1.faltaSalida)

        // Tardanza con hora mal escrita: la app la frena
        m.abrirEntrada(faltan[2])
        m.estado = "Tardanza"
        m.hora = "9"
        m.guardarEntrada()
        assertTrue(t.error!!.contains("hora"))
        m.hora = "9:20"
        m.guardarEntrada()
        assertNull(t.error)
        assertEquals("09:20", m.dia!!.registros.first { it.trabajador.id == faltan[2].id }.entrada)

        // Salida antes de la entrada: el mensaje de la web llega a la pantalla
        m.abrirSalida(r0)
        m.hora = "07:00"
        m.guardarSalida()
        assertNotNull(t.error)
        m.hora = "17:05"
        m.guardarSalida()
        assertNull(t.error)
        assertEquals("17:05", m.dia!!.registros.first { it.id == r0.id }.salida)

        // Presentes a todos (pregunta antes)
        val quedan = m.dia!!.sinCargar.size
        m.presentesTodos()
        assertEquals(1, t.confirmaciones)
        assertTrue(t.aviso!!.contains("$quedan"))
        assertEquals(emptyList<Any>(), m.dia!!.sinCargar)
    }

    @Test
    fun panol() {
        val t = TareasDePrueba("panol")
        var volvio = false
        val m = ModuloPanol(t) { volvio = true }
        m.cargar()
        assertNull(t.error)
        assertTrue(m.lista!!.puedeEditar)

        var listo = false
        m.empezarEntrega { listo = true }
        assertTrue(listo)
        val h = m.opciones!!.herramientas.first { it.disponible >= 2 }
        val quien = m.opciones!!.trabajadores.first()

        // Sin herramienta: la app la frena
        m.registrarEntrega()
        assertTrue(t.error!!.contains("herramienta"))

        m.elegirHerramienta(h)
        m.elegirTrabajador(quien)
        m.elegirObra(m.opciones!!.obras.firstOrNull())
        m.cambiarCantidad(+5, h.disponible) // no pasa de lo disponible
        assertEquals(minOf(6, h.disponible), m.cantidad)
        m.cantidad = 2
        m.nota = "Prueba desde la app"
        m.registrarEntrega()
        assertNull(t.error)
        assertTrue(volvio)
        val nueva = m.lista!!.entregas.first { it.herramientaNombre == h.nombre && it.observaciones == "Prueba desde la app" }
        assertEquals(2, nueva.pendiente)

        // Devuelve una dañada: queda devuelta en parte
        m.abrirDevolucion(nueva)
        assertEquals(2, m.cantidad)
        m.cantidad = 1
        m.estadoDevolucion = "Danada"
        m.guardarDevolucion()
        assertNull(t.error)
        val parcial = m.lista!!.entregas.first { it.id == nueva.id }
        assertEquals(1, parcial.pendiente)
        assertEquals("DevueltaParcial", parcial.estado)

        // Devuelve la otra y desaparece de «sin devolver»
        m.abrirDevolucion(parcial)
        m.guardarDevolucion()
        assertNull(t.error)
        assertFalse(m.lista!!.entregas.any { it.id == nueva.id })
        m.cambiarVista(true)
        assertTrue(m.lista!!.entregas.any { it.id == nueva.id })
    }

    @Test
    fun supervisorSoloMira() {
        val t = TareasDePrueba("supervisor")
        val v = ModuloViandas(t)
        v.cargar()
        assertFalse(v.dia!!.puedeEditar)
        v.iniciar() // aunque se llamara, la web lo rechaza
        assertNotNull(t.error)
        val p = ModuloPanol(t) {}
        p.cargar()
        assertFalse(p.lista!!.puedeEditar)
        var abrio = false
        p.empezarEntrega { abrio = true }
        assertFalse(abrio)
        assertNotNull(t.error)
    }
}
