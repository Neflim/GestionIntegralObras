package io.github.neflim.gestionobras.nucleo

import io.github.neflim.gestionobras.modulos.horaValida
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** Lee respuestas reales de la API (base demo, nombres inventados) guardadas en ejemplos-api.json. */
class DatosTest {
    private val ejemplos = JSONObject(javaClass.getResource("/ejemplos-api.json")!!.readText())

    @Test
    fun viandas() {
        val d = leerViandasDia(ejemplos.getJSONObject("viandas"))
        assertEquals("Almuerzo", d.turno)
        assertEquals(listOf("Desayuno", "Almuerzo", "Merienda", "Cena"), d.turnos)
        assertTrue(d.puedeEditar)
        assertTrue(d.editable)
        val j = d.jornada!!
        assertEquals(10, j.recibidas)
        assertFalse(j.cerrada)
        val problema = d.entregas.first { it.estado == "Incidencia" }
        assertEquals("Llegó fría", problema.observaciones)
        assertNull("null de JSON tiene que ser null, no el texto \"null\"", d.entregas.first { it.estado == "Pendiente" }.observaciones)
        assertNull(d.entregas.first { it.estado == "Pendiente" }.hora)
        assertEquals("LEG-002", problema.trabajador.legajo)
    }

    @Test
    fun viandasSinEmpezarOCerradas() {
        val js = JSONObject(ejemplos.getJSONObject("viandas").toString()).put("jornada", JSONObject.NULL)
        assertFalse(leerViandasDia(js).editable)
        val cerrada = JSONObject(ejemplos.getJSONObject("viandas").toString())
        cerrada.getJSONObject("jornada").put("cerrada", true)
        assertFalse(leerViandasDia(cerrada).editable)
        val supervisor = JSONObject(ejemplos.getJSONObject("viandas").toString()).put("puedeEditar", false)
        assertFalse(leerViandasDia(supervisor).editable)
    }

    @Test
    fun asistencia() {
        val d = leerAsistenciaDia(ejemplos.getJSONObject("asistencia"))
        assertEquals(listOf("Presente", "Tardanza", "Ausente", "Justificado"), d.estados)
        val r = d.registros.first()
        assertEquals("06:55", r.entrada)
        assertNull(r.salida)
        assertTrue(r.faltaSalida)
        assertFalse(r.copy(estado = "Ausente", entrada = null).faltaSalida)
        assertFalse(r.copy(salida = "17:00").faltaSalida)
    }

    @Test
    fun panol() {
        val l = leerPanolLista(ejemplos.getJSONObject("panol"))
        assertTrue(l.puedeEditar)
        val e = l.entregas.first()
        assertEquals("HER-002", e.herramientaCodigo)
        assertEquals(1, e.pendiente)
        assertEquals("", e.trabajador.legajo)
        val o = leerOpcionesPanol(ejemplos.getJSONObject("opciones"))
        assertTrue(o.herramientas.all { it.disponible > 0 })
        assertTrue(o.trabajadores.isNotEmpty() && o.obras.isNotEmpty())
    }

    @Test
    fun busquedaSinAcentosYPorPalabras() {
        assertTrue(coincide("", "lo que sea"))
        assertTrue(coincide("nunez", "Núñez, Ramón", "LEG-010"))
        assertTrue(coincide("RAMON leg-010", "Núñez, Ramón", "LEG-010"))
        assertFalse(coincide("ramon leg-011", "Núñez, Ramón", "LEG-010"))
        assertTrue(coincide("amoladora", "HER-003", "Amoladora Angular 4 1/2\""))
    }

    @Test
    fun horas() {
        assertEquals("08:05", horaValida("8:05"))
        assertEquals("08:05", horaValida(" 08:05 "))
        assertEquals("17:30", horaValida("1730"))
        assertNull(horaValida("25:00"))
        assertNull(horaValida("8:5"))
        assertNull(horaValida("ocho"))
        assertNull(horaValida(""))
    }

    @Test
    fun etiquetasComoLaWeb() {
        assertEquals("No le corresponde", Etiquetas.vianda("NoCorresponde"))
        assertEquals("Problema", Etiquetas.vianda("Incidencia"))
        assertEquals("Dañada", Etiquetas.devolucion("Danada"))
        assertEquals("Devuelta en parte", Etiquetas.entregaHerramienta("DevueltaParcial"))
    }
}
