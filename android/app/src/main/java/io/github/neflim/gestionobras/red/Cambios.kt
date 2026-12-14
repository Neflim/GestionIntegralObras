package io.github.neflim.gestionobras.red

import io.github.neflim.gestionobras.nucleo.ColaEnvios
import io.github.neflim.gestionobras.nucleo.Envio
import org.json.JSONObject
import java.util.UUID
import java.util.concurrent.locks.ReentrantLock

/** Un cambio que se quiere hacer (marcar una vianda, una devolución…), antes de tener su código único. */
data class Cambio(
    val metodo: String,
    val ruta: String,
    val cuerpo: JSONObject,
    /** Cómo se ve en la lista de pendientes, por ejemplo «Vianda entregada: Pérez, Juan». */
    val descripcion: String,
    /** La pantalla donde se muestra mientras no se envía (ver [Envio.vista]). */
    val vista: String,
    val extra: JSONObject? = null,
)

sealed interface ResultadoCambio {
    /** Llegó a la web. */
    data object Enviado : ResultadoCambio

    /** No hay señal (u otros esperando antes): quedó guardado para mandarlo después. */
    data class Guardado(val motivo: String?) : ResultadoCambio

    /** La web lo rechazó (por ejemplo, el día está cerrado). No se guarda. */
    data class Rechazado(val mensaje: String?, val codigo: String?) : ResultadoCambio
}

/** Errores que se arreglan solos esperando: sin señal, la web caída un rato, la sesión que hay que renovar. */
fun ErrorApi.esPasajero(): Boolean =
    codigo == Api.SIN_CONEXION || codigo == Api.SESION_VENCIDA || codigo == "en_proceso" || codigo == "sin_base" ||
        (http >= 500 && codigo != "falta_actualizar_base")

/** Para que la pantalla y el envío en segundo plano no manden la lista a la vez. */
object EnvioEnCurso {
    val candado = ReentrantLock()
}

/** Decide si un cambio sale ya o queda en la lista de pendientes. */
class Cambios(
    private val cola: ColaEnvios,
    private val reloj: () -> Long = System::currentTimeMillis,
    private val nuevoId: () -> String = { UUID.randomUUID().toString() },
) {
    /**
     * Intenta mandarlo ya. Si no hay señal, o si ya hay otros esperando (para respetar el orden), queda en la lista.
     * Bloquea: hay que llamarla fuera del hilo de la pantalla.
     */
    fun hacer(api: Api, cambio: Cambio, usuario: String): ResultadoCambio {
        val envio = Envio(
            id = nuevoId(),
            metodo = cambio.metodo,
            ruta = cambio.ruta,
            cuerpo = cambio.cuerpo.toString(),
            descripcion = cambio.descripcion,
            vista = cambio.vista,
            extra = cambio.extra?.toString(),
            creado = reloj(),
            usuario = usuario,
        )
        if (cola.pendientesDe(usuario).isNotEmpty()) {
            cola.agregar(envio)
            return ResultadoCambio.Guardado(null)
        }
        return try {
            api.conSesion(envio.metodo, envio.ruta, envio.cuerpoJson(), envio.id)
            ResultadoCambio.Enviado
        } catch (e: ErrorApi) {
            if (e.esPasajero()) {
                cola.agregar(envio)
                ResultadoCambio.Guardado(e.message)
            } else {
                ResultadoCambio.Rechazado(e.message, e.codigo)
            }
        }
    }
}

data class ResultadoEnvio(val enviados: Int, val rechazados: Int, val pausa: String?)

/**
 * Manda lo pendiente del usuario, en orden. Si se corta la señal (o la web no responde), para y deja el resto
 * para después. Si la web rechaza uno (por ejemplo, el día ya se cerró), lo marca y sigue con los demás.
 * Cada envío lleva su código único: si ya había llegado, la web no lo carga de nuevo.
 */
fun enviarPendientes(api: Api, cola: ColaEnvios, usuario: String): ResultadoEnvio {
    var enviados = 0
    var rechazados = 0
    val probados = mutableSetOf<String>()
    while (true) {
        val envio = cola.pendientesDe(usuario).firstOrNull { it.id !in probados } ?: break
        probados += envio.id
        try {
            api.conSesion(envio.metodo, envio.ruta, envio.cuerpoJson(), envio.id)
            cola.quitar(envio.id)
            enviados++
        } catch (e: ErrorApi) {
            if (e.esPasajero()) return ResultadoEnvio(enviados, rechazados, e.message)
            if (e.codigo == "falta_actualizar_base") return ResultadoEnvio(enviados, rechazados, e.message)
            cola.rechazar(envio.id, e.message ?: "La web no lo aceptó.")
            rechazados++
        }
    }
    return ResultadoEnvio(enviados, rechazados, null)
}
