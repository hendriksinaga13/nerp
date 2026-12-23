package id.nerp.testing

import com.zaxxer.hikari.HikariConfig
import com.zaxxer.hikari.HikariDataSource
import id.nerp.license.LicenseCrypto
import id.nerp.server.infrastructure.config.ServerConfig
import id.nerp.server.presentation.nerpModule
import id.nerp.shared.api.ApiResponse
import id.nerp.shared.domain.Money
import id.nerp.shared.dto.BulkImportEntity
import id.nerp.shared.dto.BulkImportResultDto
import id.nerp.shared.dto.BulkImportUploadRequest
import id.nerp.shared.dto.CompanyPrintProfileDto
import id.nerp.shared.dto.CreateCustomerPaymentRequest
import id.nerp.shared.dto.CreateDeliveryOrderRequest
import id.nerp.shared.dto.CreateDocumentCommentRequest
import id.nerp.shared.dto.CreateEmployeeRequest
import id.nerp.shared.dto.CreateGoodsReceiptRequest
import id.nerp.shared.dto.CreatePayrollRunRequest
import id.nerp.shared.dto.CreatePurchaseInvoiceRequest
import id.nerp.shared.dto.CreatePurchaseOrderRequest
import id.nerp.shared.dto.CreateSalesInvoiceRequest
import id.nerp.shared.dto.CreateSalesOrderRequest
import id.nerp.shared.dto.CreateSupplierPaymentRequest
import id.nerp.shared.dto.CustomerDto
import id.nerp.shared.dto.CustomerPaymentDto
import id.nerp.shared.dto.DeliveryOrderDto
import id.nerp.shared.dto.DeliveryOrderItemRequest
import id.nerp.shared.dto.DeskSearchResultDto
import id.nerp.shared.dto.DocumentTimelineEntryDto
import id.nerp.shared.dto.EmployeeDto
import id.nerp.shared.dto.GoodsReceiptDto
import id.nerp.shared.dto.GoodsReceiptItemRequest
import id.nerp.shared.dto.LoginRequest
import id.nerp.shared.dto.LoginResponse
import id.nerp.shared.dto.PaymentAllocationRequest
import id.nerp.shared.dto.PaymentMethodDto
import id.nerp.shared.dto.PayrollRunDto
import id.nerp.shared.dto.PositionDto
import id.nerp.shared.dto.PrintableDocType
import id.nerp.shared.dto.ProductDto
import id.nerp.shared.dto.PurchaseInvoiceDto
import id.nerp.shared.dto.PurchaseInvoiceItemRequest
import id.nerp.shared.dto.PurchaseOrderDto
import id.nerp.shared.dto.PurchaseOrderItemRequest
import id.nerp.shared.dto.SalesInvoiceDto
import id.nerp.shared.dto.SalesOrderDto
import id.nerp.shared.dto.SalesOrderItemRequest
import id.nerp.shared.dto.SalesOrderType
import id.nerp.shared.dto.SupplierDto
import id.nerp.shared.dto.SupplierPaymentDto
import id.nerp.shared.dto.UpsertPrintProfileRequest
import id.nerp.shared.dto.WarehouseDto
import io.kotest.core.spec.style.FunSpec
import io.kotest.matchers.booleans.shouldBeTrue
import io.kotest.matchers.collections.shouldNotBeEmpty
import io.kotest.matchers.ints.shouldBeGreaterThan
import io.kotest.matchers.shouldBe
import io.ktor.client.HttpClient
import io.ktor.client.call.body
import io.ktor.client.plugins.contentnegotiation.ContentNegotiation
import io.ktor.client.request.get
import io.ktor.client.request.header
import io.ktor.client.request.parameter
import io.ktor.client.request.post
import io.ktor.client.request.put
import io.ktor.client.request.setBody
import io.ktor.client.statement.readRawBytes
import io.ktor.http.ContentType
import io.ktor.http.HttpHeaders
import io.ktor.http.HttpStatusCode
import io.ktor.http.contentType
import io.ktor.serialization.kotlinx.json.json
import io.ktor.server.testing.testApplication
import kotlinx.serialization.json.Json
import org.testcontainers.containers.PostgreSQLContainer
import java.io.File
import java.nio.file.Files
import java.time.LocalDate
import java.util.Base64
import java.util.UUID

