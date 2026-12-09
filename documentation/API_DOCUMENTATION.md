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
