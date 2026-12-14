plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.plugin.compose")
}

// El número de compilación lo pone GitHub Actions; compilando a mano queda en 1.
val compilacion = System.getenv("GITHUB_RUN_NUMBER")?.toIntOrNull() ?: 1
val firmaArchivo: String? = System.getenv("FIRMA_ARCHIVO")

// Capturas de las pantallas sin emulador: ./gradlew testPruebaDebugUnitTest -Pcapturas
val capturas = providers.gradleProperty("capturas").isPresent

android {
    namespace = "io.github.neflim.gestionobras"
    compileSdk {
        version = release(37) { minorApiLevel = 1 }
    }

    defaultConfig {
        applicationId = "io.github.neflim.gestionobras"
        minSdk = 26
        targetSdk = 36
        versionCode = compilacion
        versionName = "0.1.0-build.$compilacion"
    }

    // Dos versiones de la app, que se pueden tener instaladas a la vez:
    // «prueba» se conecta por http a la PC en el mismo Wi-Fi; «final» solo por https (la web hosteada).
    flavorDimensions += "servidor"
    productFlavors {
        create("prueba") {
            dimension = "servidor"
            applicationIdSuffix = ".prueba"
            versionNameSuffix = "-prueba"
            buildConfigField("boolean", "PERMITE_HTTP", "true")
            resValue("string", "app_name", "Obras (prueba)")
        }
        create("final") {
            dimension = "servidor"
            buildConfigField("boolean", "PERMITE_HTTP", "false")
            resValue("string", "app_name", "Gestión Obras")
        }
    }

    signingConfigs {
        if (!firmaArchivo.isNullOrBlank()) {
            create("propia") {
                storeFile = file(firmaArchivo)
                storePassword = System.getenv("FIRMA_CLAVE")
                // La misma clave que Cuentas Claras: su alias es «cuentasclaras» (ver README).
                keyAlias = System.getenv("FIRMA_ALIAS")?.takeIf { it.isNotBlank() } ?: "cuentasclaras"
                keyPassword = System.getenv("FIRMA_CLAVE")
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
            // Sin clave propia se firma con una temporal (ver README).
            signingConfig = signingConfigs.findByName("propia") ?: signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        buildConfig = true
        // El nombre de la app cambia según la versión (prueba o final)
        resValues = true
    }

    testOptions {
        unitTests {
            isIncludeAndroidResources = true
            all {
                it.systemProperty("capturas", capturas.toString())
                it.systemProperty("roborazzi.test.record", capturas.toString())
                // Dirección de una web corriendo, para probar el cliente contra la API de verdad (opcional).
                System.getenv("API_PRUEBA")?.let { direccion -> it.environment("API_PRUEBA", direccion) }
            }
        }
    }
}

dependencies {
    val compose = platform("androidx.compose:compose-bom:2026.12.00")
    implementation(compose)
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.foundation:foundation")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.activity:activity-compose:1.13.0")
    // Para mandar lo cargado sin señal aunque la app esté cerrada (etapa 5)
    implementation("androidx.work:work-runtime:2.12.0")

    testImplementation("junit:junit:4.13.2")
    // En el teléfono org.json viene con Android; en las pruebas hay que traerlo.
    testImplementation("org.json:json:20250517")

    // Solo para sacar capturas de las pantallas en la PC, sin emulador.
    testImplementation(compose)
    testImplementation("org.robolectric:robolectric:4.18.1")
    testImplementation("io.github.takahirom.roborazzi:roborazzi:1.82.0")
    testImplementation("io.github.takahirom.roborazzi:roborazzi-compose:1.82.0")
    testImplementation("androidx.compose.ui:ui-test-junit4")
    debugImplementation("androidx.compose.ui:ui-test-manifest")
}
