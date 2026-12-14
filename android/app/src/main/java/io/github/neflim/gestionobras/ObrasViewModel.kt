package io.github.neflim.gestionobras

import android.app.Application
import android.content.Context
import android.os.Handler
import android.os.Looper
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.AndroidViewModel
import io.github.neflim.gestionobras.modulos.Confirmacion
import io.github.neflim.gestionobras.modulos.ModuloAsistencia
import io.github.neflim.gestionobras.modulos.ModuloPanol
import io.github.neflim.gestionobras.modulos.ModuloViandas
import io.github.neflim.gestionobras.modulos.Tareas
import io.github.neflim.gestionobras.nucleo.Direccion
import io.github.neflim.gestionobras.nucleo.Usuario
import io.github.neflim.gestionobras.red.AlmacenSesion
import io.github.neflim.gestionobras.red.Api
import io.github.neflim.gestionobras.red.ErrorApi
import io.github.neflim.gestionobras.red.GuardaSesion
import io.github.neflim.gestionobras.ui.ModoTema
import java.time.LocalDate
import java.time.LocalTime
import kotlin.concurrent.thread

enum class Pantalla { Servidor, Ingreso, CambiarClave, Inicio, Ajustes, Viandas, Asistencia, Panol, NuevaEntrega }

/** Las partes de la obra que se manejan desde el celular. */
enum class Modulo(val nombre: String) { Viandas("Viandas"), Asistencia("Asistencia"), Panol("Pañol") }

class ObrasViewModel(app: Application) : AndroidViewModel(app) {
    private val preferencias = app.getSharedPreferences("ajustes", Context.MODE_PRIVATE)
    private val guarda: GuardaSesion = guardaParaPruebas ?: AlmacenSesion(app)

    /** Todo lo que vuelve de la red se pasa a este hilo antes de tocar la pantalla. */
    private val principal = Handler(Looper.getMainLooper())

    /** La versión «prueba» se puede conectar por http a la PC en el Wi-Fi; la «final», solo por https. */
    val permiteHttp = BuildConfig.PERMITE_HTTP
    val version: String = BuildConfig.VERSION_NAME

    var pantalla by mutableStateOf(Pantalla.Servidor)
        private set
    var direccion by mutableStateOf(preferencias.getString("direccion", null))
        private set
    var usuario by mutableStateOf<Usuario?>(null)
        private set
    var tema by mutableStateOf(
        ModoTema.entries.firstOrNull { it.name == preferencias.getString("tema", null) } ?: ModoTema.Sistema,
    )
        private set

    /** Hay un pedido en curso: los botones muestran que está trabajando y no se pueden tocar dos veces. */
    var ocupado by mutableStateOf(false)
        private set

    /** Error de la última acción, para mostrar en la pantalla actual. */
    var error by mutableStateOf<String?>(null)
        private set

    /** Un aviso que no es error (por ejemplo, «Contraseña cambiada»). */
    var aviso by mutableStateOf<String?>(null)

    /** Sin señal al abrir: se muestra el menú con lo que quedó guardado. */
    var sinConexion by mutableStateOf(false)
        private set

    // Lo que se está escribiendo en cada pantalla
    var campoDireccion by mutableStateOf(direccion ?: "")
    var campoUsuario by mutableStateOf(preferencias.getString("ultimoUsuario", null) ?: "")
    var campoClave by mutableStateOf("")
    var claveActual by mutableStateOf("")
    var claveNueva by mutableStateOf("")
    var claveRepetida by mutableStateOf("")

    /** Pregunta abierta antes de algo que no se deshace fácil (cerrar el día, marcar a todos). */
    var confirmacion by mutableStateOf<Confirmacion?>(null)
        private set

    private val tareas = object : Tareas {
        override fun <T> pedir(trabajo: (Api) -> T, listo: (T) -> Unit) = enSegundoPlano({ trabajo(api()) }, listo)
        override fun avisar(texto: String) {
            aviso = texto
        }
        override fun mostrarError(texto: String) {
            aviso = null
            error = texto
        }
        override fun confirmar(confirmacion: Confirmacion) {
            this@ObrasViewModel.confirmacion = confirmacion
        }
        override fun hoy(): LocalDate = LocalDate.now()
        override fun ahora(): LocalTime = LocalTime.now()
    }

    val viandas = ModuloViandas(tareas)
    val asistencia = ModuloAsistencia(tareas)
    val panol = ModuloPanol(tareas) { pantalla = Pantalla.Panol }

