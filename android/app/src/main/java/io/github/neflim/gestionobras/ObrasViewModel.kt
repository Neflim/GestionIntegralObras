package io.github.neflim.gestionobras

import android.app.Application
import android.content.Context
import android.net.ConnectivityManager
import android.net.Network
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
import io.github.neflim.gestionobras.nucleo.ColaEnvios
import io.github.neflim.gestionobras.nucleo.Direccion
import io.github.neflim.gestionobras.nucleo.Envio
import io.github.neflim.gestionobras.nucleo.Guardados
import io.github.neflim.gestionobras.nucleo.Usuario
import io.github.neflim.gestionobras.red.AlmacenSesion
import io.github.neflim.gestionobras.red.Api
import io.github.neflim.gestionobras.red.Cambio
import io.github.neflim.gestionobras.red.Cambios
import io.github.neflim.gestionobras.red.EnvioEnCurso
import io.github.neflim.gestionobras.red.EnvioTrabajo
import io.github.neflim.gestionobras.red.ErrorApi
import io.github.neflim.gestionobras.red.GuardaSesion
import io.github.neflim.gestionobras.red.Locales
import io.github.neflim.gestionobras.red.ResultadoCambio
import io.github.neflim.gestionobras.red.ResultadoEnvio
import io.github.neflim.gestionobras.red.enviarPendientes
import io.github.neflim.gestionobras.ui.ModoTema
import org.json.JSONObject
import java.time.LocalDate
import java.time.LocalTime
import kotlin.concurrent.thread

enum class Pantalla { Servidor, Ingreso, CambiarClave, Inicio, Ajustes, Viandas, Asistencia, Panol, NuevaEntrega, Pendientes }

/** Las partes de la obra que se manejan desde el celular. */
enum class Modulo(val nombre: String) { Viandas("Viandas"), Asistencia("Asistencia"), Panol("Pañol") }

class ObrasViewModel(app: Application) : AndroidViewModel(app) {
    private val preferencias = app.getSharedPreferences("ajustes", Context.MODE_PRIVATE)
    private val guarda: GuardaSesion = guardaParaPruebas ?: AlmacenSesion(app)

    /** Lo cargado sin señal, en orden. La comparte el envío en segundo plano (EnvioTrabajo). */
    private val cola: ColaEnvios = colaParaPruebas ?: Locales.cola(app)

    /** Lo último que se vio de cada pantalla, para mostrarlo sin señal. */
    private val guardados: Guardados = guardadosParaPruebas ?: Locales.guardados(app)
    private val cambios = Cambios(cola)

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

    /** Si la pantalla muestra lo guardado porque no hay señal: desde cuándo (milisegundos). Null = datos al día. */
    var sinSenalDesde by mutableStateOf<Long?>(null)
        private set

    /** Lo cargado sin señal del usuario actual que todavía no llegó a la web (incluye los rechazados). */
    var sinEnviar by mutableStateOf<List<Envio>>(emptyList())
        private set

    /** Se están mandando los pendientes. */
    var enviando by mutableStateOf(false)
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

    /** Mientras se muestra un cambio guardado sin señal, los avisos de «listo» no se muestran. */
    private var callarAvisos = false

    /** Lo que se lee de la web, con la hora de lo guardado si se usó eso por falta de señal. */
    private class Lectura<T>(val datos: T, val guardadoEn: Long?)

