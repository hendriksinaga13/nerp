package id.nerp.desktop

import id.nerp.desktop.infrastructure.LocalCacheStore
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
})
