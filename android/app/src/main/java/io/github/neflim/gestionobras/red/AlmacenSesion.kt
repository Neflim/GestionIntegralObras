package io.github.neflim.gestionobras.red

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import io.github.neflim.gestionobras.nucleo.Sesion
import io.github.neflim.gestionobras.nucleo.aJson
import io.github.neflim.gestionobras.nucleo.leerUsuario
import org.json.JSONObject
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * Guarda la sesión en el celular. Los tokens van cifrados con una clave del Keystore de Android,
 * que no se puede sacar del teléfono; el nombre y los permisos van sin cifrar (no son secretos)
 * para poder mostrar el menú aunque no haya señal.
 */
class AlmacenSesion(contexto: Context) : GuardaSesion {
    private val preferencias = contexto.getSharedPreferences("sesion", Context.MODE_PRIVATE)

    override fun leer(): Sesion? {
        val usuario = preferencias.getString("usuario", null) ?: return null
        return try {
            Sesion(
                token = descifrar(preferencias.getString("token", null) ?: return null),
                tokenRenovar = descifrar(preferencias.getString("renovar", null) ?: return null),
                venceEn = preferencias.getLong("vence", 0),
                usuario = leerUsuario(JSONObject(usuario)),
            )
        } catch (_: Exception) {
            // La clave del Keystore se perdió (por ejemplo, al restaurar el celular): hay que volver a ingresar.
            guardar(null)
            null
        }
    }

    override fun guardar(sesion: Sesion?) {
        val editor = preferencias.edit()
        if (sesion == null) {
            editor.remove("token").remove("renovar").remove("vence").remove("usuario")
        } else {
            editor.putString("token", cifrar(sesion.token))
                .putString("renovar", cifrar(sesion.tokenRenovar))
                .putLong("vence", sesion.venceEn)
                .putString("usuario", sesion.usuario.aJson().toString())
        }
        editor.apply()
    }

    private fun clave(): SecretKey {
        val almacen = KeyStore.getInstance("AndroidKeyStore").apply { load(null) }
        (almacen.getKey(ALIAS, null) as? SecretKey)?.let { return it }
        val generador = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore")
        generador.init(
            KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .build(),
        )
        return generador.generateKey()
    }

    private fun cifrar(texto: String): String {
        val cifrador = Cipher.getInstance(TRANSFORMACION)
        cifrador.init(Cipher.ENCRYPT_MODE, clave())
        val datos = cifrador.iv + cifrador.doFinal(texto.toByteArray(Charsets.UTF_8))
        return Base64.encodeToString(datos, Base64.NO_WRAP)
    }

    private fun descifrar(guardado: String): String {
        val datos = Base64.decode(guardado, Base64.NO_WRAP)
        val cifrador = Cipher.getInstance(TRANSFORMACION)
        cifrador.init(Cipher.DECRYPT_MODE, clave(), GCMParameterSpec(128, datos, 0, LARGO_IV))
        return cifrador.doFinal(datos, LARGO_IV, datos.size - LARGO_IV).toString(Charsets.UTF_8)
    }

    private companion object {
        const val ALIAS = "sesion-gestion-obras"
        const val TRANSFORMACION = "AES/GCM/NoPadding"
        const val LARGO_IV = 12
    }
}