    private val tareas = object : Tareas {
        override fun <T> pedir(trabajo: (Api) -> T, listo: (T) -> Unit) = enSegundoPlano({ trabajo(api()) }, listo = listo)

        override fun <T> leer(clave: String, ruta: String, convertir: (JSONObject) -> T, listo: (T) -> Unit) {
            // Lo guardado es de cada usuario: otro que entre en el mismo celular no lo ve
            val claveGuardada = "${usuario?.usuario}:$clave"
            enSegundoPlano({
                try {
                    val js = api().conSesion("GET", ruta, null)
                    guardados.guardar(claveGuardada, js.toString(), System.currentTimeMillis())
                    Lectura(convertir(js), null)
                } catch (e: ErrorApi) {
                    if (e.codigo != Api.SIN_CONEXION) throw e
                    val g = guardados.leer(claveGuardada)
                        ?: throw ErrorApi(
                            "Sin señal, y esta pantalla todavía no quedó guardada en el celular. Abrila una vez con señal para poder usarla sin señal.",
                            Api.SIN_CONEXION, 0,
                        )
                    Lectura(convertir(JSONObject(g.json)), g.cuando)
                }
            }, limpiarAviso = false) {
                sinSenalDesde = it.guardadoEn
                if (it.guardadoEn == null) sinConexion = false
                listo(it.datos)
            }
        }

        override fun cambiar(cambio: Cambio, listo: (Boolean) -> Unit) {
            val quien = usuario?.usuario ?: return
            enSegundoPlano({ cambios.hacer(api(), cambio, quien) }) { r ->
                when (r) {
                    ResultadoCambio.Enviado -> listo(true)
                    is ResultadoCambio.Guardado -> {
                        actualizarPendientes()
                        // Sin avisos verdes («Devolución registrada»): todavía no llegó a la web.
                        // Lo dicen los carteles amarillos de «sin enviar».
                        callarAvisos = true
                        try {
                            listo(false)
                        } finally {
                            callarAvisos = false
                        }
                        aviso = null
                        EnvioTrabajo.programar(getApplication())
                    }
                    is ResultadoCambio.Rechazado -> error = r.mensaje ?: "La web no lo aceptó."
                }
            }
        }

        override fun pendientesDe(vista: String): List<Envio> = sinEnviar.filter { it.pendiente && it.vista == vista }

        override fun avisar(texto: String) {
            if (!callarAvisos) aviso = texto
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

    /** Cuando la lista de pendientes cambia (acá o en segundo plano), la pantalla se actualiza. */
    private val alCambiarCola: () -> Unit = { principal.post { actualizarPendientes() } }

    /** Cuando vuelve la señal, se manda lo pendiente. */
    private val alVolverLaSenal = object : ConnectivityManager.NetworkCallback() {
        override fun onAvailable(network: Network) {
            principal.post { enviarAhora(silencioso = true) }
        }
    }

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
        cola.alCambiar(alCambiarCola)
        actualizarPendientes()
        try {
            app.getSystemService(ConnectivityManager::class.java)?.registerDefaultNetworkCallback(alVolverLaSenal)
        } catch (_: RuntimeException) {
            // Sin aviso de red se sigue mandando con el botón y en segundo plano
        }
    }

    override fun onCleared() {
        cola.dejarDeAvisar(alCambiarCola)
        try {
            getApplication<Application>().getSystemService(ConnectivityManager::class.java)?.unregisterNetworkCallback(alVolverLaSenal)
        } catch (_: RuntimeException) {
        }
    }

    private fun api() = Api(checkNotNull(direccion) { "Sin servidor" }, guarda)

    /**
     * Hace [trabajo] en otro hilo y vuelve a la pantalla con [listo]; los errores quedan en [error].
     * Las lecturas no borran el aviso (para que se lea, por ejemplo, «Día cerrado» después de volver a leer).
     */
    private fun <T> enSegundoPlano(trabajo: () -> T, limpiarAviso: Boolean = true, listo: (T) -> Unit) {
        if (ocupado) return
        ocupado = true
        error = null
        if (limpiarAviso) aviso = null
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
            // Lo que quedó sin enviar no se borra: se manda cuando vuelva a ingresar
            olvidarDatos()
            usuario = null
            campoClave = ""
            pantalla = Pantalla.Ingreso
        }
        if (e is ErrorApi && e.codigo == Api.SIN_CONEXION) sinConexion = true
        error = when (e) {
            is ErrorApi, is IllegalArgumentException -> e.message
            else -> "Algo salió mal: ${e.message ?: e.javaClass.simpleName}"
        }
    }

    // ---------- Lo que quedó sin enviar ----------

    /** Se mandaron cosas mientras se estaba en «Sin enviar»: al volver, la pantalla pide los datos de nuevo. */
    private var recargarAlVolver = false

    private fun actualizarPendientes() {
        val antes = sinEnviar.map { it.id }.toSet()
        val quien = usuario?.usuario
        sinEnviar = if (quien == null) emptyList() else cola.todos().filter { it.usuario == quien }
        viandas.refrescar()
        asistencia.refrescar()
        panol.refrescar()
        // Si algo salió de la lista (se envió, acá o en segundo plano, o se descartó), lo que se ve quedó viejo:
        // sin la marca «sin enviar» volvería a verse como antes del cambio. Se pide de nuevo a la web.
        if ((antes - sinEnviar.map { it.id }.toSet()).isNotEmpty()) recargarDatos()
    }

    private fun recargarDatos() {
        when (pantalla) {
            Pantalla.Viandas, Pantalla.Asistencia, Pantalla.Panol -> recargar()
            Pantalla.Pendientes, Pantalla.NuevaEntrega -> recargarAlVolver = true
            else -> {}
        }
    }

    val cantidadSinEnviar get() = sinEnviar.count { it.pendiente }
    val cantidadRechazados get() = sinEnviar.count { !it.pendiente }

