package io.github.neflim.gestionobras.red

import android.content.Context
import android.util.Log
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequest
import androidx.work.WorkManager
import androidx.work.Worker
import androidx.work.WorkerParameters
import java.util.concurrent.TimeUnit

/**
 * Manda lo que quedó sin enviar aunque la app esté cerrada. Android lo corre cuando vuelve la señal
 * (WorkManager): si se vuelve a cortar a mitad de camino, lo intenta de nuevo más tarde.
 */
class EnvioTrabajo(contexto: Context, parametros: WorkerParameters) : Worker(contexto, parametros) {
    override fun doWork(): Result {
        val direccion = applicationContext.getSharedPreferences("ajustes", Context.MODE_PRIVATE).getString("direccion", null)
            ?: return Result.success()
        val guarda = AlmacenSesion(applicationContext)
        // Sin sesión no se puede mandar: se manda cuando la persona vuelva a ingresar
        val usuario = guarda.leer()?.usuario?.usuario ?: return Result.success()
        val cola = Locales.cola(applicationContext)
        if (cola.pendientesDe(usuario).isEmpty()) return Result.success()

        // Si la pantalla está mandando justo ahora, se prueba un poco después
        if (!EnvioEnCurso.candado.tryLock()) return Result.retry()
        val resultado = try {
            enviarPendientes(Api(direccion, guarda), cola, usuario)
        } finally {
            EnvioEnCurso.candado.unlock()
        }
        Log.i("EnvioTrabajo", "Enviados ${resultado.enviados}, rechazados ${resultado.rechazados}, pausa: ${resultado.pausa}")
        return if (resultado.pausa != null && cola.pendientesDe(usuario).isNotEmpty()) Result.retry() else Result.success()
    }

    companion object {
        private const val NOMBRE = "envios-pendientes"

        /** Pide a Android que mande lo pendiente en cuanto haya conexión (si ya estaba pedido, no lo duplica). */
        fun programar(contexto: Context) {
            val pedido = OneTimeWorkRequest.Builder(EnvioTrabajo::class.java)
                .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
                .setBackoffCriteria(BackoffPolicy.LINEAR, 30, TimeUnit.SECONDS)
                .build()
            try {
                WorkManager.getInstance(contexto).enqueueUniqueWork(NOMBRE, ExistingWorkPolicy.KEEP, pedido)
            } catch (e: IllegalStateException) {
                // Solo pasa en las pruebas en la PC, donde WorkManager no está iniciado
                Log.w("EnvioTrabajo", "WorkManager no disponible: ${e.message}")
            }
        }
    }
}
