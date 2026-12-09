# API DOCUMENTATION — NERP Enterprise (`/api/v1`)

## 1. Standar Kontrak REST API

- **Base URL**: `https://<host>/api/v1` (pengembangan lokal: `http://localhost:8080/api/v1`).
- **Format**: `application/json; charset=utf-8` (ISO-8601 UTC timestamp, angka uang dikirim sebagai string desimal untuk menghindari kehilangan presisi IEEE-754 JSON parser).
- **Autentikasi**: `Authorization: Bearer <JWT_ACCESS_TOKEN>`.
- **Idempotency**: Header wajib `Idempotency-Key: <uuid>` pada operasi mutasi finansial/stok dan sinkronisasi offline.
- **Optimistic Locking**: Field `version` wajib disertakan saat `PUT`/`PATCH` entitas.

## 2. Format Response Konsisten

### Sukses (Single / Paginated)
```json
{
  "success": true,
  "data": { "id": "..." },
  "meta": {
    "page": 1,
    "pageSize": 50,
    "totalItems": 120,
    "totalPages": 3,
    "sort": "createdAt:desc",
    "requestId": "req-7c2f..."
  },
  "error": null
}
```

### Error Terstandar
```json
{
  "success": false,
  "data": null,
  "meta": { "requestId": "req-7c2f..." },
  "error": {
    "code": "AUTH_ACCOUNT_LOCKED",
    "message": "Akun terkunci sementara karena percobaan login gagal berulang.",
    "details": []
  }
}
```

## 3. Daftar Endpoint Phase 2 (Foundation)

| Method | Path | Akses | Deskripsi |
|---|---|---|---|
| `GET` | `/api/v1/system/health` | Publik | Status server, koneksi DB, versi schema Flyway |
| `GET` | `/api/v1/system/compatibility?clientVersion=1.0.0` | Publik | Validasi kompatibilitas versi Desktop Client terhadap API & DB |
| `POST` | `/api/v1/auth/login` | Publik (Rate-Limited) | Login username/password (Argon2id), mengembalikan access token + refresh token + profil RBAC |
| `POST` | `/api/v1/auth/refresh` | Publik (Refresh Token) | Rotasi refresh token; deteksi reuse langsung mencabut seluruh family session |
| `POST` | `/api/v1/auth/logout` | Authenticated | Mencabut refresh token aktif & mencatat histori logout |
| `GET` | `/api/v1/auth/me` | Authenticated | Profil pengguna aktif, roles, granular permissions, dan daftar cabang yang diizinkan |
| `GET` | `/api/v1/admin/branches` | `admin:branch:view` | Daftar cabang (paginated, filter, scoped akses cabang user) |
| `POST` | `/api/v1/admin/branches` | `admin:branch:create` | Tambah cabang baru + catat audit log |
| `GET` | `/api/v1/admin/users` | `admin:user:view` | Daftar pengguna (paginated, search, filter cabang/status) |
| `POST` | `/api/v1/admin/users` | `admin:user:create` | Buat pengguna baru (password di-hash Argon2id) + assignment role & cabang |
| `GET` | `/api/v1/admin/roles` | `admin:role:view` | Daftar role beserta granular permissions |
| `GET` | `/api/v1/admin/audit-logs` | `admin:audit:view` | Query audit trail (filter module, action, user, tanggal, documentId) |
| `POST` | `/api/v1/system/sequences/next` | Authenticated | Endpoint internal/admin uji & generator nomor dokumen atomik per cabang |
| `POST` | `/api/v1/license/verify` | Authenticated | Verifikasi status lisensi ter-sign Ed25519 dan batas seat/cabang |

## 4. Daftar Endpoint Phase 3 (Master Data — `/api/v1/master`)

| Method | Path | Permission | Deskripsi |
|---|---|---|---|
| `GET/POST` | `/api/v1/master/categories` | `master:product:view/create` | Kategori produk (hierarkis) |
| `GET/POST` | `/api/v1/master/brands` | `master:product:view/create` | Brand produk |
| `GET/POST` | `/api/v1/master/uoms` | `master:product:view/create` | Satuan (seed: PCS, PACK, BOX, LSN, CTN, KG, GR, LTR) |
| `GET/POST/PUT` | `/api/v1/master/products` & `/{id}` | `master:product:view/create/edit` | Produk wajib min. 3 satuan konversi konsisten + Optimistic Locking (`version`) |
| `GET/POST` | `/api/v1/master/products/{id}/prices` & `/prices` | `master:product:view/edit` | Aturan harga jual/beli bertingkat per cabang, group pelanggan, periode, satuan, & `minQty` |
| `POST` | `/api/v1/master/prices/resolve` | `master:product:view` | Mesin resolusi harga multi-dimensi (presisi `BigDecimal`) |
| `GET/POST` | `/api/v1/master/customer-groups` | `master:customer:view/manage` | Kelompok pelanggan (seed: GENERAL, RETAIL, WHOLESALE, MODERN_TRADE) |
| `GET/POST` | `/api/v1/master/customers` | `master:customer:view/manage` | Pelanggan (branch-scoped, limit kredit, tempo kredit, NPWP/PKP) |
| `GET/POST` | `/api/v1/master/suppliers` | `master:supplier:view/manage` | Pemasok / Supplier beserta termin & rekening bank |
| `GET/POST` | `/api/v1/master/warehouses` | `admin:branch:view/edit` | Gudang per cabang (`MAIN`, `TRANSIT`, `CANVAS`, `RETURN`, branch-scoped) |
| `GET/POST` | `/api/v1/master/divisions` & `/departments` | `admin:branch:view/edit` | Struktur divisi & departemen |
| `GET/POST` | `/api/v1/master/salesmen` & `/routes` | `master:customer:view/manage` | Salesman (Taking Order/Canvas/Hybrid) & rute distribusi outlet |
| `GET/POST` | `/api/v1/master/promo-groups` | `master:product:view/edit` | Kelompok promo (`DISCOUNT_PERCENT`, `DISCOUNT_AMOUNT`, `BONUS_PRODUCT`, `BUNDLE`) |
| `GET/POST` | `/api/v1/master/payment-methods` | `master:coa:view/manage` | Metode pembayaran (`CASH`, `BANK_TRANSFER`, `GIRO`, `CREDIT`) tertaut ke CoA |
| `GET/POST` | `/api/v1/master/coa` | `master:coa:view/manage` | Chart of Accounts hierarkis (26 akun standar distribusi Indonesia, validasi parent header) |
