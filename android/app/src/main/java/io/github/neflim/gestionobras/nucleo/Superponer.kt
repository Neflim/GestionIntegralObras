package io.github.neflim.gestionobras.nucleo

import org.json.JSONObject
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

// Mientras un cambio no llega a la web, la pantalla lo muestra igual, encima de lo último que mandó la web,
// marcado «sin enviar». Cuando se envía, la pantalla vuelve a pedir los datos y queda lo que guardó la web.

private val RutaEntregaVianda = Regex("^/api/viandas/entregas/(\\d+)$")
private val RutaMarcarPendientes = Regex("^/api/viandas/jornadas/(\\d+)/marcar-pendientes$")
private val RutaRecibidas = Regex("^/api/viandas/jornadas/(\\d+)/recibidas$")
private val RutaCerrar = Regex("^/api/viandas/jornadas/(\\d+)/cerrar$")
private val RutaSalida = Regex("^/api/asistencia/(\\d+)/salida$")
private val RutaDevolucion = Regex("^/api/panol/entregas/(\\d+)/devolucion$")

private fun JSONObject.textoONull(clave: String) = if (isNull(clave)) null else optString(clave).takeIf { it.isNotEmpty() }

/** Viandas de un día y turno, con los cambios sin enviar a la vista. Los totales se recalculan como en la web. */
fun superponerViandas(dia: ViandasDia, envios: List<Envio>): ViandasDia {
    if (envios.isEmpty()) return dia
    var entregas = dia.entregas
    var jornada = dia.jornada
    for (e in envios) {
        val c = e.cuerpoJson()
        RutaEntregaVianda.find(e.ruta)?.let { m ->
            val id = m.groupValues[1].toInt()
            entregas = entregas.map {
                if (it.id != id) it
                else {
                    val estado = c.getString("estado")
                    it.copy(
                        estado = estado,
                        hora = if (estado == "Entregada") (if (it.estado == "Entregada") it.hora else c.textoONull("hora")) else null,
                        observaciones = c.textoONull("observaciones"),
                        sinEnviar = true,
                    )
                }
            }
        }
        if (RutaMarcarPendientes.matches(e.ruta)) {
            val hora = c.textoONull("hora")
            entregas = entregas.map { if (it.estado == "Pendiente") it.copy(estado = "Entregada", hora = hora, sinEnviar = true) else it }
        }
        if (RutaRecibidas.matches(e.ruta)) jornada = jornada?.copy(recibidas = c.getInt("recibidas"), sinEnviar = true)
        if (RutaCerrar.matches(e.ruta)) jornada = jornada?.copy(cerrada = true, sinEnviar = true)
    }
    val entregadas = entregas.count { it.estado == "Entregada" }
    jornada = jornada?.let {
        // Misma cuenta que la web (ViandasRepository.SqlRecalcular)
        it.copy(
            entregadas = entregadas,
            sobrantes = maxOf(0, it.recibidas - entregadas),
            faltantes = maxOf(0, entregadas - it.recibidas),
        )
    }
    return dia.copy(
        jornada = jornada,
        entregas = entregas,
        totales = TotalesViandas(
            pendientes = entregas.count { it.estado == "Pendiente" },
            entregadas = entregadas,
            noCorresponde = entregas.count { it.estado == "NoCorresponde" },
            incidencias = entregas.count { it.estado == "Incidencia" },
        ),
    )
}

