package id.nerp.server.application

import id.nerp.server.domain.AuditLogRecord
import id.nerp.server.domain.AuditLogRepository
import id.nerp.server.domain.AuthPrincipal
import id.nerp.server.domain.BranchAccessDeniedException
import id.nerp.server.domain.ForbiddenException
import id.nerp.server.domain.NotFoundException
import id.nerp.server.domain.RequestContext
import id.nerp.server.domain.ValidationException
import id.nerp.server.infrastructure.export.DocumentPdfRenderer
import id.nerp.server.infrastructure.export.PrintableDocumentColumn
import id.nerp.server.infrastructure.export.PrintableDocumentPayload
import id.nerp.server.infrastructure.persistence.JooqTransactionManager
import id.nerp.shared.domain.Permission
import id.nerp.shared.dto.CompanyPrintProfileDto
import id.nerp.shared.dto.CreateDocumentCommentRequest
import id.nerp.shared.dto.DeskSearchResultDto
import id.nerp.shared.dto.DocumentTimelineEntryDto
import id.nerp.shared.dto.PrintableDocType
import id.nerp.shared.dto.UpsertPrintProfileRequest
import java.math.BigDecimal
import java.time.OffsetDateTime
import java.time.ZoneOffset
import java.util.UUID

/**
 * Layanan Produktivitas Frappe Desk Native NERP (Phase B):
 * 1. Global Search lintas modul untuk Awesome Bar (`Ctrl+K`) dengan RBAC & isolasi cabang.
 * 2. Activity Timeline & Komentar Kolaborasi Dokumen (`document_comments` + `audit_logs`).
 * 3. Profil Kop Surat per cabang & Cetak Dokumen Bisnis PDF (Apache PDFBox 3).
 */
