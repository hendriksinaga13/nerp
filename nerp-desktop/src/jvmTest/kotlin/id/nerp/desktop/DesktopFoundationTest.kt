package id.nerp.desktop

import id.nerp.desktop.infrastructure.LocalCacheStore
import id.nerp.ui.components.NerpIcon
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.shouldBe

class DesktopFoundationTest : FunSpec({

    test("Design System NERP memuat 38 ikon vector drawable lengkap (31 existing + 7 fondasi)") {
        NerpIcon.entries.size shouldBe 38
    }

    test("SQLDelight in-memory store terinisialisasi bersih") {
        LocalCacheStore.openInMemory().use { cache ->
            cache.countPendingSync() shouldBe 0L
        }
    }
})
