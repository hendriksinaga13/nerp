package id.nerp.server.presentation

import id.nerp.server.infrastructure.config.ServerConfig
import io.github.oshai.kotlinlogging.KotlinLogging
import io.ktor.server.engine.embeddedServer
import io.ktor.server.netty.Netty

private val logger = KotlinLogging.logger {}

fun main() {
    val config = ServerConfig.fromEnv()
    logger.info { "Memulai NERP Backend API Server v${config.serverVersion} pada ${config.host}:${config.port}" }
    logger.info { "Sumber License Public Key (Ed25519): ${config.licensePublicKeySource}" }
    embeddedServer(Netty, host = config.host, port = config.port) {
        nerpModule(config)
    }.start(wait = true)
}
