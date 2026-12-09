package id.nerp.server.infrastructure.persistence

import org.jooq.Field
import org.jooq.Record
import org.jooq.Table
import org.jooq.impl.DSL.field
import org.jooq.impl.DSL.name
import org.jooq.impl.DSL.table
import java.math.BigDecimal
import java.time.LocalDate
import java.time.OffsetDateTime
import java.util.UUID

/**
 * Definisi tabel & kolom jOOQ tersinkronisasi 1:1 dengan migrasi Flyway V002.
 */
object MasterTables {

    object Divisions {
        val TABLE: Table<Record> = table(name("divisions"))
        val ID: Field<UUID> = field(name("divisions", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("divisions", "code"), String::class.java)
        val NAME: Field<String> = field(name("divisions", "name"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("divisions", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("divisions", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("divisions", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("divisions", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("divisions", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("divisions", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("divisions", "deleted_at"), OffsetDateTime::class.java)
    }

    object Departments {
        val TABLE: Table<Record> = table(name("departments"))
        val ID: Field<UUID> = field(name("departments", "id"), UUID::class.java)
        val BRANCH_ID: Field<UUID> = field(name("departments", "branch_id"), UUID::class.java)
        val DIVISION_ID: Field<UUID> = field(name("departments", "division_id"), UUID::class.java)
        val CODE: Field<String> = field(name("departments", "code"), String::class.java)
        val NAME: Field<String> = field(name("departments", "name"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("departments", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("departments", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("departments", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("departments", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("departments", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("departments", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("departments", "deleted_at"), OffsetDateTime::class.java)
    }

    object Categories {
        val TABLE: Table<Record> = table(name("categories"))
        val ID: Field<UUID> = field(name("categories", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("categories", "code"), String::class.java)
        val NAME: Field<String> = field(name("categories", "name"), String::class.java)
        val PARENT_ID: Field<UUID> = field(name("categories", "parent_id"), UUID::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("categories", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("categories", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("categories", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("categories", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("categories", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("categories", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("categories", "deleted_at"), OffsetDateTime::class.java)
    }

    object Brands {
        val TABLE: Table<Record> = table(name("brands"))
        val ID: Field<UUID> = field(name("brands", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("brands", "code"), String::class.java)
        val NAME: Field<String> = field(name("brands", "name"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("brands", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("brands", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("brands", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("brands", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("brands", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("brands", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("brands", "deleted_at"), OffsetDateTime::class.java)
    }

    object Uoms {
        val TABLE: Table<Record> = table(name("uoms"))
        val ID: Field<UUID> = field(name("uoms", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("uoms", "code"), String::class.java)
        val NAME: Field<String> = field(name("uoms", "name"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("uoms", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("uoms", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("uoms", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("uoms", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("uoms", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("uoms", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("uoms", "deleted_at"), OffsetDateTime::class.java)
    }

    object Products {
        val TABLE: Table<Record> = table(name("products"))
        val ID: Field<UUID> = field(name("products", "id"), UUID::class.java)
        val SKU: Field<String> = field(name("products", "sku"), String::class.java)
        val NAME: Field<String> = field(name("products", "name"), String::class.java)
        val DESCRIPTION: Field<String> = field(name("products", "description"), String::class.java)
        val CATEGORY_ID: Field<UUID> = field(name("products", "category_id"), UUID::class.java)
        val BRAND_ID: Field<UUID> = field(name("products", "brand_id"), UUID::class.java)
        val DEFAULT_BUY_PRICE: Field<BigDecimal> = field(name("products", "default_buy_price"), BigDecimal::class.java)
        val DEFAULT_SELL_PRICE: Field<BigDecimal> = field(name("products", "default_sell_price"), BigDecimal::class.java)
        val TAX_RATE_PERCENT: Field<BigDecimal> = field(name("products", "tax_rate_percent"), BigDecimal::class.java)
        val TRACK_BATCH: Field<Boolean> = field(name("products", "track_batch"), Boolean::class.java)
        val TRACK_EXPIRED: Field<Boolean> = field(name("products", "track_expired"), Boolean::class.java)
        val MIN_STOCK_QTY: Field<BigDecimal> = field(name("products", "min_stock_qty"), BigDecimal::class.java)
        val MAX_STOCK_QTY: Field<BigDecimal> = field(name("products", "max_stock_qty"), BigDecimal::class.java)
        val REORDER_POINT_QTY: Field<BigDecimal> = field(name("products", "reorder_point_qty"), BigDecimal::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("products", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("products", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("products", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("products", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("products", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("products", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("products", "deleted_at"), OffsetDateTime::class.java)
    }

    object ProductUoms {
        val TABLE: Table<Record> = table(name("product_uoms"))
        val ID: Field<UUID> = field(name("product_uoms", "id"), UUID::class.java)
        val PRODUCT_ID: Field<UUID> = field(name("product_uoms", "product_id"), UUID::class.java)
        val UOM_ID: Field<UUID> = field(name("product_uoms", "uom_id"), UUID::class.java)
        val LEVEL: Field<Int> = field(name("product_uoms", "level"), Int::class.java)
        val BASE_MULTIPLIER: Field<BigDecimal> = field(name("product_uoms", "base_multiplier"), BigDecimal::class.java)
        val IS_BASE: Field<Boolean> = field(name("product_uoms", "is_base"), Boolean::class.java)
        val BARCODE: Field<String> = field(name("product_uoms", "barcode"), String::class.java)
    }

    object ProductPrices {
        val TABLE: Table<Record> = table(name("product_prices"))
        val ID: Field<UUID> = field(name("product_prices", "id"), UUID::class.java)
        val PRODUCT_ID: Field<UUID> = field(name("product_prices", "product_id"), UUID::class.java)
        val UOM_ID: Field<UUID> = field(name("product_prices", "uom_id"), UUID::class.java)
        val PRICE_TYPE: Field<String> = field(name("product_prices", "price_type"), String::class.java)
        val BRANCH_ID: Field<UUID> = field(name("product_prices", "branch_id"), UUID::class.java)
        val CUSTOMER_GROUP_ID: Field<UUID> = field(name("product_prices", "customer_group_id"), UUID::class.java)
        val MIN_QTY: Field<BigDecimal> = field(name("product_prices", "min_qty"), BigDecimal::class.java)
        val UNIT_PRICE: Field<BigDecimal> = field(name("product_prices", "unit_price"), BigDecimal::class.java)
        val EFFECTIVE_FROM: Field<LocalDate> = field(name("product_prices", "effective_from"), LocalDate::class.java)
        val EFFECTIVE_TO: Field<LocalDate> = field(name("product_prices", "effective_to"), LocalDate::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("product_prices", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("product_prices", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("product_prices", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("product_prices", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("product_prices", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("product_prices", "updated_by"), UUID::class.java)
    }

    object CustomerGroups {
        val TABLE: Table<Record> = table(name("customer_groups"))
        val ID: Field<UUID> = field(name("customer_groups", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("customer_groups", "code"), String::class.java)
        val NAME: Field<String> = field(name("customer_groups", "name"), String::class.java)
        val DEFAULT_DISCOUNT_PERCENT: Field<BigDecimal> = field(name("customer_groups", "default_discount_percent"), BigDecimal::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("customer_groups", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("customer_groups", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("customer_groups", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("customer_groups", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("customer_groups", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("customer_groups", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("customer_groups", "deleted_at"), OffsetDateTime::class.java)
    }

    object Warehouses {
        val TABLE: Table<Record> = table(name("warehouses"))
        val ID: Field<UUID> = field(name("warehouses", "id"), UUID::class.java)
        val BRANCH_ID: Field<UUID> = field(name("warehouses", "branch_id"), UUID::class.java)
        val CODE: Field<String> = field(name("warehouses", "code"), String::class.java)
        val NAME: Field<String> = field(name("warehouses", "name"), String::class.java)
        val WAREHOUSE_TYPE: Field<String> = field(name("warehouses", "warehouse_type"), String::class.java)
        val ADDRESS: Field<String> = field(name("warehouses", "address"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("warehouses", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("warehouses", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("warehouses", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("warehouses", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("warehouses", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("warehouses", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("warehouses", "deleted_at"), OffsetDateTime::class.java)
    }

    object Salesmen {
        val TABLE: Table<Record> = table(name("salesmen"))
        val ID: Field<UUID> = field(name("salesmen", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("salesmen", "code"), String::class.java)
        val NAME: Field<String> = field(name("salesmen", "name"), String::class.java)
        val BRANCH_ID: Field<UUID> = field(name("salesmen", "branch_id"), UUID::class.java)
        val DIVISION_ID: Field<UUID> = field(name("salesmen", "division_id"), UUID::class.java)
        val USER_ID: Field<UUID> = field(name("salesmen", "user_id"), UUID::class.java)
        val PHONE: Field<String> = field(name("salesmen", "phone"), String::class.java)
        val SALES_TYPE: Field<String> = field(name("salesmen", "sales_type"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("salesmen", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("salesmen", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("salesmen", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("salesmen", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("salesmen", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("salesmen", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("salesmen", "deleted_at"), OffsetDateTime::class.java)
    }

    object Customers {
        val TABLE: Table<Record> = table(name("customers"))
        val ID: Field<UUID> = field(name("customers", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("customers", "code"), String::class.java)
        val NAME: Field<String> = field(name("customers", "name"), String::class.java)
        val CUSTOMER_GROUP_ID: Field<UUID> = field(name("customers", "customer_group_id"), UUID::class.java)
        val BRANCH_ID: Field<UUID> = field(name("customers", "branch_id"), UUID::class.java)
        val SALESMAN_ID: Field<UUID> = field(name("customers", "salesman_id"), UUID::class.java)
        val ADDRESS: Field<String> = field(name("customers", "address"), String::class.java)
        val CITY: Field<String> = field(name("customers", "city"), String::class.java)
        val PHONE: Field<String> = field(name("customers", "phone"), String::class.java)
        val EMAIL: Field<String> = field(name("customers", "email"), String::class.java)
        val NPWP: Field<String> = field(name("customers", "npwp"), String::class.java)
        val IS_PKP: Field<Boolean> = field(name("customers", "is_pkp"), Boolean::class.java)
        val CREDIT_LIMIT: Field<BigDecimal> = field(name("customers", "credit_limit"), BigDecimal::class.java)
        val CREDIT_DAYS: Field<Int> = field(name("customers", "credit_days"), Int::class.java)
        val IS_CREDIT_BLOCKED: Field<Boolean> = field(name("customers", "is_credit_blocked"), Boolean::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("customers", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("customers", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("customers", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("customers", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("customers", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("customers", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("customers", "deleted_at"), OffsetDateTime::class.java)
    }

    object Suppliers {
        val TABLE: Table<Record> = table(name("suppliers"))
        val ID: Field<UUID> = field(name("suppliers", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("suppliers", "code"), String::class.java)
        val NAME: Field<String> = field(name("suppliers", "name"), String::class.java)
        val ADDRESS: Field<String> = field(name("suppliers", "address"), String::class.java)
        val CITY: Field<String> = field(name("suppliers", "city"), String::class.java)
        val PHONE: Field<String> = field(name("suppliers", "phone"), String::class.java)
        val EMAIL: Field<String> = field(name("suppliers", "email"), String::class.java)
        val NPWP: Field<String> = field(name("suppliers", "npwp"), String::class.java)
        val IS_PKP: Field<Boolean> = field(name("suppliers", "is_pkp"), Boolean::class.java)
        val PAYMENT_TERM_DAYS: Field<Int> = field(name("suppliers", "payment_term_days"), Int::class.java)
        val BANK_NAME: Field<String> = field(name("suppliers", "bank_name"), String::class.java)
        val BANK_ACCOUNT_NO: Field<String> = field(name("suppliers", "bank_account_no"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("suppliers", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("suppliers", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("suppliers", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("suppliers", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("suppliers", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("suppliers", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("suppliers", "deleted_at"), OffsetDateTime::class.java)
    }

    object DistributionRoutes {
        val TABLE: Table<Record> = table(name("distribution_routes"))
        val ID: Field<UUID> = field(name("distribution_routes", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("distribution_routes", "code"), String::class.java)
        val NAME: Field<String> = field(name("distribution_routes", "name"), String::class.java)
        val BRANCH_ID: Field<UUID> = field(name("distribution_routes", "branch_id"), UUID::class.java)
        val SALESMAN_ID: Field<UUID> = field(name("distribution_routes", "salesman_id"), UUID::class.java)
        val VISIT_DAY: Field<String> = field(name("distribution_routes", "visit_day"), String::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("distribution_routes", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("distribution_routes", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("distribution_routes", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("distribution_routes", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("distribution_routes", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("distribution_routes", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("distribution_routes", "deleted_at"), OffsetDateTime::class.java)
    }

    object RouteCustomers {
        val TABLE: Table<Record> = table(name("route_customers"))
        val ROUTE_ID: Field<UUID> = field(name("route_customers", "route_id"), UUID::class.java)
        val CUSTOMER_ID: Field<UUID> = field(name("route_customers", "customer_id"), UUID::class.java)
        val STOP_ORDER: Field<Int> = field(name("route_customers", "stop_order"), Int::class.java)
    }

    object PromoGroups {
        val TABLE: Table<Record> = table(name("promo_groups"))
        val ID: Field<UUID> = field(name("promo_groups", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("promo_groups", "code"), String::class.java)
        val NAME: Field<String> = field(name("promo_groups", "name"), String::class.java)
        val PROMO_TYPE: Field<String> = field(name("promo_groups", "promo_type"), String::class.java)
        val DISCOUNT_VALUE: Field<BigDecimal> = field(name("promo_groups", "discount_value"), BigDecimal::class.java)
        val EFFECTIVE_FROM: Field<LocalDate> = field(name("promo_groups", "effective_from"), LocalDate::class.java)
        val EFFECTIVE_TO: Field<LocalDate> = field(name("promo_groups", "effective_to"), LocalDate::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("promo_groups", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("promo_groups", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("promo_groups", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("promo_groups", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("promo_groups", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("promo_groups", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("promo_groups", "deleted_at"), OffsetDateTime::class.java)
    }

    object ChartOfAccounts {
        val TABLE: Table<Record> = table(name("chart_of_accounts"))
        val ID: Field<UUID> = field(name("chart_of_accounts", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("chart_of_accounts", "code"), String::class.java)
        val NAME: Field<String> = field(name("chart_of_accounts", "name"), String::class.java)
        val ACCOUNT_TYPE: Field<String> = field(name("chart_of_accounts", "account_type"), String::class.java)
        val NORMAL_BALANCE: Field<String> = field(name("chart_of_accounts", "normal_balance"), String::class.java)
        val PARENT_ID: Field<UUID> = field(name("chart_of_accounts", "parent_id"), UUID::class.java)
        val IS_POSTABLE: Field<Boolean> = field(name("chart_of_accounts", "is_postable"), Boolean::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("chart_of_accounts", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("chart_of_accounts", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("chart_of_accounts", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("chart_of_accounts", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("chart_of_accounts", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("chart_of_accounts", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("chart_of_accounts", "deleted_at"), OffsetDateTime::class.java)
    }

    object PaymentMethods {
        val TABLE: Table<Record> = table(name("payment_methods"))
        val ID: Field<UUID> = field(name("payment_methods", "id"), UUID::class.java)
        val CODE: Field<String> = field(name("payment_methods", "code"), String::class.java)
        val NAME: Field<String> = field(name("payment_methods", "name"), String::class.java)
        val METHOD_TYPE: Field<String> = field(name("payment_methods", "method_type"), String::class.java)
        val COA_ID: Field<UUID> = field(name("payment_methods", "coa_id"), UUID::class.java)
        val REQUIRES_CLEARING: Field<Boolean> = field(name("payment_methods", "requires_clearing"), Boolean::class.java)
        val IS_ACTIVE: Field<Boolean> = field(name("payment_methods", "is_active"), Boolean::class.java)
        val VERSION: Field<Long> = field(name("payment_methods", "version"), Long::class.java)
        val CREATED_AT: Field<OffsetDateTime> = field(name("payment_methods", "created_at"), OffsetDateTime::class.java)
        val UPDATED_AT: Field<OffsetDateTime> = field(name("payment_methods", "updated_at"), OffsetDateTime::class.java)
        val CREATED_BY: Field<UUID> = field(name("payment_methods", "created_by"), UUID::class.java)
        val UPDATED_BY: Field<UUID> = field(name("payment_methods", "updated_by"), UUID::class.java)
        val DELETED_AT: Field<OffsetDateTime> = field(name("payment_methods", "deleted_at"), OffsetDateTime::class.java)
    }
}
