package io.github.neflim.gestionobras.red

import android.content.Context
import io.github.neflim.gestionobras.nucleo.AlmacenTexto
import io.github.neflim.gestionobras.nucleo.ColaEnvios
import io.github.neflim.gestionobras.nucleo.Guardado
import io.github.neflim.gestionobras.nucleo.Guardados
import java.io.File

/** Lo que la app guarda en el celular para funcionar sin señal. Todo en la memoria privada de la app. */
object Locales {
    @Volatile
    private var cola: ColaEnvios? = null

    /** Una sola lista de pendientes para toda la app (la pantalla y el envío en segundo plano la comparten). */
    fun cola(contexto: Context): ColaEnvios = cola ?: synchronized(this) {
        cola ?: ColaEnvios(ArchivoTexto(File(contexto.applicationContext.filesDir, "envios.json"))).also { cola = it }
    }

    fun guardados(contexto: Context): Guardados = PreferenciasGuardados(contexto.applicationContext)
}

/** Un archivo de texto que se reemplaza entero de una vez (así no queda a medio escribir si se apaga el celular). */
class ArchivoTexto(private val archivo: File) : AlmacenTexto {
    override fun leer(): String? = if (archivo.exists()) archivo.readText() else null

    override fun escribir(texto: String) {
        val temporal = File(archivo.parentFile, archivo.name + ".tmp")
        temporal.writeText(texto)
        if (!temporal.renameTo(archivo)) {
            archivo.writeText(texto)
            temporal.delete()
        }
    }
}

/** Lo último que se vio de cada pantalla. Lo de más de una semana se borra solo. */
class PreferenciasGuardados(contexto: Context) : Guardados {
    private val preferencias = contexto.getSharedPreferences("guardados", Context.MODE_PRIVATE)

    override fun guardar(clave: String, json: String, cuando: Long) {
        val editor = preferencias.edit().putString(clave, json).putLong("$clave#cuando", cuando)
        val semanaAtras = cuando - 7L * 24 * 60 * 60 * 1000
        for ((k, v) in preferencias.all) {
            if (k.endsWith("#cuando") && v is Long && v < semanaAtras) {
                editor.remove(k).remove(k.removeSuffix("#cuando"))
            }
        }
        editor.apply()
    }

    override fun leer(clave: String): Guardado? {
        val json = preferencias.getString(clave, null) ?: return null
        return Guardado(json, preferencias.getLong("$clave#cuando", 0))
    }

    override fun borrarTodo() {
        preferencias.edit().clear().apply()
    }
}