    init {
        val guardada = guarda.leer()
        when {
            direccion == null -> pantalla = Pantalla.Servidor
            guardada == null -> pantalla = Pantalla.Ingreso
            else -> {
                usuario = guardada.usuario
                pantalla = if (guardada.usuario.debeCambiarClave) Pantalla.CambiarClave else Pantalla.Inicio
                actualizarUsuario()
            }
        }
    }

    private fun api() = Api(checkNotNull(direccion) { "Sin servidor" }, guarda)

    /** Hace [trabajo] en otro hilo y vuelve a la pantalla con [listo]; los errores quedan en [error]. */
    private fun <T> enSegundoPlano(trabajo: () -> T, listo: (T) -> Unit) {
        if (ocupado) return
        ocupado = true
        error = null
        aviso = null
        thread(name = "pedido") {
            val resultado = runCatching(trabajo)
            principal.post {
                ocupado = false
                resultado.onSuccess(listo).onFailure(::mostrarError)
            }
        }
    }

    private fun mostrarError(e: Throwable) {
        if (e is ErrorApi && e.codigo == Api.SESION_VENCIDA && pantalla != Pantalla.Ingreso) {
            olvidarDatos()
            usuario = null
            campoClave = ""
            pantalla = Pantalla.Ingreso
        }
        error = when (e) {
            is ErrorApi, is IllegalArgumentException -> e.message
            else -> "Algo salió mal: ${e.message ?: e.javaClass.simpleName}"
        }
    }

    // ---------- Servidor ----------

    /** Comprueba que en la dirección escrita esté la web, y la guarda. */
    fun probarServidor() {
        val nueva = try {
            Direccion.normalizar(campoDireccion, permiteHttp)
        } catch (e: IllegalArgumentException) {
            error = e.message
            return
        }
        enSegundoPlano({ Api(nueva, guarda).comprobar() }) {
            val cambio = nueva != direccion
            direccion = nueva
            campoDireccion = nueva
            preferencias.edit().putString("direccion", nueva).apply()
            if (cambio || usuario == null) {
                // Otro servidor: la sesión del anterior no sirve
                guarda.guardar(null)
                olvidarDatos()
                usuario = null
                pantalla = Pantalla.Ingreso
            } else {
                pantalla = Pantalla.Inicio
            }
            aviso = "Conectado con el servidor."
        }
    }

    fun irAServidor() {
        error = null
        campoDireccion = direccion ?: ""
        pantalla = Pantalla.Servidor
    }

    // ---------- Ingreso ----------

    fun ingresar() {
        val nombre = campoUsuario.trim()
        if (nombre.isEmpty() || campoClave.isEmpty()) {
            error = "Escribí el usuario y la contraseña."
            return
        }
        enSegundoPlano({ api().ingresar(nombre, campoClave) }) { sesion ->
            preferencias.edit().putString("ultimoUsuario", nombre).apply()
            // Si tiene que cambiar la contraseña inicial, la actual ya queda escrita
            claveActual = if (sesion.usuario.debeCambiarClave) campoClave else ""
            campoClave = ""
            usuario = sesion.usuario
            sinConexion = false
            pantalla = if (sesion.usuario.debeCambiarClave) Pantalla.CambiarClave else Pantalla.Inicio
        }
    }

    fun cambiarClave() {
        val problema = when {
            claveActual.isEmpty() -> "Escribí tu contraseña actual."
            claveNueva.length < 8 -> "La contraseña nueva tiene que tener al menos 8 caracteres."
            claveNueva != claveRepetida -> "Las dos contraseñas nuevas no coinciden."
            claveNueva == claveActual -> "La contraseña nueva tiene que ser distinta de la actual."
            else -> null
        }
        if (problema != null) {
            error = problema
            return
        }
        enSegundoPlano({ api().cambiarClave(claveActual, claveNueva) }) { sesion ->
            usuario = sesion.usuario
            claveActual = ""
            claveNueva = ""
            claveRepetida = ""
            pantalla = Pantalla.Inicio
            aviso = "Contraseña cambiada. Usala la próxima vez que ingreses (también en la web)."
        }
    }

    /** Al abrir con una sesión guardada: pregunta a la web si sigue valiendo y si cambiaron los permisos. */
    fun actualizarUsuario() {
        if (direccion == null || ocupado) return
        ocupado = true
        thread(name = "actualizar") {
            val resultado = runCatching { api().yo() }
            principal.post {
                ocupado = false
                resultado
                    .onSuccess {
                        usuario = it
                        sinConexion = false
                        if (it.debeCambiarClave) pantalla = Pantalla.CambiarClave
                    }
                    .onFailure { e ->
                        if (e is ErrorApi && e.codigo == Api.SIN_CONEXION) sinConexion = true else mostrarError(e)
                    }
            }
        }
    }

