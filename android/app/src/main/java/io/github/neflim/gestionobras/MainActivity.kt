package io.github.neflim.gestionobras

import android.graphics.Color
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import io.github.neflim.gestionobras.ui.App
import io.github.neflim.gestionobras.ui.Tema

class MainActivity : ComponentActivity() {
    private val vm: ObrasViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        // La barra de arriba de la app es azul oscuro en los dos temas: íconos del sistema en blanco
        enableEdgeToEdge(statusBarStyle = SystemBarStyle.dark(Color.TRANSPARENT))
        setContent { Tema(vm.tema) { App(vm) } }
    }
}
