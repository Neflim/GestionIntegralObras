package io.github.neflim.gestionobras.nucleo

import org.json.JSONObject

/** Qué partes puede ver y cuáles puede cargar el usuario. Lo decide la web según el rol. */
data class Permisos(
    val verViandas: Boolean,
    val editarViandas: Boolean,
    val verAsistencia: Boolean,
    val editarAsistencia: Boolean,
    val verPanol: Boolean,
    val editarPanol: Boolean,
) {
    /** Si no ve ninguna de las tres, en el celular no tiene nada para hacer (por ejemplo, materiales). */
    val alguno get() = verViandas || verAsistencia || verPanol

    companion object {
        val Ninguno = Permisos(false, false, false, false, false, false)
    }
}

data class Usuario(
    val id: Int,
    val nombre: String,
    val usuario: String,
    val rol: String,
    val debeCambiarClave: Boolean,
    val permisos: Permisos,
)

/** Lo que devuelve la web al ingresar. `venceEn` es la hora (en milisegundos) en que vence el token. */
data class Sesion(
    val token: String,
    val tokenRenovar: String,
    val venceEn: Long,
    val usuario: Usuario,
)

fun leerPermisos(js: JSONObject?): Permisos {
    if (js == null) return Permisos.Ninguno
    return Permisos(
        js.optBoolean("verViandas"), js.optBoolean("editarViandas"),
        js.optBoolean("verAsistencia"), js.optBoolean("editarAsistencia"),
        js.optBoolean("verPanol"), js.optBoolean("editarPanol"),
    )
}

fun leerUsuario(js: JSONObject) = Usuario(
    id = js.getInt("id"),
    nombre = js.optString("nombre"),
    usuario = js.optString("usuario"),
    rol = js.optString("rol"),
    debeCambiarClave = js.optBoolean("debeCambiarClave"),
    permisos = leerPermisos(js.optJSONObject("permisos")),
)

fun leerSesion(js: JSONObject, ahora: Long) = Sesion(
    token = js.getString("token"),
    tokenRenovar = js.getString("tokenRenovar"),
    venceEn = ahora + js.getLong("venceEnSegundos") * 1000,
    usuario = leerUsuario(js.getJSONObject("usuario")),
)

/** Para guardar el usuario en el celular (sin tokens: esos se guardan cifrados aparte). */
fun Usuario.aJson(): JSONObject = JSONObject()
    .put("id", id)
    .put("nombre", nombre)
    .put("usuario", usuario)
    .put("rol", rol)
    .put("debeCambiarClave", debeCambiarClave)
    .put(
        "permisos",
        JSONObject()
            .put("verViandas", permisos.verViandas).put("editarViandas", permisos.editarViandas)
            .put("verAsistencia", permisos.verAsistencia).put("editarAsistencia", permisos.editarAsistencia)
            .put("verPanol", permisos.verPanol).put("editarPanol", permisos.editarPanol),
    )
