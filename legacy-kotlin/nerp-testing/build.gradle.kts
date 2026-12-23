plugins {
    alias(libs.plugins.kotlin.jvm)
    alias(libs.plugins.kotlin.serialization)
}

dependencies {
    implementation(project(":nerp-shared"))
    implementation(project(":nerp-license"))
    implementation(project(":nerp-server"))
    implementation(project(":nerp-desktop"))

    testImplementation(libs.ktor.server.test.host)
    testImplementation(libs.ktor.client.content.negotiation)
    testImplementation(libs.ktor.serialization.json)
    testImplementation(libs.hikaricp)
    testImplementation(libs.postgresql)
    testImplementation(libs.kotest.runner.junit5)
    testImplementation(libs.kotest.assertions.core)
    testImplementation(libs.mockk)
    testImplementation(libs.testcontainers.postgresql)
    testImplementation(libs.testcontainers.junit5)
    testImplementation(libs.kotlinx.coroutines.test)
    testImplementation(libs.poi.ooxml)
    testImplementation(libs.pdfbox)
}