class DeskProductivityService(
    private val tx: JooqTransactionManager,
    private val auditRepo: AuditLogRepository,
) {
    private val dsl get() = tx.dsl()

    private fun AuthPrincipal.hasPerm(p: Permission): Boolean =
        isSuperAdmin || hasPermission(p.code)

    private fun AuthPrincipal.assertBranch(branchId: UUID?) {
        if (branchId != null && !canAccessBranch(branchId)) {
            throw BranchAccessDeniedException("Tidak berhak mengakses dokumen cabang tersebut.")
        }
    }

    // =========================================================================
    // 1. Global Search (Awesome Bar Ctrl+K)
    // =========================================================================

    fun globalSearch(principal: AuthPrincipal, rawQuery: String, limit: Int = 24): List<DeskSearchResultDto> {
        val q = rawQuery.trim()
        if (q.length < 2) return emptyList()
        val pattern = "%$q%"
        val perGroup = (limit / 4).coerceIn(3, 8)
        val results = mutableListOf<DeskSearchResultDto>()

        if (principal.hasPerm(Permission.MASTER_PRODUCT_VIEW)) {
            dsl.fetch(
                """
                SELECT p.id, p.sku, p.name, COALESCE(c.name, '-') AS cat_name, p.default_sell_price
                FROM products p
                LEFT JOIN categories c ON c.id = p.category_id
                WHERE p.sku ILIKE ? OR p.name ILIKE ?
                ORDER BY p.sku ASC
                LIMIT ?
                """.trimIndent(),
                pattern, pattern, perGroup,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "PRODUCT",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("sku", String::class.java),
                    title = r.get("name", String::class.java),
                    subtitle = "Produk • ${r.get("cat_name", String::class.java)} • Jual ${DocumentPdfRenderer.formatMoneyId(r.get("default_sell_price", BigDecimal::class.java))}",
                    moduleHint = "MasterData:Products",
                )
            }
        }

        if (principal.hasPerm(Permission.MASTER_CUSTOMER_VIEW)) {
            val branchFilter = if (principal.isSuperAdmin) "" else "AND c.branch_id = ANY(?)"
            val args = if (principal.isSuperAdmin) arrayOf<Any>(pattern, pattern, perGroup)
            else arrayOf<Any>(pattern, pattern, principal.branchIds.toTypedArray(), perGroup)
            dsl.fetch(
                """
                SELECT c.id, c.code, c.name, COALESCE(c.city, '-') AS city
                FROM customers c
                WHERE (c.code ILIKE ? OR c.name ILIKE ?) $branchFilter
                ORDER BY c.code ASC
                LIMIT ?
                """.trimIndent(),
                *args,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "CUSTOMER",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("code", String::class.java),
                    title = r.get("name", String::class.java),
                    subtitle = "Pelanggan • ${r.get("city", String::class.java)}",
                    moduleHint = "MasterData:Customers",
                )
            }
        }

        if (principal.hasPerm(Permission.MASTER_SUPPLIER_VIEW)) {
            dsl.fetch(
                """
                SELECT id, code, name, COALESCE(city, '-') AS city
                FROM suppliers
                WHERE code ILIKE ? OR name ILIKE ?
                ORDER BY code ASC
                LIMIT ?
                """.trimIndent(),
                pattern, pattern, perGroup,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "SUPPLIER",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("code", String::class.java),
                    title = r.get("name", String::class.java),
                    subtitle = "Supplier • ${r.get("city", String::class.java)}",
                    moduleHint = "MasterData:Suppliers",
                )
            }
        }

        if (principal.hasPerm(Permission.PURCHASING_ORDER_VIEW)) {
            val branchFilter = if (principal.isSuperAdmin) "" else "AND po.branch_id = ANY(?)"
            val args = if (principal.isSuperAdmin) arrayOf<Any>(pattern, pattern, perGroup)
            else arrayOf<Any>(pattern, pattern, principal.branchIds.toTypedArray(), perGroup)
            dsl.fetch(
                """
                SELECT po.id, po.po_no, s.name AS sup_name, po.status, po.grand_total
                FROM purchase_orders po
                JOIN suppliers s ON s.id = po.supplier_id
                WHERE (po.po_no ILIKE ? OR s.name ILIKE ?) $branchFilter
                ORDER BY po.order_date DESC
                LIMIT ?
                """.trimIndent(),
                *args,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "PURCHASE_ORDER",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("po_no", String::class.java),
                    title = "PO — ${r.get("sup_name", String::class.java)}",
                    subtitle = "${r.get("status", String::class.java)} • ${DocumentPdfRenderer.formatMoneyId(r.get("grand_total", BigDecimal::class.java))}",
                    moduleHint = "Purchasing",
                    printableDocType = PrintableDocType.PURCHASE_ORDER,
                )
            }
        }

        if (principal.hasPerm(Permission.SALES_ORDER_VIEW)) {
            val branchFilter = if (principal.isSuperAdmin) "" else "AND so.branch_id = ANY(?)"
            val args = if (principal.isSuperAdmin) arrayOf<Any>(pattern, pattern, perGroup)
            else arrayOf<Any>(pattern, pattern, principal.branchIds.toTypedArray(), perGroup)
            dsl.fetch(
                """
                SELECT so.id, so.so_no, c.name AS cust_name, so.status, so.grand_total
                FROM sales_orders so
                JOIN customers c ON c.id = so.customer_id
                WHERE (so.so_no ILIKE ? OR c.name ILIKE ?) $branchFilter
                ORDER BY so.order_date DESC
                LIMIT ?
                """.trimIndent(),
                *args,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "SALES_ORDER",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("so_no", String::class.java),
                    title = "SO — ${r.get("cust_name", String::class.java)}",
                    subtitle = "${r.get("status", String::class.java)} • ${DocumentPdfRenderer.formatMoneyId(r.get("grand_total", BigDecimal::class.java))}",
                    moduleHint = "Sales",
                    printableDocType = PrintableDocType.SALES_ORDER,
                )
            }

            val siArgs = if (principal.isSuperAdmin) arrayOf<Any>(pattern, pattern, perGroup)
            else arrayOf<Any>(pattern, pattern, principal.branchIds.toTypedArray(), perGroup)
            val siBranchFilter = if (principal.isSuperAdmin) "" else "AND si.branch_id = ANY(?)"
            dsl.fetch(
                """
                SELECT si.id, si.si_no, c.name AS cust_name, si.status, si.grand_total
                FROM sales_invoices si
                JOIN customers c ON c.id = si.customer_id
                WHERE (si.si_no ILIKE ? OR c.name ILIKE ?) $siBranchFilter
                ORDER BY si.invoice_date DESC
                LIMIT ?
                """.trimIndent(),
                *siArgs,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "SALES_INVOICE",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("si_no", String::class.java),
                    title = "Faktur Jual — ${r.get("cust_name", String::class.java)}",
                    subtitle = "${r.get("status", String::class.java)} • ${DocumentPdfRenderer.formatMoneyId(r.get("grand_total", BigDecimal::class.java))}",
                    moduleHint = "Receivable",
                    printableDocType = PrintableDocType.SALES_INVOICE,
                )
            }
        }

        if (principal.hasPerm(Permission.FINANCE_JOURNAL_VIEW)) {
            val branchFilter = if (principal.isSuperAdmin) "" else "AND je.branch_id = ANY(?)"
            val args = if (principal.isSuperAdmin) arrayOf<Any>(pattern, pattern, perGroup)
            else arrayOf<Any>(pattern, pattern, principal.branchIds.toTypedArray(), perGroup)
            dsl.fetch(
                """
                SELECT je.id, je.journal_no, je.description, je.total_debit
                FROM journal_entries je
                WHERE (je.journal_no ILIKE ? OR je.description ILIKE ?) $branchFilter
                ORDER BY je.entry_date DESC
                LIMIT ?
                """.trimIndent(),
                *args,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "JOURNAL_ENTRY",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("journal_no", String::class.java),
                    title = r.get("description", String::class.java),
                    subtitle = "Jurnal GL • ${DocumentPdfRenderer.formatMoneyId(r.get("total_debit", BigDecimal::class.java))}",
                    moduleHint = "Finance:Journals",
                )
            }
        }

        if (principal.hasPerm(Permission.HRM_EMPLOYEE_VIEW)) {
            val branchFilter = if (principal.isSuperAdmin) "" else "AND e.branch_id = ANY(?)"
            val args = if (principal.isSuperAdmin) arrayOf<Any>(pattern, pattern, perGroup)
            else arrayOf<Any>(pattern, pattern, principal.branchIds.toTypedArray(), perGroup)
            dsl.fetch(
                """
                SELECT e.id, e.employee_no, e.full_name, e.employment_status
                FROM employees e
                WHERE (e.employee_no ILIKE ? OR e.full_name ILIKE ?) $branchFilter
                ORDER BY e.employee_no ASC
                LIMIT ?
                """.trimIndent(),
                *args,
            ).forEach { r ->
                results += DeskSearchResultDto(
                    entityType = "EMPLOYEE",
                    entityId = r.get("id", UUID::class.java).toString(),
                    code = r.get("employee_no", String::class.java),
                    title = r.get("full_name", String::class.java),
                    subtitle = "Karyawan • ${r.get("employment_status", String::class.java)}",
                    moduleHint = "Hrm:Employees",
                )
            }
        }

        return results.take(limit)
    }

    // =========================================================================
    // 2. Activity Timeline & Document Comments
    // =========================================================================

    fun getTimeline(entityTypeRaw: String, entityIdRaw: String): List<DocumentTimelineEntryDto> {
        val entityType = entityTypeRaw.trim().uppercase()
        val entityId = entityIdRaw.trim()
        if (entityType.isEmpty() || entityId.isEmpty()) {
            throw ValidationException("entityType dan entityId wajib diisi.")
        }

        val comments = dsl.fetch(
            """
            SELECT id, author_name, author_username, comment_text, is_internal, created_at
            FROM document_comments
            WHERE entity_type = ? AND entity_id = ?
            ORDER BY created_at DESC
            LIMIT 100
            """.trimIndent(),
            entityType, entityId,
        ).map { r ->
            DocumentTimelineEntryDto(
                id = r.get("id", UUID::class.java).toString(),
                entryType = "COMMENT",
                authorName = r.get("author_name", String::class.java),
                authorUsername = r.get("author_username", String::class.java),
                summary = r.get("comment_text", String::class.java),
                detail = if (r.get("is_internal", Boolean::class.java)) "Catatan Internal" else "Catatan Umum",
                isInternal = r.get("is_internal", Boolean::class.java),
                occurredAt = r.get("created_at", OffsetDateTime::class.java).toString(),
            )
        }

        val audits = dsl.fetch(
            """
            SELECT id, COALESCE(username, 'SYSTEM') AS username, module, action, result, occurred_at
            FROM audit_logs
            WHERE document_id = ?
            ORDER BY occurred_at DESC
            LIMIT 50
            """.trimIndent(),
            entityId,
        ).map { r ->
            val mod = r.get("module", String::class.java)
            val act = r.get("action", String::class.java)
            val res = r.get("result", String::class.java)
            val uname = r.get("username", String::class.java)
            DocumentTimelineEntryDto(
                id = r.get("id", UUID::class.java).toString(),
                entryType = "AUDIT",
                authorName = uname,
                authorUsername = uname,
                summary = "[$mod] $act ($res)",
                detail = "Jejak Audit Sistem",
                isInternal = true,
                occurredAt = r.get("occurred_at", OffsetDateTime::class.java).toString(),
            )
        }

        return (comments + audits).sortedByDescending { it.occurredAt }
    }

    fun addComment(req: CreateDocumentCommentRequest, ctx: RequestContext): DocumentTimelineEntryDto {
        val principal = requireNotNull(ctx.principal)
        val entityType = req.entityType.trim().uppercase()
        val entityId = req.entityId.trim()
        val text = req.commentText.trim()
        if (entityType.length < 2 || entityId.isEmpty()) {
            throw ValidationException("entityType dan entityId wajib diisi.")
        }
        if (text.length < 2 || text.length > 2000) {
            throw ValidationException("Komentar harus antara 2 hingga 2000 karakter.")
        }

        val authorFullName = dsl.fetchOne("SELECT full_name FROM users WHERE id = ?", principal.userId)
            ?.get("full_name", String::class.java)
            ?: principal.username

        val id = UUID.randomUUID()
        val now = OffsetDateTime.now(ZoneOffset.UTC)
        return tx.inTransaction {
            dsl.execute(
                """
                INSERT INTO document_comments (id, entity_type, entity_id, author_user_id, author_username, author_name, comment_text, is_internal, created_at)
                VALUES (?, ?, ?, ?, ?, ?, ?, ?, NOW())
                """.trimIndent(),
                id, entityType, entityId, principal.userId, principal.username, authorFullName, text, req.isInternal,
            )
            auditRepo.append(
                AuditLogRecord(
                    id = UUID.randomUUID(),
                    occurredAt = now,
                    userId = principal.userId,
                    username = principal.username,
                    ipAddress = ctx.ipAddress,
                    sessionId = ctx.requestId,
                    module = "DESK_COMMENT",
                    action = "COMMENT_$entityType",
                    documentId = entityId,
                    beforeValue = null,
                    afterValue = """{"commentId":"$id","internal":${req.isInternal}}""",
                    result = "SUCCESS",
                ),
            )
            DocumentTimelineEntryDto(
                id = id.toString(),
                entryType = "COMMENT",
                authorName = authorFullName,
                authorUsername = principal.username,
                summary = text,
                detail = if (req.isInternal) "Catatan Internal" else "Catatan Umum",
                isInternal = req.isInternal,
                occurredAt = now.toString(),
            )
        }
    }

    // =========================================================================
    // 3. Company Print Profile & Business Document PDF Rendering
    // =========================================================================

    fun getPrintProfile(branchId: UUID? = null): CompanyPrintProfileDto {
        val row = if (branchId != null) {
            dsl.fetchOne(
                "SELECT id, branch_id, company_name, tagline, address, phone, email, tax_id_npwp, bank_info, footer_note FROM company_print_profiles WHERE branch_id = ?",
                branchId,
            )
        } else null
            ?: dsl.fetchOne(
                "SELECT id, branch_id, company_name, tagline, address, phone, email, tax_id_npwp, bank_info, footer_note FROM company_print_profiles ORDER BY updated_at DESC LIMIT 1",
            )

        return if (row != null) {
            CompanyPrintProfileDto(
                id = row.get("id", UUID::class.java).toString(),
                branchId = row.get("branch_id", UUID::class.java)?.toString(),
                companyName = row.get("company_name", String::class.java),
                tagline = row.get("tagline", String::class.java),
                address = row.get("address", String::class.java),
                phone = row.get("phone", String::class.java),
                email = row.get("email", String::class.java),
                taxIdNpwp = row.get("tax_id_npwp", String::class.java),
                bankInfo = row.get("bank_info", String::class.java),
                footerNote = row.get("footer_note", String::class.java),
            )
        } else {
            CompanyPrintProfileDto(
                id = "default",
                branchId = branchId?.toString(),
                companyName = "PT NAGA ENTERPRISE NUSANTARA",
                tagline = "Naga Enterprise Resource Planning System",
                address = "Head Office",
                phone = null,
                email = null,
                taxIdNpwp = null,
                bankInfo = null,
                footerNote = "Dokumen dicetak secara elektronik melalui NERP.",
            )
        }
    }

    fun upsertPrintProfile(req: UpsertPrintProfileRequest, ctx: RequestContext): CompanyPrintProfileDto {
        val principal = requireNotNull(ctx.principal)
        val companyName = req.companyName.trim()
        if (companyName.length < 2) throw ValidationException("Nama perusahaan minimal 2 karakter.")
        val branchUuid = req.branchId?.takeIf { it.isNotBlank() }?.let { NerpServiceSupport.parseUuid(it, "branchId") }
            ?: dsl.fetchOne("SELECT id FROM branches ORDER BY is_head_office DESC, code ASC LIMIT 1")?.get("id", UUID::class.java)
            ?: throw NotFoundException("Cabang tidak ditemukan.")
        principal.assertBranch(branchUuid)

        val id = UUID.randomUUID()
        return tx.inTransaction {
            dsl.execute(
                """
                INSERT INTO company_print_profiles (
                    id, branch_id, company_name, tagline, address, phone, email, tax_id_npwp, bank_info, footer_note, updated_at, updated_by
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, NOW(), ?)
                ON CONFLICT (branch_id) DO UPDATE SET
                    company_name = EXCLUDED.company_name,
                    tagline = EXCLUDED.tagline,
                    address = EXCLUDED.address,
                    phone = EXCLUDED.phone,
                    email = EXCLUDED.email,
                    tax_id_npwp = EXCLUDED.tax_id_npwp,
                    bank_info = EXCLUDED.bank_info,
                    footer_note = EXCLUDED.footer_note,
                    updated_at = NOW(),
                    updated_by = EXCLUDED.updated_by
                """.trimIndent(),
                id, branchUuid, companyName, req.tagline?.trim(), req.address?.trim(), req.phone?.trim(),
                req.email?.trim(), req.taxIdNpwp?.trim(), req.bankInfo?.trim(), req.footerNote?.trim(), principal.userId,
            )
            getPrintProfile(branchUuid)
        }
    }

    fun renderDocumentPdf(
        principal: AuthPrincipal,
        docType: PrintableDocType,
        idRaw: String,
    ): Pair<String, ByteArray> {
        val requiredPerm = when (docType) {
            PrintableDocType.PURCHASE_ORDER, PrintableDocType.PURCHASE_INVOICE -> Permission.PURCHASING_ORDER_VIEW
            PrintableDocType.SALES_ORDER, PrintableDocType.DELIVERY_ORDER, PrintableDocType.SALES_INVOICE -> Permission.SALES_ORDER_VIEW
            PrintableDocType.CUSTOMER_PAYMENT -> Permission.AR_RECEIVABLE_VIEW
            PrintableDocType.SUPPLIER_PAYMENT -> Permission.AP_PAYABLE_VIEW
            PrintableDocType.PAYROLL_RUN -> Permission.HRM_EMPLOYEE_VIEW
        }
        if (!principal.hasPerm(requiredPerm)) {
            throw ForbiddenException(message = "Izin '${requiredPerm.code}' diperlukan untuk mencetak ${docType.label}.")
        }
        val docId = NerpServiceSupport.parseUuid(idRaw, "id")
        val payload = when (docType) {
            PrintableDocType.PURCHASE_ORDER -> buildPurchaseOrderPayload(principal, docId)
            PrintableDocType.SALES_ORDER -> buildSalesOrderPayload(principal, docId)
            PrintableDocType.DELIVERY_ORDER -> buildDeliveryOrderPayload(principal, docId)
            PrintableDocType.SALES_INVOICE -> buildSalesInvoicePayload(principal, docId)
            PrintableDocType.PURCHASE_INVOICE -> buildPurchaseInvoicePayload(principal, docId)
            PrintableDocType.CUSTOMER_PAYMENT -> buildCustomerPaymentPayload(principal, docId)
            PrintableDocType.SUPPLIER_PAYMENT -> buildSupplierPaymentPayload(principal, docId)
            PrintableDocType.PAYROLL_RUN -> buildPayrollRunPayload(principal, docId)
        }
        val safeNo = payload.docNumber.replace(Regex("[^A-Za-z0-9._-]"), "_")
        val fileName = "NERP_${docType.filePrefix}_$safeNo.pdf"
        return fileName to DocumentPdfRenderer.render(payload)
    }

    private fun buildPurchaseOrderPayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT po.po_no, po.branch_id, po.order_date, po.expected_date, po.status, po.subtotal, po.tax_total, po.grand_total, po.notes,
                   s.name AS sup_name, s.address AS sup_addr, s.city AS sup_city, s.phone AS sup_phone,
                   w.code AS wh_code, w.name AS wh_name
            FROM purchase_orders po
            JOIN suppliers s ON s.id = po.supplier_id
            JOIN warehouses w ON w.id = po.warehouse_id
            WHERE po.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Purchase Order tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val items = dsl.fetch(
            """
            SELECT p.sku, p.name AS prod_name, u.code AS uom_code, i.ordered_qty, i.unit_price, i.tax_amount, i.line_total
            FROM purchase_order_items i
            JOIN products p ON p.id = i.product_id
            JOIN uoms u ON u.id = i.uom_id
            WHERE i.po_id = ?
            ORDER BY p.sku ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "PURCHASE ORDER",
            docNumber = h.get("po_no", String::class.java),
            docDate = h.get("order_date").toString(),
            statusLabel = h.get("status", String::class.java),
            profile = getPrintProfile(branchId),
            partyLabel = "Kepada Supplier",
            partyName = h.get("sup_name", String::class.java),
            partyDetails = listOfNotNull(
                h.get("sup_addr", String::class.java),
                h.get("sup_city", String::class.java),
                h.get("sup_phone", String::class.java)?.let { "Telp: $it" },
            ),
            metaPairs = listOfNotNull(
                "Gudang" to "${h.get("wh_code", String::class.java)} - ${h.get("wh_name", String::class.java)}",
                h.get("expected_date")?.let { "Est. Tiba" to it.toString() },
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.5f),
                PrintableDocumentColumn("SKU", 1.5f),
                PrintableDocumentColumn("Deskripsi Produk", 3.3f),
                PrintableDocumentColumn("Qty", 1.1f, alignRight = true),
                PrintableDocumentColumn("Harga Satuan", 1.8f, alignRight = true),
                PrintableDocumentColumn("Subtotal", 1.8f, alignRight = true),
            ),
            rows = items.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("sku", String::class.java),
                    r.get("prod_name", String::class.java),
                    "${DocumentPdfRenderer.formatQty(r.get("ordered_qty", BigDecimal::class.java))} ${r.get("uom_code", String::class.java)}",
                    DocumentPdfRenderer.formatMoneyId(r.get("unit_price", BigDecimal::class.java)),
                    DocumentPdfRenderer.formatMoneyId(r.get("line_total", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Subtotal" to DocumentPdfRenderer.formatMoneyId(h.get("subtotal", BigDecimal::class.java)),
                "PPN / Pajak" to DocumentPdfRenderer.formatMoneyId(h.get("tax_total", BigDecimal::class.java)),
                "GRAND TOTAL" to DocumentPdfRenderer.formatMoneyId(h.get("grand_total", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java),
            signatureLabels = listOf("Bagian Pembelian", "Manajer Persetujuan", "Konfirmasi Supplier"),
        )
    }

    private fun buildSalesOrderPayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT so.so_no, so.branch_id, so.order_date, so.order_type, so.status,
                   so.subtotal, so.discount_total, so.tax_total, so.grand_total, so.notes,
                   c.name AS cust_name, c.address AS cust_addr, c.city AS cust_city, c.phone AS cust_phone,
                   w.code AS wh_code, w.name AS wh_name
            FROM sales_orders so
            JOIN customers c ON c.id = so.customer_id
            JOIN warehouses w ON w.id = so.warehouse_id
            WHERE so.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Sales Order tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val items = dsl.fetch(
            """
            SELECT p.sku, p.name AS prod_name, u.code AS uom_code, i.ordered_qty, i.unit_price, i.discount_amount, i.line_total
            FROM sales_order_items i
            JOIN products p ON p.id = i.product_id
            JOIN uoms u ON u.id = i.uom_id
            WHERE i.so_id = ?
            ORDER BY p.sku ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "SALES ORDER",
            docNumber = h.get("so_no", String::class.java),
            docDate = h.get("order_date").toString(),
            statusLabel = h.get("status", String::class.java),
            profile = getPrintProfile(branchId),
            partyLabel = "Kepada Pelanggan",
            partyName = h.get("cust_name", String::class.java),
            partyDetails = listOfNotNull(
                h.get("cust_addr", String::class.java),
                h.get("cust_city", String::class.java),
                h.get("cust_phone", String::class.java)?.let { "Telp: $it" },
            ),
            metaPairs = listOf(
                "Tipe Order" to h.get("order_type", String::class.java),
                "Gudang" to "${h.get("wh_code", String::class.java)} - ${h.get("wh_name", String::class.java)}",
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.5f),
                PrintableDocumentColumn("SKU", 1.4f),
                PrintableDocumentColumn("Produk", 3.1f),
                PrintableDocumentColumn("Qty", 1.2f, alignRight = true),
                PrintableDocumentColumn("Harga", 1.7f, alignRight = true),
                PrintableDocumentColumn("Diskon", 1.3f, alignRight = true),
                PrintableDocumentColumn("Total", 1.8f, alignRight = true),
            ),
            rows = items.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("sku", String::class.java),
                    r.get("prod_name", String::class.java),
                    "${DocumentPdfRenderer.formatQty(r.get("ordered_qty", BigDecimal::class.java))} ${r.get("uom_code", String::class.java)}",
                    DocumentPdfRenderer.formatMoneyId(r.get("unit_price", BigDecimal::class.java)),
                    DocumentPdfRenderer.formatMoneyId(r.get("discount_amount", BigDecimal::class.java)),
                    DocumentPdfRenderer.formatMoneyId(r.get("line_total", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Subtotal" to DocumentPdfRenderer.formatMoneyId(h.get("subtotal", BigDecimal::class.java)),
                "Total Diskon" to DocumentPdfRenderer.formatMoneyId(h.get("discount_total", BigDecimal::class.java)),
                "PPN / Pajak" to DocumentPdfRenderer.formatMoneyId(h.get("tax_total", BigDecimal::class.java)),
                "GRAND TOTAL" to DocumentPdfRenderer.formatMoneyId(h.get("grand_total", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java),
            signatureLabels = listOf("Sales / Admin", "Disetujui Oleh", "Tanda Tangan Pelanggan"),
        )
    }

    private fun buildDeliveryOrderPayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT d.do_no, d.branch_id, d.delivery_date, d.status, d.driver_name, d.vehicle_no, d.notes,
                   so.so_no, c.name AS cust_name, c.address AS cust_addr, c.city AS cust_city, c.phone AS cust_phone,
                   w.code AS wh_code, w.name AS wh_name
            FROM delivery_orders d
            JOIN sales_orders so ON so.id = d.sales_order_id
            JOIN customers c ON c.id = so.customer_id
            JOIN warehouses w ON w.id = d.warehouse_id
            WHERE d.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Surat Jalan (DO) tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val items = dsl.fetch(
            """
            SELECT p.sku, p.name AS prod_name, u.code AS uom_code, i.delivered_qty, i.delivered_qty_base
            FROM delivery_order_items i
            JOIN products p ON p.id = i.product_id
            JOIN uoms u ON u.id = i.uom_id
            WHERE i.delivery_order_id = ?
            ORDER BY p.sku ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "SURAT JALAN (DELIVERY ORDER)",
            docNumber = h.get("do_no", String::class.java),
            docDate = h.get("delivery_date").toString(),
            statusLabel = h.get("status", String::class.java),
            profile = getPrintProfile(branchId),
            partyLabel = "Dikirim Kepada",
            partyName = h.get("cust_name", String::class.java),
            partyDetails = listOfNotNull(
                h.get("cust_addr", String::class.java),
                h.get("cust_city", String::class.java),
                h.get("cust_phone", String::class.java)?.let { "Telp: $it" },
            ),
            metaPairs = listOfNotNull(
                "Ref. SO" to h.get("so_no", String::class.java),
                "Gudang" to "${h.get("wh_code", String::class.java)} - ${h.get("wh_name", String::class.java)}",
                h.get("driver_name", String::class.java)?.takeIf { it.isNotBlank() }?.let { "Pengemudi" to it },
                h.get("vehicle_no", String::class.java)?.takeIf { it.isNotBlank() }?.let { "No. Kendaraan" to it },
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.6f),
                PrintableDocumentColumn("SKU", 1.8f),
                PrintableDocumentColumn("Nama Barang", 4.6f),
                PrintableDocumentColumn("Qty Kirim", 1.5f, alignRight = true),
                PrintableDocumentColumn("Qty Base", 1.5f, alignRight = true),
            ),
            rows = items.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("sku", String::class.java),
                    r.get("prod_name", String::class.java),
                    "${DocumentPdfRenderer.formatQty(r.get("delivered_qty", BigDecimal::class.java))} ${r.get("uom_code", String::class.java)}",
                    DocumentPdfRenderer.formatQty(r.get("delivered_qty_base", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "TOTAL BARIS BARANG" to "${items.size} item",
            ),
            notes = h.get("notes", String::class.java) ?: "Barang telah diterima dalam keadaan baik dan lengkap.",
            signatureLabels = listOf("Kepala Gudang", "Pengemudi / Ekspedisi", "Penerima (Cap & TTD)"),
        )
    }

    private fun buildSalesInvoicePayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT si.si_no, si.branch_id, si.invoice_date, si.due_date, si.status,
                   si.subtotal, si.discount_total, si.tax_total, si.grand_total, si.notes,
                   so.so_no, d.do_no,
                   c.name AS cust_name, c.address AS cust_addr, c.city AS cust_city, c.npwp AS cust_npwp
            FROM sales_invoices si
            JOIN sales_orders so ON so.id = si.sales_order_id
            JOIN delivery_orders d ON d.id = si.delivery_order_id
            JOIN customers c ON c.id = si.customer_id
            WHERE si.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Faktur Penjualan (SI) tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val items = dsl.fetch(
            """
            SELECT p.sku, p.name AS prod_name, u.code AS uom_code, di.delivered_qty, soi.unit_price,
                   (di.delivered_qty * soi.unit_price) AS gross_line
            FROM sales_invoices si
            JOIN delivery_order_items di ON di.delivery_order_id = si.delivery_order_id
            JOIN sales_order_items soi ON soi.id = di.sales_order_item_id
            JOIN products p ON p.id = di.product_id
            JOIN uoms u ON u.id = di.uom_id
            WHERE si.id = ?
            ORDER BY p.sku ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "FAKTUR PENJUALAN (INVOICE)",
            docNumber = h.get("si_no", String::class.java),
            docDate = h.get("invoice_date").toString(),
            statusLabel = h.get("status", String::class.java),
            profile = getPrintProfile(branchId),
            partyLabel = "Ditagihkan Kepada",
            partyName = h.get("cust_name", String::class.java),
            partyDetails = listOfNotNull(
                h.get("cust_addr", String::class.java),
                h.get("cust_city", String::class.java),
                h.get("cust_npwp", String::class.java)?.takeIf { it.isNotBlank() }?.let { "NPWP: $it" },
            ),
            metaPairs = listOf(
                "Jatuh Tempo" to h.get("due_date").toString(),
                "Ref. SO" to h.get("so_no", String::class.java),
                "Ref. Surat Jalan" to h.get("do_no", String::class.java),
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.5f),
                PrintableDocumentColumn("SKU", 1.5f),
                PrintableDocumentColumn("Nama Barang", 3.5f),
                PrintableDocumentColumn("Qty", 1.2f, alignRight = true),
                PrintableDocumentColumn("Harga", 1.6f, alignRight = true),
                PrintableDocumentColumn("Jumlah", 1.7f, alignRight = true),
            ),
            rows = items.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("sku", String::class.java),
                    r.get("prod_name", String::class.java),
                    "${DocumentPdfRenderer.formatQty(r.get("delivered_qty", BigDecimal::class.java))} ${r.get("uom_code", String::class.java)}",
                    DocumentPdfRenderer.formatMoneyId(r.get("unit_price", BigDecimal::class.java)),
                    DocumentPdfRenderer.formatMoneyId(r.get("gross_line", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Subtotal" to DocumentPdfRenderer.formatMoneyId(h.get("subtotal", BigDecimal::class.java)),
                "Diskon" to DocumentPdfRenderer.formatMoneyId(h.get("discount_total", BigDecimal::class.java)),
                "PPN" to DocumentPdfRenderer.formatMoneyId(h.get("tax_total", BigDecimal::class.java)),
                "TOTAL TAGIHAN" to DocumentPdfRenderer.formatMoneyId(h.get("grand_total", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java),
            signatureLabels = listOf("Bagian Keuangan / AR", "Manajer Cabang", "Penerima Faktur"),
        )
    }

    private fun buildPurchaseInvoicePayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT pi.pi_no, pi.supplier_invoice_no, pi.branch_id, pi.invoice_date, pi.due_date, pi.status,
                   pi.subtotal, pi.tax_total, pi.grand_total, pi.notes,
                   po.po_no, gr.gr_no,
                   s.name AS sup_name, s.address AS sup_addr, s.city AS sup_city, s.npwp AS sup_npwp
            FROM purchase_invoices pi
            JOIN purchase_orders po ON po.id = pi.purchase_order_id
            JOIN goods_receipts gr ON gr.id = pi.goods_receipt_id
            JOIN suppliers s ON s.id = pi.supplier_id
            WHERE pi.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Faktur Pembelian (PI) tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val items = dsl.fetch(
            """
            SELECT p.sku, p.name AS prod_name, u.code AS uom_code, i.invoiced_qty, i.unit_price, i.line_total
            FROM purchase_invoice_items i
            JOIN products p ON p.id = i.product_id
            JOIN uoms u ON u.id = i.uom_id
            WHERE i.purchase_invoice_id = ?
            ORDER BY p.sku ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "FAKTUR PEMBELIAN (VOUCHER AP)",
            docNumber = h.get("pi_no", String::class.java),
            docDate = h.get("invoice_date").toString(),
            statusLabel = h.get("status", String::class.java),
            profile = getPrintProfile(branchId),
            partyLabel = "Dari Supplier",
            partyName = h.get("sup_name", String::class.java),
            partyDetails = listOfNotNull(
                h.get("sup_addr", String::class.java),
                h.get("sup_city", String::class.java),
                h.get("sup_npwp", String::class.java)?.takeIf { it.isNotBlank() }?.let { "NPWP: $it" },
            ),
            metaPairs = listOf(
                "No. Faktur Supplier" to h.get("supplier_invoice_no", String::class.java),
                "Jatuh Tempo" to h.get("due_date").toString(),
                "3-Way Match" to "${h.get("po_no", String::class.java)} / ${h.get("gr_no", String::class.java)}",
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.5f),
                PrintableDocumentColumn("SKU", 1.5f),
                PrintableDocumentColumn("Produk", 3.5f),
                PrintableDocumentColumn("Qty", 1.2f, alignRight = true),
                PrintableDocumentColumn("Harga", 1.6f, alignRight = true),
                PrintableDocumentColumn("Total", 1.7f, alignRight = true),
            ),
            rows = items.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("sku", String::class.java),
                    r.get("prod_name", String::class.java),
                    "${DocumentPdfRenderer.formatQty(r.get("invoiced_qty", BigDecimal::class.java))} ${r.get("uom_code", String::class.java)}",
                    DocumentPdfRenderer.formatMoneyId(r.get("unit_price", BigDecimal::class.java)),
                    DocumentPdfRenderer.formatMoneyId(r.get("line_total", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Subtotal" to DocumentPdfRenderer.formatMoneyId(h.get("subtotal", BigDecimal::class.java)),
                "PPN Masukan" to DocumentPdfRenderer.formatMoneyId(h.get("tax_total", BigDecimal::class.java)),
                "TOTAL HUTANG" to DocumentPdfRenderer.formatMoneyId(h.get("grand_total", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java),
            signatureLabels = listOf("Verifikasi AP", "Akuntansi", "Disetujui Oleh"),
        )
    }

    private fun buildCustomerPaymentPayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT cp.payment_no, cp.branch_id, cp.payment_date, cp.total_amount, cp.allocated_amount, cp.overpayment_amount,
                   cp.reference_no, cp.notes,
                   c.name AS cust_name, c.address AS cust_addr, c.city AS cust_city,
                   pm.name AS method_name
            FROM customer_payments cp
            JOIN customers c ON c.id = cp.customer_id
            JOIN payment_methods pm ON pm.id = cp.payment_method_id
            WHERE cp.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Bukti Pembayaran Pelanggan tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val allocs = dsl.fetch(
            """
            SELECT ar.invoice_no, ar.invoice_date, ar.due_date, a.allocated_amount
            FROM ar_payment_allocations a
            JOIN ar_ledgers ar ON ar.id = a.ar_ledger_id
            WHERE a.customer_payment_id = ?
            ORDER BY ar.invoice_no ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "KWITANSI PENERIMAAN AR",
            docNumber = h.get("payment_no", String::class.java),
            docDate = h.get("payment_date").toString(),
            statusLabel = "POSTED",
            profile = getPrintProfile(branchId),
            partyLabel = "Diterima Dari Pelanggan",
            partyName = h.get("cust_name", String::class.java),
            partyDetails = listOfNotNull(h.get("cust_addr", String::class.java), h.get("cust_city", String::class.java)),
            metaPairs = listOfNotNull(
                "Metode Bayar" to h.get("method_name", String::class.java),
                h.get("reference_no", String::class.java)?.takeIf { it.isNotBlank() }?.let { "No. Referensi" to it },
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.6f),
                PrintableDocumentColumn("Nomor Faktur", 3.4f),
                PrintableDocumentColumn("Tgl Faktur", 2.0f),
                PrintableDocumentColumn("Jatuh Tempo", 2.0f),
                PrintableDocumentColumn("Alokasi Bayar", 2.0f, alignRight = true),
            ),
            rows = allocs.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("invoice_no", String::class.java),
                    r.get("invoice_date").toString(),
                    r.get("due_date").toString(),
                    DocumentPdfRenderer.formatMoneyId(r.get("allocated_amount", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Total Dialokasikan" to DocumentPdfRenderer.formatMoneyId(h.get("allocated_amount", BigDecimal::class.java)),
                "Lebih Bayar / Deposit" to DocumentPdfRenderer.formatMoneyId(h.get("overpayment_amount", BigDecimal::class.java)),
                "TOTAL DITERIMA" to DocumentPdfRenderer.formatMoneyId(h.get("total_amount", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java),
            signatureLabels = listOf("Kasir / Finance AR", "Penyetor / Pelanggan"),
        )
    }

    private fun buildSupplierPaymentPayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT sp.payment_no, sp.branch_id, sp.payment_date, sp.total_amount, sp.allocated_amount, sp.unallocated_amount,
                   sp.reference_no, sp.notes,
                   s.name AS sup_name, s.address AS sup_addr, s.city AS sup_city,
                   pm.name AS method_name
            FROM supplier_payments sp
            JOIN suppliers s ON s.id = sp.supplier_id
            JOIN payment_methods pm ON pm.id = sp.payment_method_id
            WHERE sp.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Bukti Pembayaran Supplier tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val allocs = dsl.fetch(
            """
            SELECT ap.invoice_no, ap.invoice_date, ap.due_date, a.allocated_amount
            FROM ap_payment_allocations a
            JOIN ap_ledgers ap ON ap.id = a.ap_ledger_id
            WHERE a.supplier_payment_id = ?
            ORDER BY ap.invoice_no ASC
            """.trimIndent(),
            id,
        )

        return PrintableDocumentPayload(
            docTitle = "BUKTI PEMBAYARAN AP",
            docNumber = h.get("payment_no", String::class.java),
            docDate = h.get("payment_date").toString(),
            statusLabel = "POSTED",
            profile = getPrintProfile(branchId),
            partyLabel = "Dibayarkan Kepada Supplier",
            partyName = h.get("sup_name", String::class.java),
            partyDetails = listOfNotNull(h.get("sup_addr", String::class.java), h.get("sup_city", String::class.java)),
            metaPairs = listOfNotNull(
                "Metode Bayar" to h.get("method_name", String::class.java),
                h.get("reference_no", String::class.java)?.takeIf { it.isNotBlank() }?.let { "No. Referensi" to it },
            ),
            columns = listOf(
                PrintableDocumentColumn("No", 0.6f),
                PrintableDocumentColumn("Nomor Faktur", 3.4f),
                PrintableDocumentColumn("Tgl Faktur", 2.0f),
                PrintableDocumentColumn("Jatuh Tempo", 2.0f),
                PrintableDocumentColumn("Alokasi Bayar", 2.0f, alignRight = true),
            ),
            rows = allocs.mapIndexed { idx, r ->
                listOf(
                    (idx + 1).toString(),
                    r.get("invoice_no", String::class.java),
                    r.get("invoice_date").toString(),
                    r.get("due_date").toString(),
                    DocumentPdfRenderer.formatMoneyId(r.get("allocated_amount", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Total Dialokasikan" to DocumentPdfRenderer.formatMoneyId(h.get("allocated_amount", BigDecimal::class.java)),
                "Belum Dialokasikan" to DocumentPdfRenderer.formatMoneyId(h.get("unallocated_amount", BigDecimal::class.java)),
                "TOTAL DIBAYARKAN" to DocumentPdfRenderer.formatMoneyId(h.get("total_amount", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java),
            signatureLabels = listOf("Finance AP", "Disetujui Oleh", "Penerima / Supplier"),
        )
    }

    private fun buildPayrollRunPayload(principal: AuthPrincipal, id: UUID): PrintableDocumentPayload {
        val h = dsl.fetchOne(
            """
            SELECT pr.payroll_no, pr.branch_id, pr.period_year, pr.period_month, pr.payment_date, pr.status,
                   pr.total_gross, pr.total_deductions, pr.total_tax, pr.total_net, pr.notes,
                   b.code AS branch_code, b.name AS branch_name
            FROM payroll_runs pr
            JOIN branches b ON b.id = pr.branch_id
            WHERE pr.id = ?
            """.trimIndent(),
            id,
        ) ?: throw NotFoundException("Periode Payroll tidak ditemukan.")
        val branchId = h.get("branch_id", UUID::class.java)
        principal.assertBranch(branchId)

        val items = dsl.fetch(
            """
            SELECT e.employee_no, e.full_name, COALESCE(pos.name, '-') AS pos_name,
                   pi.base_salary, pi.allowances, pi.overtime_pay, pi.deductions, pi.tax_withholding, pi.net_pay
            FROM payroll_items pi
            JOIN employees e ON e.id = pi.employee_id
            LEFT JOIN positions pos ON pos.id = e.position_id
            WHERE pi.payroll_run_id = ?
            ORDER BY e.employee_no ASC
            """.trimIndent(),
            id,
        )

        val periodLabel = "${h.get("period_year")}-${"%02d".format(h.get("period_month", Int::class.java))}"
        return PrintableDocumentPayload(
            docTitle = "REKAP & SLIP GAJI PAYROLL",
            docNumber = h.get("payroll_no", String::class.java),
            docDate = h.get("payment_date").toString(),
            statusLabel = h.get("status", String::class.java),
            profile = getPrintProfile(branchId),
            partyLabel = "Unit / Cabang Payroll",
            partyName = "${h.get("branch_code", String::class.java)} — ${h.get("branch_name", String::class.java)}",
            partyDetails = listOf("Periode Gaji: $periodLabel", "Jumlah Karyawan: ${items.size} orang"),
            metaPairs = listOf("Periode" to periodLabel, "Tanggal Bayar" to h.get("payment_date").toString()),
            columns = listOf(
                PrintableDocumentColumn("NIK", 1.1f),
                PrintableDocumentColumn("Nama / Jabatan", 2.5f),
                PrintableDocumentColumn("Gaji Pokok", 1.5f, alignRight = true),
                PrintableDocumentColumn("Tunj+Lembur", 1.5f, alignRight = true),
                PrintableDocumentColumn("Pot+PPh21", 1.5f, alignRight = true),
                PrintableDocumentColumn("Net (THP)", 1.9f, alignRight = true),
            ),
            rows = items.map { r ->
                val extra = r.get("allowances", BigDecimal::class.java) + r.get("overtime_pay", BigDecimal::class.java)
                val ded = r.get("deductions", BigDecimal::class.java) + r.get("tax_withholding", BigDecimal::class.java)
                listOf(
                    r.get("employee_no", String::class.java),
                    "${r.get("full_name", String::class.java)} (${r.get("pos_name", String::class.java)})",
                    DocumentPdfRenderer.formatMoneyId(r.get("base_salary", BigDecimal::class.java)),
                    DocumentPdfRenderer.formatMoneyId(extra),
                    DocumentPdfRenderer.formatMoneyId(ded),
                    DocumentPdfRenderer.formatMoneyId(r.get("net_pay", BigDecimal::class.java)),
                )
            },
            totals = listOf(
                "Total Bruto" to DocumentPdfRenderer.formatMoneyId(h.get("total_gross", BigDecimal::class.java)),
                "Total Potongan" to DocumentPdfRenderer.formatMoneyId(h.get("total_deductions", BigDecimal::class.java)),
                "Total PPh 21" to DocumentPdfRenderer.formatMoneyId(h.get("total_tax", BigDecimal::class.java)),
                "TOTAL TAKE HOME PAY" to DocumentPdfRenderer.formatMoneyId(h.get("total_net", BigDecimal::class.java)),
            ),
            notes = h.get("notes", String::class.java) ?: "Dokumen rahasia HR & Finance.",
            signatureLabels = listOf("HRD / Payroll", "Finance Controller", "Direktur"),
        )
    }
}