    /** Nada de lo cargado por el usuario anterior queda a la vista. */
    private fun olvidarDatos() {
        viandas.reiniciar()
        asistencia.reiniciar()
        panol.reiniciar()
        confirmacion = null
    }

    fun salir() {
        guarda.guardar(null)
        olvidarDatos()
        usuario = null
        campoClave = ""
        claveActual = ""
        error = null
        aviso = null
        pantalla = Pantalla.Ingreso
    }

    // ---------- Menú y ajustes ----------

    fun abrir(modulo: Modulo) {
        error = null
        aviso = null
        pantalla = when (modulo) {
            Modulo.Viandas -> Pantalla.Viandas.also { viandas.cargar() }
            Modulo.Asistencia -> Pantalla.Asistencia.also { asistencia.cargar() }
            Modulo.Panol -> Pantalla.Panol.also { panol.cargar() }
        }
    }

    /** Vuelve a pedir los datos de la pantalla actual. */
    fun recargar() {
        error = null
        when (pantalla) {
            Pantalla.Viandas -> viandas.cargar()
            Pantalla.Asistencia -> asistencia.cargar()
            Pantalla.Panol -> panol.cargar()
            Pantalla.Inicio -> actualizarUsuario()
            else -> {}
        }
    }

    fun irANuevaEntrega() {
        error = null
        aviso = null
        panol.empezarEntrega { pantalla = Pantalla.NuevaEntrega }
    }

    fun responderConfirmacion(si: Boolean) {
        val pendiente = confirmacion ?: return
        confirmacion = null
        if (si) pendiente.accion()
    }

    /** Cambiar la contraseña por gusto, desde Ajustes. */
    fun irACambiarClave() {
        error = null
        aviso = null
        claveActual = ""
        claveNueva = ""
        claveRepetida = ""
        pantalla = Pantalla.CambiarClave
    }

    fun irAAjustes() {
        error = null
        aviso = null
        pantalla = Pantalla.Ajustes
    }

    fun elegirTema(modo: ModoTema) {
        tema = modo
        preferencias.edit().putString("tema", modo.name).apply()
    }

    /** Si el botón «atrás» del celular lleva a otra pantalla de la app (si no, la cierra). */
    val puedeVolver: Boolean
        get() = when (pantalla) {
            Pantalla.Ajustes, Pantalla.Viandas, Pantalla.Asistencia, Pantalla.Panol, Pantalla.NuevaEntrega -> true
            Pantalla.Servidor -> direccion != null
            Pantalla.CambiarClave -> usuario?.debeCambiarClave == false
            else -> false
        }

    fun volver() {
        error = null
        aviso = null
        // Primero se cierra lo que esté abierto encima de la pantalla
        when {
            confirmacion != null -> {
                confirmacion = null
                return
            }
            pantalla == Pantalla.NuevaEntrega && panol.eligiendo != null -> {
                panol.elegir(null)
                return
            }
            viandas.elegida != null || asistencia.paraEntrada != null || asistencia.paraSalida != null || panol.paraDevolver != null -> {
                viandas.cerrarDialogo()
                asistencia.cerrarDialogo()
                panol.cerrarDialogo()
                return
            }
        }
        pantalla = when (pantalla) {
            Pantalla.Ajustes, Pantalla.Viandas, Pantalla.Asistencia, Pantalla.Panol -> Pantalla.Inicio
            Pantalla.NuevaEntrega -> Pantalla.Panol
            Pantalla.CambiarClave -> Pantalla.Ajustes
            Pantalla.Servidor -> if (usuario != null) Pantalla.Ajustes else Pantalla.Ingreso
            else -> pantalla
        }
    }

    companion object {
        /** Solo para las pruebas en la PC: ahí no existe el Keystore de Android, la sesión queda en memoria. */
        internal var guardaParaPruebas: GuardaSesion? = null
    }

    /** Solo para las capturas de prueba: muestra una pantalla con un usuario inventado. */
    internal fun mostrarParaCaptura(p: Pantalla, u: Usuario?, servidor: String?, conError: String? = null, sinSenal: Boolean = false) {
        direccion = servidor
        usuario = u
        pantalla = p
        error = conError
        sinConexion = sinSenal
    }
}