/**
 * Integration Test Suite Phase B — Frappe Desk Productivity UX (Native NERP):
 * 1. V010 Company Print Profile default seed & update.
 * 2. Bulk Data Import (Excel .xlsx templates + CSV dry-run validation + atomic commit for Products/Customers/Suppliers/CoA).
 * 3. Global Search (`GET /api/v1/desk/search`) lintas modul.
 * 4. Document Activity Timeline & Comments (`POST /api/v1/desk/comments` + `GET /api/v1/desk/timeline/{type}/{id}`).
 * 5. Printable Business Documents PDF (Apache PDFBox 3) untuk seluruh 8 tipe dokumen (PO, SO, DO, SI, PI, AR Pay, AP Pay, Payroll).
 */
class PhaseBDeskProductivityIntegrationTest : FunSpec({

    val postgres = PostgreSQLContainer("postgres:16-alpine")
        .withDatabaseName("nerp_phase_b")
        .withUsername("nerp_test")
        .withPassword("nerp_test_pass")

    var dataSource: HikariDataSource? = null
    val keyPair = LicenseCrypto.generateKeyPair()
    val tempBackupDir: File = Files.createTempDirectory("nerp-phase-b-backups").toFile()
    val json = Json { ignoreUnknownKeys = true; encodeDefaults = true }

    beforeSpec {
        postgres.start()
        dataSource = HikariDataSource(
            HikariConfig().apply {
                jdbcUrl = postgres.jdbcUrl
                username = postgres.username
                password = postgres.password
                driverClassName = "org.postgresql.Driver"
                maximumPoolSize = 8
            },
        )
    }

    afterSpec {
        dataSource?.close()
        postgres.stop()
        tempBackupDir.deleteRecursively()
    }

    fun testConfig(): ServerConfig = ServerConfig(
        host = "127.0.0.1",
        port = 0,
        dbUrl = postgres.jdbcUrl,
        dbUser = postgres.username,
        dbPassword = postgres.password,
        dbPoolSize = 8,
        jwtSecret = "phase-b-test-jwt-secret-key-min-32-chars-secure!",
        jwtIssuer = "nerp-test",
        jwtAudience = "nerp-desktop",
        accessTokenTtlSeconds = 900,
        refreshTokenTtlDays = 7,
        licensePublicKeyBase64 = keyPair.publicKeyBase64,
        seedAdminPassword = "AdminPhaseB#2026",
        loginRateLimitPerMinute = 200,
        backupMasterKey = "phase-b-backup-master-key-test!",
        backupStorageDir = tempBackupDir.absolutePath,
        trustProxyHeaders = true,
    )

    suspend fun loginAdmin(client: HttpClient): LoginResponse {
        val resp = client.post("/api/v1/auth/login") {
            contentType(ContentType.Application.Json)
            setBody(LoginRequest("admin", "AdminPhaseB#2026", "fp-phase-b-test", "PhaseB-CI", "1.0.0"))
        }
        resp.status shouldBe HttpStatusCode.OK
        return resp.body<ApiResponse<LoginResponse>>().data!!
    }

    test("Phase B end-to-end: Print Profile, Bulk Import (XLSX/CSV), Global Search, Timeline Comments, dan 8 PDF Dokumen Bisnis") {
        testApplication {
            application { nerpModule(config = testConfig(), externalDataSource = dataSource) }
            val client = createClient { install(ContentNegotiation) { json(json) } }

            val login = loginAdmin(client)
            val token = login.accessToken
            val hoBranchId = login.user.defaultBranchId!!

            // 1. Company Print Profile (V010 seed + upsert)
            val initProfileResp = client.get("/api/v1/desk/print-profile") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("X-Forwarded-For", "203.0.113.42, 10.0.0.1")
                parameter("branchId", hoBranchId)
            }
            initProfileResp.status shouldBe HttpStatusCode.OK
            val initProfile = initProfileResp.body<ApiResponse<CompanyPrintProfileDto>>().data!!
            initProfile.companyName shouldBe "PT NAGA ENTERPRISE NUSANTARA"

            val upsertProfileResp = client.put("/api/v1/desk/print-profile") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(
                    UpsertPrintProfileRequest(
                        branchId = hoBranchId,
                        companyName = "PT NAGA DISTRIBUSI UTAMA",
                        tagline = "Solusi Distribusi & ERP Terpadu",
                        address = "Jl. Gatot Subroto Kav. 88, Jakarta",
                        phone = "(021) 8899-7766",
                        email = "billing@nagadistribusi.co.id",
                        taxIdNpwp = "02.345.678.9-012.000",
                        bankInfo = "BCA 880-123-4567 a.n. PT Naga Distribusi Utama",
                        footerNote = "Terima kasih atas kepercayaan bisnis Anda.",
                    ),
                )
            }
            upsertProfileResp.status shouldBe HttpStatusCode.OK
            upsertProfileResp.body<ApiResponse<CompanyPrintProfileDto>>().data!!.companyName shouldBe "PT NAGA DISTRIBUSI UTAMA"

            // 2. Bulk Import Templates (.xlsx PK ZIP magic bytes)
            for (entity in BulkImportEntity.entries) {
                val tplResp = client.get("/api/v1/import/${entity.name}/template") {
                    header(HttpHeaders.Authorization, "Bearer $token")
                }
                tplResp.status shouldBe HttpStatusCode.OK
                val bytes = tplResp.readRawBytes()
                bytes.size shouldBeGreaterThan 500
                bytes[0] shouldBe 0x50.toByte() // 'P'
                bytes[1] shouldBe 0x4B.toByte() // 'K'
            }

            // 3. Bulk Import CSV Dry-Run Validation (deteksi error tanpa menulis DB)
            val invalidProductCsv = """
                sku,name,category_code,brand_code,buy_price,sell_price,tax_rate_percent,base_uom,mid_uom,mid_multiplier,top_uom,top_multiplier,min_stock
                A,Nama Terlalu Pendek SKU,GEN,GEN,1000,1500,11,PCS,BOX,12,CTN,48,5
                SKU-BAD-UOM,Produk UoM Salah,GEN,GEN,1000,1500,11,PCS,BOX,12,CTN,10,5
            """.trimIndent()
            val dryRunResp = client.post("/api/v1/import/PRODUCTS") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(
                    BulkImportUploadRequest(
                        fileName = "products_invalid.csv",
                        contentBase64 = Base64.getEncoder().encodeToString(invalidProductCsv.toByteArray()),
                        dryRun = true,
                    ),
                )
            }
            dryRunResp.status shouldBe HttpStatusCode.OK
            val dryRunRes = dryRunResp.body<ApiResponse<BulkImportResultDto>>().data!!
            dryRunRes.totalRows shouldBe 2
            dryRunRes.failedRows shouldBe 2
            dryRunRes.importedRows shouldBe 0
            dryRunRes.errors.size shouldBe 2

            // 4. Bulk Import Actual Commit: Products, Suppliers, Customers, Chart of Accounts
            val validProductCsv = """
                sku,name,category_code,brand_code,buy_price,sell_price,tax_rate_percent,base_uom,mid_uom,mid_multiplier,top_uom,top_multiplier,min_stock,description
                SKU-DESK-01,Minyak Goreng Premium 1L,GEN,GEN,15000,18500,11,PCS,BOX,12,CTN,48,20,Produk impor massal
            """.trimIndent()
            val impProd = client.post("/api/v1/import/PRODUCTS") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(BulkImportUploadRequest("products.csv", Base64.getEncoder().encodeToString(validProductCsv.toByteArray()), dryRun = false))
            }.body<ApiResponse<BulkImportResultDto>>().data!!
            impProd.importedRows shouldBe 1
            impProd.failedRows shouldBe 0

            val validSupplierCsv = """
                code,name,city,address,phone,payment_term_days,bank_name,bank_account_no
                SUP-DESK-01,PT Pemasok Nusantara,Surabaya,Jl. Perak Barat 12,031-777888,30,Mandiri,14000998877
            """.trimIndent()
            val impSup = client.post("/api/v1/import/SUPPLIERS") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(BulkImportUploadRequest("suppliers.csv", Base64.getEncoder().encodeToString(validSupplierCsv.toByteArray()), dryRun = false))
            }.body<ApiResponse<BulkImportResultDto>>().data!!
            impSup.importedRows shouldBe 1

            val validCustomerCsv = """
                code,name,customer_group_code,branch_code,city,address,phone,credit_limit,credit_days
                CUST-DESK-01,Toko Berkah Abadi,REG,HO,Bandung,Jl. Asia Afrika 22,022-444555,50000000,30
            """.trimIndent()
            val impCust = client.post("/api/v1/import/CUSTOMERS") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(BulkImportUploadRequest("customers.csv", Base64.getEncoder().encodeToString(validCustomerCsv.toByteArray()), dryRun = false, defaultBranchId = hoBranchId))
            }.body<ApiResponse<BulkImportResultDto>>().data!!
            impCust.importedRows shouldBe 1

            val validCoaCsv = """
                code,name,account_type,normal_balance,is_postable
                6188,Beban Pencetakan & Dokumen,EXPENSE,DEBIT,true
            """.trimIndent()
            val impCoa = client.post("/api/v1/import/CHART_OF_ACCOUNTS") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(BulkImportUploadRequest("coa.csv", Base64.getEncoder().encodeToString(validCoaCsv.toByteArray()), dryRun = false))
            }.body<ApiResponse<BulkImportResultDto>>().data!!
            impCoa.importedRows shouldBe 1

            // 5. Siapkan transaksi P2P, O2C, AR/AP Payment, & Payroll untuk uji 8 PDF Dokumen Bisnis
            val product = client.get("/api/v1/master/products") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("q", "SKU-DESK-01")
            }.body<ApiResponse<List<ProductDto>>>().data!!.first()
            val baseUomId = product.uoms.first { it.isBase }.uomId

            val supplier = client.get("/api/v1/master/suppliers") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("q", "SUP-DESK-01")
            }.body<ApiResponse<List<SupplierDto>>>().data!!.first()

            val customer = client.get("/api/v1/master/customers") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("q", "CUST-DESK-01")
            }.body<ApiResponse<List<CustomerDto>>>().data!!.first()

            val warehouse = client.get("/api/v1/master/warehouses") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }.body<ApiResponse<List<WarehouseDto>>>().data!!.first()

            val payMethod = client.get("/api/v1/master/payment-methods") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }.body<ApiResponse<List<PaymentMethodDto>>>().data!!.first()

            val today = LocalDate.now().toString()

            // PO -> Approve -> GR -> PI -> AP Payment
            val po = client.post("/api/v1/purchasing/orders") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "po-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseOrderRequest(
                        branchId = hoBranchId,
                        warehouseId = warehouse.id,
                        supplierId = supplier.id,
                        orderDate = today,
                        items = listOf(PurchaseOrderItemRequest(product.id, baseUomId, "20", Money.of("15000"), taxRatePercent = "11")),
                        notes = "PO Uji Cetak PDF Phase B",
                    ),
                )
            }.body<ApiResponse<PurchaseOrderDto>>().data!!

            if (po.status.name == "PENDING_APPROVAL") {
                client.post("/api/v1/purchasing/orders/${po.id}/approve") {
                    header(HttpHeaders.Authorization, "Bearer $token")
                }.status shouldBe HttpStatusCode.OK
            }

            val gr = client.post("/api/v1/purchasing/goods-receipts") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "gr-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateGoodsReceiptRequest(
                        purchaseOrderId = po.id,
                        receiptDate = today,
                        supplierDeliveryNo = "SJ-SUP-DESK-01",
                        items = listOf(
                            GoodsReceiptItemRequest(
                                purchaseOrderItemId = po.items.first().id,
                                receivedQty = "20",
                                batchNo = "BATCH-DESK-01",
                                expiredDate = LocalDate.now().plusMonths(12).toString(),
                            ),
                        ),
                    ),
                )
            }.body<ApiResponse<GoodsReceiptDto>>().data!!

            val pi = client.post("/api/v1/purchasing/invoices") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "pi-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreatePurchaseInvoiceRequest(
                        purchaseOrderId = po.id,
                        goodsReceiptId = gr.id,
                        supplierInvoiceNo = "INV-SUP-DESK-01",
                        invoiceDate = today,
                        items = listOf(PurchaseInvoiceItemRequest(po.items.first().id, "20", Money.of("15000"))),
                    ),
                )
            }.body<ApiResponse<PurchaseInvoiceDto>>().data!!

            val apLedgerId = client.get("/api/v1/ap/ledgers") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }.body<ApiResponse<List<id.nerp.shared.dto.ApLedgerDto>>>().data!!.first { it.purchaseInvoiceId == pi.id }.id

            val apPay = client.post("/api/v1/ap/payments") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "appay-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateSupplierPaymentRequest(
                        branchId = hoBranchId,
                        supplierId = supplier.id,
                        paymentMethodId = payMethod.id,
                        paymentDate = today,
                        totalAmount = pi.grandTotal,
                        allocations = listOf(PaymentAllocationRequest(apLedgerId, pi.grandTotal)),
                    ),
                )
            }.body<ApiResponse<SupplierPaymentDto>>().data!!

            // SO -> DO -> SI -> AR Payment
            val so = client.post("/api/v1/sales/orders") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "so-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateSalesOrderRequest(
                        branchId = hoBranchId,
                        warehouseId = warehouse.id,
                        customerId = customer.id,
                        orderType = SalesOrderType.SALES_ORDER,
                        orderDate = today,
                        items = listOf(SalesOrderItemRequest(product.id, baseUomId, "5", unitPriceOverride = Money.of("18500"))),
                        notes = "SO Uji Cetak PDF Phase B",
                    ),
                )
            }.body<ApiResponse<SalesOrderDto>>().data!!

            val doDto = client.post("/api/v1/sales/deliveries") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "do-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateDeliveryOrderRequest(
                        salesOrderId = so.id,
                        deliveryDate = today,
                        driverName = "Budi Ekspedisi",
                        vehicleNo = "B 9123 NRP",
                        items = listOf(DeliveryOrderItemRequest(so.items.first().id, "5")),
                    ),
                )
            }.body<ApiResponse<DeliveryOrderDto>>().data!!

            val si = client.post("/api/v1/sales/invoices") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "si-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(CreateSalesInvoiceRequest(so.id, doDto.id, today, "Faktur Uji PDF"))
            }.body<ApiResponse<SalesInvoiceDto>>().data!!

            val arLedgerId = client.get("/api/v1/ar/ledgers") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }.body<ApiResponse<List<id.nerp.shared.dto.ArLedgerDto>>>().data!!.first { it.salesInvoiceId == si.id }.id

            val arPay = client.post("/api/v1/ar/payments") {
                header(HttpHeaders.Authorization, "Bearer $token")
                header("Idempotency-Key", "arpay-${UUID.randomUUID()}")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateCustomerPaymentRequest(
                        branchId = hoBranchId,
                        customerId = customer.id,
                        paymentMethodId = payMethod.id,
                        paymentDate = today,
                        totalAmount = si.grandTotal,
                        allocations = listOf(PaymentAllocationRequest(arLedgerId, si.grandTotal)),
                    ),
                )
            }.body<ApiResponse<CustomerPaymentDto>>().data!!

            // Employee + Payroll Run
            val position = client.get("/api/v1/hrm/positions") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }.body<ApiResponse<List<PositionDto>>>().data!!.first()

            client.post("/api/v1/hrm/employees") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(
                    CreateEmployeeRequest(
                        employeeNo = "EMP-DESK-01",
                        fullName = "Rina Kartika",
                        branchId = hoBranchId,
                        positionId = position.id,
                        hireDate = today,
                        baseSalary = Money.of("6500000"),
                    ),
                )
            }.body<ApiResponse<EmployeeDto>>().data!!

            val nowDate = LocalDate.now()
            val payroll = client.post("/api/v1/hrm/payrolls") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(
                    CreatePayrollRunRequest(
                        branchId = hoBranchId,
                        periodYear = nowDate.year,
                        periodMonth = nowDate.monthValue,
                        paymentDate = today,
                        notes = "Payroll Uji PDF Phase B",
                    ),
                )
            }.body<ApiResponse<PayrollRunDto>>().data!!

            // 6. Global Search (Awesome Bar) lintas modul
            val searchDesk = client.get("/api/v1/desk/search") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("q", "DESK-01")
            }.body<ApiResponse<List<DeskSearchResultDto>>>().data!!
            searchDesk.shouldNotBeEmpty()
            searchDesk.any { it.entityType == "PRODUCT" && it.code == "SKU-DESK-01" }.shouldBeTrue()
            searchDesk.any { it.entityType == "CUSTOMER" && it.code == "CUST-DESK-01" }.shouldBeTrue()
            searchDesk.any { it.entityType == "SUPPLIER" && it.code == "SUP-DESK-01" }.shouldBeTrue()
            searchDesk.any { it.entityType == "EMPLOYEE" && it.code == "EMP-DESK-01" }.shouldBeTrue()

            val searchPo = client.get("/api/v1/desk/search") {
                header(HttpHeaders.Authorization, "Bearer $token")
                parameter("q", po.poNo)
            }.body<ApiResponse<List<DeskSearchResultDto>>>().data!!
            searchPo.any { it.entityType == "PURCHASE_ORDER" && it.printableDocType == PrintableDocType.PURCHASE_ORDER }.shouldBeTrue()

            // 7. Activity Timeline & Comments
            val addCommentResp = client.post("/api/v1/desk/comments") {
                header(HttpHeaders.Authorization, "Bearer $token")
                contentType(ContentType.Application.Json)
                setBody(CreateDocumentCommentRequest("PURCHASE_ORDER", po.id, "Sudah konfirmasi jadwal kirim supplier besok pagi.", isInternal = true))
            }
            addCommentResp.status shouldBe HttpStatusCode.Created

            val timeline = client.get("/api/v1/desk/timeline/PURCHASE_ORDER/${po.id}") {
                header(HttpHeaders.Authorization, "Bearer $token")
            }.body<ApiResponse<List<DocumentTimelineEntryDto>>>().data!!
            timeline.any { it.entryType == "COMMENT" && it.summary.contains("jadwal kirim supplier") }.shouldBeTrue()
            timeline.any { it.entryType == "AUDIT" }.shouldBeTrue()

            // 8. Verify ALL 8 Business Document PDF Formats render valid PDF binaries (%PDF-)
            val pdfTargets = listOf(
                PrintableDocType.PURCHASE_ORDER to po.id,
                PrintableDocType.SALES_ORDER to so.id,
                PrintableDocType.DELIVERY_ORDER to doDto.id,
                PrintableDocType.SALES_INVOICE to si.id,
                PrintableDocType.PURCHASE_INVOICE to pi.id,
                PrintableDocType.CUSTOMER_PAYMENT to arPay.id,
                PrintableDocType.SUPPLIER_PAYMENT to apPay.id,
                PrintableDocType.PAYROLL_RUN to payroll.id,
            )
            for ((docType, docId) in pdfTargets) {
                val pdfResp = client.get("/api/v1/documents/${docType.name}/$docId/pdf") {
                    header(HttpHeaders.Authorization, "Bearer $token")
                }
                pdfResp.status shouldBe HttpStatusCode.OK
                val bytes = pdfResp.readRawBytes()
                bytes.size shouldBeGreaterThan 1000
                String(bytes, 0, 5, Charsets.US_ASCII) shouldBe "%PDF-"
            }
        }
    }
})
