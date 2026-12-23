# SECURITY POLICY — NERP Enterprise

## 1. Password & Credential Handling
- Password di-hash menggunakan **Argon2id** (`iterations=3`, `memory=65536 KB`, `parallelism=1`, salt acak 16-byte).
- Password plaintext **tidak pernah** disimpan ke database maupun dicetak di log.
- Secret key (JWT signing key, DB password, backup master key, Ed25519 license private key) hanya disuntikkan melalui *environment variables* / secret manager pada `nerp-server`, **tidak pernah** ditanam di binary `nerp-desktop`.

## 2. Token, Sesi, & Perlindungan Brute-Force
- **Access Token**: JWT berumur pendek (default 15 menit) berisi `sub` (userId), `username`, `roles`, `permissions`, `branchIds`, dan `sid` (sessionId).
- **Refresh Token**: Random 256-bit, hanya hash **SHA-256** yang tersimpan di tabel `refresh_tokens`.
- **Refresh Token Rotation & Reuse Detection**: Setiap refresh menerbitkan token baru dalam `family_id` yang sama dan menandai token lama `revoked`. Jika token yang sudah dicabut dikirim ulang (indikasi pencurian token), **seluruh family session langsung direvokasi**.
- **Rate Limiting & Account Lockout**: Pembatasan frekuensi login per IP & penguncian akun sementara setelah 5 kali kegagalan login beruntun (default 15 menit, konfigurabel).

## 3. Otorisasi (RBAC + Least Privilege + Branch Scope)
- Semua endpoint terproteksi memverifikasi izin granular (`module:resource:action`).
- Pengguna non-SuperAdmin hanya dapat mengakses data cabang yang terdaftar di `user_branch_access`. Validasi dilakukan di backend repository, bukan hanya di UI.

## 4. Keamanan Database & API
- Query 100% terparameterisasi via **jOOQ** (mencegah SQL injection).
- Input validation ketat pada DTO + batasan ukuran halaman (`maxSize = 200`).
- Produksi wajib menggunakan **HTTPS/TLS 1.3** di depan Ktor Server.

## 5. Lisensi Asimetris (Ed25519)
- Server menandatangani payload lisensi (entitas perusahaan, max cabang/user, masa berlaku, hash perangkat OSHI) memakai kunci privat **Ed25519**.
- Desktop memverifikasi tanda tangan dengan kunci publik Ed25519 serta melakukan *heartbeat/revocation check* saat online.

## 6. Audit Trail & Encrypted Backup
- Tabel `audit_logs` merekam `user_id`, `occurred_at`, `ip_address`, `session_id`, `module`, `action`, `document_id`, `before_value`, `after_value`, dan `result`.
- Backup PostgreSQL dienkripsi **AES-256-GCM**, disimpan sesuai *retention policy*, dan diverifikasi berkala melalui uji pemulihan ke database sementara.
