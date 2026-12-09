import org.jetbrains.compose.desktop.application.dsl.TargetFormat

plugins {
    alias(libs.plugins.kotlin.multiplatform)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.compose.multiplatform)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.sqldelight)
}

kotlin {
    jvm()

    sourceSets {
        val jvmMain by getting {
            dependencies {
                implementation(project(":nerp-shared"))
                implementation(project(":nerp-license"))

                implementation(compose.desktop.currentOs)
                implementation(compose.material3)
                implementation(compose.foundation)
                implementation(compose.ui)
                implementation(compose.components.resources)

                implementation(libs.kotlinx.coroutines.swing)
                implementation(libs.koin.core)
                implementation(libs.decompose)
                implementation(libs.decompose.compose)
                implementation(libs.essenty.lifecycle)

                implementation(libs.ktor.client.core)
                implementation(libs.ktor.client.cio)
                implementation(libs.ktor.client.content.negotiation)
                implementation(libs.ktor.serialization.json)
                implementation(libs.ktor.client.logging)

                implementation(libs.sqldelight.sqlite.driver)
                implementation(libs.sqldelight.coroutines)

                implementation(libs.logback.classic)
                implementation(libs.kotlin.logging)
            }
        }
        val jvmTest by getting {
            dependencies {
                implementation(compose.desktop.uiTestJUnit4)
                implementation(libs.kotest.runner.junit5)
                implementation(libs.kotest.assertions.core)
                implementation(libs.kotlinx.coroutines.test)
            }
        }
    }
}

compose.resources {
    publicResClass = true
    packageOfResClass = "id.nerp.desktop.resources"
    generateResClass = always
}

sqldelight {
    databases {
        create("NerpLocalDatabase") {
            packageName.set("id.nerp.desktop.local")
            srcDirs.setFrom("src/jvmMain/sqldelight")
        }
    }
}

compose.desktop {
    application {
        mainClass = "id.nerp.desktop.MainKt"

        nativeDistributions {
            targetFormats(TargetFormat.Dmg, TargetFormat.Msi, TargetFormat.Exe, TargetFormat.Deb)
            packageName = "NERP"
            packageVersion = "1.0.0"
            description = "Naga Enterprise Resource Planning System"
            vendor = "NAGA Enterprise"
            copyright = "© 2026 NAGA Enterprise"

            modules("java.sql", "java.naming", "java.management", "jdk.unsupported")

            windows {
                menuGroup = "NERP Enterprise"
                shortcut = true
                dirChooser = true
                iconFile.set(project.file("packaging/icons/nerp.ico"))
            }
            linux {
                packageName = "nerp-enterprise"
                iconFile.set(project.file("packaging/icons/nerp.png"))
            }
            macOS {
                bundleID = "id.nerp.desktop"
            }
        }
    }
}
