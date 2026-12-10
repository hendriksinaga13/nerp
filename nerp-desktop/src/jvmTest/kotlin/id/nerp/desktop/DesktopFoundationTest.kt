package id.nerp.desktop

import id.nerp.desktop.infrastructure.DockerStackManager
import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.desktop.infrastructure.NerpApiClient
import id.nerp.desktop.infrastructure.ServerConnectionStore
import id.nerp.desktop.infrastructure.ServerProfileMode
import id.nerp.desktop.infrastructure.ServerUrlValidator
import id.nerp.ui.components.NerpIcon
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.shouldBe

class DesktopFoundationTest : FunSpec({

    test("Design System NERP memuat 42 ikon vector drawable lengkap (31 existing + 7 Phase 2 + 4 Master Data Phase 3)") {
        NerpIcon.entries.size shouldBe 42
    }

    test("SQLDelight in-memory store terinisialisasi bersih termasuk tabel Master Data Phase 3") {
        LocalCacheStore.openInMemory().use { cache ->
            cache.countPendingSync() shouldBe 0L
            cache.getCachedProducts() shouldBe emptyList()
            cache.getCachedCustomers() shouldBe emptyList()
            cache.getCachedWarehouses() shouldBe emptyList()
            cache.getCachedChartOfAccounts() shouldBe emptyList()
        }
    }

    test("ServerConnectionStore & ServerUrlValidator menyimpan profil Lokal/LAN/VPS HTTPS secara persisten dan dinamis di NerpApiClient") {
        LocalCacheStore.openInMemory().use { cache ->
            val store = ServerConnectionStore(cache)
            val initial = store.load(envOverride = null)
            initial.mode shouldBe ServerProfileMode.LOCAL_DOCKER
            initial.baseUrl shouldBe "http://localhost:8080"

            ServerUrlValidator.normalizeAndValidate("192.168.1.50:8080/").getOrThrow() shouldBe "http://192.168.1.50:8080"
            ServerUrlValidator.normalizeAndValidate("https://erp.naga.co.id/").getOrThrow() shouldBe "https://erp.naga.co.id"
            ServerUrlValidator.normalizeAndValidate("   ").isFailure shouldBe true

            val saved = store.save(
                mode = ServerProfileMode.VPS_HTTPS,
                rawUrl = "https://erp.naga.co.id/",
                composeProjectDir = "/opt/nerp",
            ).getOrThrow()
            saved.mode shouldBe ServerProfileMode.VPS_HTTPS
            saved.baseUrl shouldBe "https://erp.naga.co.id"
            saved.composeProjectDir shouldBe "/opt/nerp"

            val reloaded = store.load(envOverride = null)
            reloaded.baseUrl shouldBe "https://erp.naga.co.id"
            reloaded.mode shouldBe ServerProfileMode.VPS_HTTPS
            reloaded.recentUrls.first() shouldBe "https://erp.naga.co.id"

            NerpApiClient("http://localhost:8080").use { client ->
                client.currentBaseUrl() shouldBe "http://localhost:8080"
                client.updateBaseUrl("https://erp.naga.co.id/")
                client.currentBaseUrl() shouldBe "https://erp.naga.co.id"
            }
        }
    }

    test("DockerStackManager mem-parsing format output JSON compose ps (NDJSON & array)") {
        val mgr = DockerStackManager()
        val ndjson = """
            {"Name":"nerp-postgres","Service":"postgres","State":"running","Status":"Up 2 hours (healthy)","Health":"healthy"}
            {"Name":"nerp-server","Service":"nerp-server","State":"running","Status":"Up 2 hours (healthy)","Health":"healthy"}
        """.trimIndent()
        val parsed = mgr.parseComposePsJson(ndjson)
        parsed.size shouldBe 2
        parsed[0].service shouldBe "postgres"
        parsed[0].isHealthyOrRunning shouldBe true
        parsed[1].service shouldBe "nerp-server"
        parsed[1].isHealthyOrRunning shouldBe true
    }
})