/** Asistencia de un día, con las entradas, presentes y salidas sin enviar a la vista. */
fun superponerAsistencia(dia: AsistenciaDia, envios: List<Envio>): AsistenciaDia {
    if (envios.isEmpty()) return dia
    var registros = dia.registros
    var sinCargar = dia.sinCargar
    var temporal = -1
    fun nuevo(t: Trabajador, estado: String, hora: String?, nota: String?) = RegistroAsistencia(
        id = temporal--,
        trabajador = t,
        estado = estado,
        entrada = if (estado == "Presente" || estado == "Tardanza") hora else null,
        salida = null,
        observaciones = nota,
        sinEnviar = true,
    )
    for (e in envios) {
        val c = e.cuerpoJson()
        when {
            e.ruta == "/api/asistencia/entradas" -> {
                val t = sinCargar.firstOrNull { it.id == c.getInt("trabajadorId") } ?: continue
                sinCargar = sinCargar - t
                registros = registros + nuevo(t, c.getString("estado"), c.textoONull("hora"), c.textoONull("observaciones"))
            }
            e.ruta == "/api/asistencia/presentes" -> {
                val hora = c.textoONull("hora")
                registros = registros + sinCargar.map { nuevo(it, "Presente", hora, null) }
                sinCargar = emptyList()
            }
            else -> RutaSalida.find(e.ruta)?.let { m ->
                val id = m.groupValues[1].toInt()
                registros = registros.map {
                    if (it.id == id) it.copy(salida = c.textoONull("hora"), observaciones = c.textoONull("observaciones") ?: it.observaciones, sinEnviar = true)
                    else it
                }
            }
        }
    }
    return dia.copy(registros = registros, sinCargar = sinCargar)
}

private val FormatoFechaHora = SimpleDateFormat("yyyy-MM-dd HH:mm", Locale.ROOT)

/** Entregas de pañol, con las devoluciones y entregas nuevas sin enviar a la vista. */
fun superponerPanol(lista: PanolLista, envios: List<Envio>): PanolLista {
    if (envios.isEmpty()) return lista
    var entregas = lista.entregas
    var temporal = -1
    for (e in envios) {
        val c = e.cuerpoJson()
        if (e.ruta == "/api/panol/entregas") {
            val x = e.extraJson()
            val cantidad = c.getInt("cantidad")
            val nueva = EntregaHerramienta(
                id = temporal--,
                herramientaCodigo = x.optString("herramientaCodigo"),
                herramientaNombre = x.optString("herramientaNombre"),
                trabajador = Trabajador(c.getInt("trabajadorId"), x.optString("trabajadorNombre"), "", ""),
                obra = x.textoONull("obra"),
                cantidad = cantidad,
                devuelta = 0,
                pendiente = cantidad,
                fechaHora = synchronized(FormatoFechaHora) { FormatoFechaHora.format(Date(e.creado)) },
                estadoInicial = c.optString("estadoInicial"),
                estado = "Pendiente",
                observaciones = c.textoONull("observaciones"),
                sinEnviar = true,
            )
            entregas = listOf(nueva) + entregas
            continue
        }
        RutaDevolucion.find(e.ruta)?.let { m ->
            val id = m.groupValues[1].toInt()
            val cantidad = c.getInt("cantidad")
            val estadoDevuelta = c.getString("estado")
            entregas = entregas.map {
                if (it.id != id) it
                else {
                    val pendiente = maxOf(0, it.pendiente - cantidad)
                    it.copy(
                        devuelta = it.devuelta + cantidad,
                        pendiente = pendiente,
                        // Como la web (HerramientasRepository): mientras falte algo, «devuelta en parte»; completa, la peor
                        // de sus devoluciones. Acá solo se conoce esta, así que es aproximado hasta que llegue a la web.
                        estado = when {
                            pendiente > 0 -> "DevueltaParcial"
                            estadoDevuelta == "Perdida" || it.estado == "Perdida" -> "Perdida"
                            estadoDevuelta == "Danada" || it.estado == "Danada" -> "Danada"
                            else -> "DevueltaTotal"
                        },
                        sinEnviar = true,
                    )
                }
            }
        }
    }
    return lista.copy(entregas = entregas)
}

/** Herramientas disponibles descontando las entregas nuevas sin enviar (para no ofrecer más de lo que hay). */
fun superponerOpciones(opciones: OpcionesPanol, envios: List<Envio>): OpcionesPanol {
    val usadas = envios.filter { it.ruta == "/api/panol/entregas" }
        .groupBy { it.cuerpoJson().getInt("herramientaId") }
        .mapValues { (_, l) -> l.sumOf { it.cuerpoJson().getInt("cantidad") } }
    if (usadas.isEmpty()) return opciones
    return opciones.copy(
        herramientas = opciones.herramientas
            .map { h -> h.copy(disponible = h.disponible - (usadas[h.id] ?: 0)) }
            .filter { it.disponible > 0 },
    )
}
