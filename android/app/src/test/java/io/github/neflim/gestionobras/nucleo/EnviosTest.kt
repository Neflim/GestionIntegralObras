package io.github.neflim.gestionobras.nucleo

import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class EnviosTest {
    private val ejemplos = JSONObject(javaClass.getResource("/ejemplos-api.json")!!.readText())

    private fun envio(n: Int, ruta: String, cuerpo: JSONObject, vista: String = "v", usuario: String = "ana", extra: JSONObject? = null) =
        Envio("id-$n", "POST", ruta, cuerpo.toString(), "envío $n", vista, extra?.toString(), 1_000L * n, usuario)

    // ---------- Lista de pendientes ----------

    @Test
    fun laListaSeGuardaYSeVuelveALeerIgual() {
        val almacen = TextoEnMemoria()
        val cola = ColaEnvios(almacen)
        cola.agregar(envio(1, "/a", JSONObject().put("x", 1), extra = JSONObject().put("nombre", "Núñez")))
        cola.agregar(envio(2, "/b", JSONObject()))
        cola.rechazar("id-2", "El día está cerrado.")

        // Como si se cerrara la app y se volviera a abrir
        val otra = ColaEnvios(almacen)
        assertEquals(cola.todos(), otra.todos())
        assertEquals(listOf("id-1"), otra.pendientes().map { it.id })
        assertEquals("Núñez", otra.todos()[0].extraJson().getString("nombre"))
        assertEquals("El día está cerrado.", otra.todos()[1].rechazo)
    }

    @Test
    fun ordenRechazoReintentoYUsuarios() {
        val cola = ColaEnvios(TextoEnMemoria())
        var avisos = 0
        cola.alCambiar { avisos++ }
        for (n in 1..3) cola.agregar(envio(n, "/r$n", JSONObject(), usuario = if (n == 3) "otro" else "ana"))
        assertEquals(listOf("id-1", "id-2"), cola.pendientesDe("ana").map { it.id })
        cola.rechazar("id-1", "no")
        assertEquals(listOf("id-2"), cola.pendientesDe("ana").map { it.id })
        cola.reintentar("id-1")
        assertEquals("Reintentar no lo manda al final", listOf("id-1", "id-2"), cola.pendientesDe("ana").map { it.id })
        cola.quitarDe("ana")
        assertEquals(listOf("id-3"), cola.todos().map { it.id })
        assertEquals(6, avisos)
    }

    @Test
    fun archivoDanadoNoRompeLaApp() {
        assertTrue(ColaEnvios(TextoEnMemoria("esto no es JSON")).todos().isEmpty())
    }

    // ---------- Cambios a la vista ----------

    @Test
    fun viandasSinEnviarYTotalesComoLaWeb() {
        val dia = leerViandasDia(ejemplos.getJSONObject("viandas"))
        val pendiente = dia.entregas.first { it.estado == "Pendiente" }
        val entregada = dia.entregas.first { it.estado == "Entregada" }
        val j = dia.jornada!!
        val envios = listOf(
            envio(1, "/api/viandas/entregas/${pendiente.id}", JSONObject().put("estado", "Entregada").put("hora", "12:40").put("observaciones", JSONObject.NULL)),
            envio(2, "/api/viandas/entregas/${entregada.id}", JSONObject().put("estado", "Incidencia").put("observaciones", "Fría")),
            envio(3, "/api/viandas/jornadas/${j.id}/recibidas", JSONObject().put("recibidas", 2)),
        )
        val d = superponerViandas(dia, envios)
        val p = d.entregas.first { it.id == pendiente.id }
        assertEquals("Entregada", p.estado)
        assertEquals("12:40", p.hora)
        assertTrue(p.sinEnviar)
        val e = d.entregas.first { it.id == entregada.id }
        assertEquals("Incidencia", e.estado)
        assertNull(e.hora)
        assertEquals("Fría", e.observaciones)
        // Misma cuenta que la web (ViandasRepository.SqlRecalcular): sobran o faltan según las recibidas
        val entregadas = d.entregas.count { it.estado == "Entregada" }
        assertEquals(entregadas, d.totales.entregadas)
        assertEquals(entregadas, d.jornada!!.entregadas)
        assertEquals(2, d.jornada!!.recibidas)
        assertEquals(maxOf(0, entregadas - 2), d.jornada!!.faltantes)
        assertEquals(maxOf(0, 2 - entregadas), d.jornada!!.sobrantes)
        assertTrue(d.jornada!!.sinEnviar)
        assertEquals(dia.entregas.count { it.estado == "Pendiente" } - 1, d.totales.pendientes)

        val todas = superponerViandas(d, listOf(envio(4, "/api/viandas/jornadas/${j.id}/marcar-pendientes", JSONObject().put("hora", "13:00"))))
        assertEquals(0, todas.totales.pendientes)
        assertTrue(todas.entregas.filter { it.hora == "13:00" }.all { it.sinEnviar })

        val cerrado = superponerViandas(dia, listOf(envio(5, "/api/viandas/jornadas/${j.id}/cerrar", JSONObject())))
        assertTrue(cerrado.jornada!!.cerrada)
        assertFalse("Cerrado sin enviar ya no deja cambiar", cerrado.editable)
    }

    @Test
    fun asistenciaSinEnviar() {
        val base = leerAsistenciaDia(ejemplos.getJSONObject("asistencia"))
        val t1 = Trabajador(101, "Uno, Juan", "LEG-101", "Obra")
        val t2 = Trabajador(102, "Dos, Ana", "LEG-102", "Obra")
        val t3 = Trabajador(103, "Tres, Luis", "LEG-103", "Obra")
        val dia = base.copy(sinCargar = listOf(t1, t2, t3))
        val conSalida = base.registros.first { it.faltaSalida }
        val envios = listOf(
            envio(1, "/api/asistencia/entradas", JSONObject().put("trabajadorId", 101).put("estado", "Tardanza").put("hora", "09:10")),
            envio(2, "/api/asistencia/entradas", JSONObject().put("trabajadorId", 102).put("estado", "Ausente").put("hora", JSONObject.NULL)),
            envio(3, "/api/asistencia/${conSalida.id}/salida", JSONObject().put("hora", "17:00")),
        )
        val d = superponerAsistencia(dia, envios)
        assertEquals(listOf(t3), d.sinCargar)
        val r1 = d.registros.first { it.trabajador.id == 101 }
        assertEquals("09:10", r1.entrada)
        assertTrue(r1.sinEnviar && r1.id < 0)
        assertFalse("Sin la entrada en la web no se puede marcar la salida", r1.salidaPosible)
        assertNull(d.registros.first { it.trabajador.id == 102 }.entrada)
        assertEquals("17:00", d.registros.first { it.id == conSalida.id }.salida)

        val todos = superponerAsistencia(d, listOf(envio(4, "/api/asistencia/presentes", JSONObject().put("hora", "08:30"))))
        assertTrue(todos.sinCargar.isEmpty())
        assertEquals("08:30", todos.registros.first { it.trabajador.id == 103 }.entrada)
    }

    @Test
    fun panolSinEnviar() {
        val lista = leerPanolLista(ejemplos.getJSONObject("panol"))
        val opciones = leerOpcionesPanol(ejemplos.getJSONObject("opciones"))
        val h = opciones.herramientas.first()
        val e = lista.entregas.first()
        val envios = listOf(
            envio(
                1, "/api/panol/entregas",
                JSONObject().put("herramientaId", h.id).put("trabajadorId", 7).put("cantidad", 1).put("estadoInicial", "Buen estado"),
                extra = JSONObject().put("herramientaCodigo", h.codigo).put("herramientaNombre", h.nombre).put("trabajadorNombre", "Ana").put("obra", JSONObject.NULL),
            ),
            envio(2, "/api/panol/entregas/${e.id}/devolucion", JSONObject().put("cantidad", e.pendiente).put("estado", "Danada")),
        )
        val l = superponerPanol(lista, envios)
        val nueva = l.entregas.first()
        assertTrue(nueva.id < 0 && nueva.sinEnviar)
        assertEquals(h.nombre, nueva.herramientaNombre)
        assertEquals("Ana", nueva.trabajador.nombre)
        val devuelta = l.entregas.first { it.id == e.id }
        assertEquals(0, devuelta.pendiente)
        assertEquals("Danada", devuelta.estado)

        val o = superponerOpciones(opciones, envios)
        assertEquals(h.disponible - 1, o.herramientas.firstOrNull { it.id == h.id }?.disponible ?: 0)

        val parcial = superponerPanol(
            lista.copy(entregas = listOf(e.copy(cantidad = 3, pendiente = 3, estado = "Pendiente"))),
            listOf(envio(3, "/api/panol/entregas/${e.id}/devolucion", JSONObject().put("cantidad", 1).put("estado", "Danada"))),
        )
        assertEquals("Como la web: mientras falte algo, devuelta en parte", "DevueltaParcial", parcial.entregas[0].estado)
    }
}