    /** Manda lo pendiente ahora. [silencioso]: cuando lo dispara la app sola (vuelve la señal, se abre). */
    fun enviarAhora(silencioso: Boolean = false) {
        val quien = usuario?.usuario ?: return
        if (direccion == null || enviando) return
        if (cola.pendientesDe(quien).isEmpty()) {
            if (!silencioso) aviso = "No hay nada esperando para enviar."
            return
        }
        enviando = true
        if (!silencioso) error = null
        thread(name = "envio") {
            val resultado: Result<ResultadoEnvio>? = if (EnvioEnCurso.candado.tryLock()) {
                try {
                    runCatching { enviarPendientes(api(), cola, quien) }
                } finally {
                    EnvioEnCurso.candado.unlock()
                }
            } else {
                null // lo está mandando el envío en segundo plano
            }
            principal.post {
                enviando = false
                // Si se mandó algo, esto también vuelve a pedir los datos de la pantalla
                actualizarPendientes()
                val r = resultado?.getOrNull()
                when {
                    resultado == null -> if (!silencioso) aviso = "Ya se está enviando en segundo plano."
                    r == null -> if (!silencioso) mostrarError(resultado.exceptionOrNull()!!)
                    else -> {
                        if (r.enviados > 0) {
                            sinConexion = false
                            aviso = "Se enviaron ${r.enviados} cambio(s) que estaban sin enviar."
                        }
                        if (r.rechazados > 0) error = "${r.rechazados} cambio(s) no se pudieron enviar. Mirá «Sin enviar»."
                        if (r.pausa != null && guarda.leer() == null) {
                            mostrarError(ErrorApi("La sesión venció. Volvé a ingresar: lo que quedó sin enviar se manda después.", Api.SESION_VENCIDA, 401))
                        } else if (r.pausa != null && !silencioso) {
                            error = "Todavía no se pudo enviar: ${r.pausa}"
                        }
                    }
                }
                if (cola.pendientesDe(quien).isNotEmpty()) EnvioTrabajo.programar(getApplication())
            }
        }
    }

    private var antesDePendientes = Pantalla.Inicio

    fun irAPendientes() {
        error = null
        aviso = null
        if (pantalla != Pantalla.Pendientes) antesDePendientes = pantalla
        pantalla = Pantalla.Pendientes
    }

    /** Vuelve a la espera uno que la web rechazó (por ejemplo, después de reabrir el día desde la web). */
    fun reintentar(envio: Envio) {
        cola.reintentar(envio.id)
        enviarAhora()
    }

    fun descartar(envio: Envio) {
        confirmacion = Confirmacion(
            "Descartar",
            "«${envio.descripcion}» no se va a mandar a la web. No se puede deshacer.",
            "Descartar",
        ) { cola.quitar(envio.id) }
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
        if (nueva != direccion && cola.todos().isNotEmpty()) {
            error = "Antes de cambiar de servidor, mandá o descartá lo que quedó en «Sin enviar»."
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
                guardados.borrarTodo()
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
            actualizarPendientes()
            // Si le había quedado algo sin enviar (por ejemplo, se le venció la sesión), se manda ahora
            enviarAhora(silencioso = true)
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
        sinSenalDesde = null
    }

    /** Salir. Si quedó algo sin enviar, pregunta antes: al salir se pierde. */
    fun salir() {
        val pendientes = sinEnviar.size
        if (pendientes > 0) {
            confirmacion = Confirmacion(
                "Salir",
                "Tenés $pendientes cambio(s) sin enviar. Si salís ahora se pierden: conviene esperar a tener señal y tocar «Enviar ahora».",
                "Salir igual",
            ) { cerrarSesion() }
            return
        }
        cerrarSesion()
    }

    private fun cerrarSesion() {
        usuario?.usuario?.let { cola.quitarDe(it) }
        guardados.borrarTodo()
        guarda.guardar(null)
        olvidarDatos()
        usuario = null
        sinEnviar = emptyList()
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
            Pantalla.Ajustes, Pantalla.Viandas, Pantalla.Asistencia, Pantalla.Panol, Pantalla.NuevaEntrega, Pantalla.Pendientes -> true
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
            Pantalla.Pendientes -> antesDePendientes.also {
                if (recargarAlVolver) {
                    recargarAlVolver = false
                    principal.post { recargar() }
                }
            }
            Pantalla.CambiarClave -> Pantalla.Ajustes
            Pantalla.Servidor -> if (usuario != null) Pantalla.Ajustes else Pantalla.Ingreso
            else -> pantalla
        }
    }

    companion object {
        /** Solo para las pruebas en la PC: ahí no existe el Keystore de Android, la sesión queda en memoria. */
        internal var guardaParaPruebas: GuardaSesion? = null

        /** Solo para las pruebas: cada prueba con su propia lista de pendientes y sus propios datos guardados. */
        internal var colaParaPruebas: ColaEnvios? = null
        internal var guardadosParaPruebas: Guardados? = null
    }

    /** Solo para las capturas de prueba: muestra una pantalla con un usuario inventado. */
    internal fun mostrarParaCaptura(p: Pantalla, u: Usuario?, servidor: String?, conError: String? = null, sinSenal: Boolean = false) {
        direccion = servidor
        usuario = u
        pantalla = p
        error = conError
        sinConexion = sinSenal
        actualizarPendientes()
    }

    /** Solo para las pruebas: apunta a otra dirección sin pasar por la pantalla «Servidor» (para simular sin señal). */
    internal fun cambiarDireccionParaPrueba(nueva: String) {
        direccion = nueva
    }
}
