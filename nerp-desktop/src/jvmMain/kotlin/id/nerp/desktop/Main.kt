package id.nerp.desktop

import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Window
import androidx.compose.ui.window.application
import androidx.compose.ui.window.rememberWindowState
import com.arkivanov.decompose.DefaultComponentContext
import com.arkivanov.essenty.lifecycle.LifecycleRegistry
import id.nerp.desktop.application.DESKTOP_APP_VERSION
import id.nerp.desktop.application.RootComponent
import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.desktop.infrastructure.NerpApiClient
import id.nerp.desktop.presentation.NerpAppRoot
import id.nerp.desktop.resources.Res
import id.nerp.desktop.resources.logo_nerp_mark
import org.jetbrains.compose.resources.painterResource
import org.koin.core.context.startKoin
import org.koin.dsl.module

fun main() {
    val koinApp = startKoin {
        modules(
            module {
                single { NerpApiClient() }
                single { LocalCacheStore.openDefault() }
            },
        )
    }

    val lifecycle = LifecycleRegistry()
    val apiClient = koinApp.koin.get<NerpApiClient>()
    val cacheStore = koinApp.koin.get<LocalCacheStore>()
    val root = RootComponent(
        componentContext = DefaultComponentContext(lifecycle),
        apiClient = apiClient,
        cacheStore = cacheStore,
    )

    application {
        val windowState = rememberWindowState(width = 1360.dp, height = 840.dp)
        Window(
            onCloseRequest = {
                apiClient.close()
                cacheStore.close()
                exitApplication()
            },
            title = "NERP — Naga Enterprise Resource Planning v$DESKTOP_APP_VERSION",
            icon = painterResource(Res.drawable.logo_nerp_mark),
            state = windowState,
        ) {
            NerpAppRoot(root)
        }
    }
}
