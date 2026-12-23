# ADR-005: Arsitektur Keamanan & Lisensi Asimetris Ed25519

- **Status**: Accepted
- **Tanggal**: 2026-12-09
- **Konteks**: Aplikasi desktop komersial yang didistribusikan ke mesin klien rentan terhadap *reverse engineering*; `NERP.txt` (#7) melarang penempatan secret key atau private signing key di dalam aplikasi desktop serta melarang mengandalkan ProGuard sebagai perlindungan absolut.

## Keputusan
1. **Password & Session**:
   - Hashing memakai **Argon2id** di server.
   - Access Token JWT berumur 15 menit + Refresh Token acak 256-bit (disimpan sebagai SHA-256 hash) dengan **Refresh Token Rotation** dan **Reuse Detection** (pencabutan seluruh family token bila terdeteksi pemakaian ulang).
2. **Lisensi Asimetris (`nerp-license`)**:
   - Lisensi dikemas dalam payload kanonis JSON (tenant/perusahaan, max cabang, max pengguna, tanggal kedaluwarsa, hardware fingerprint OSHI, license ID) yang ditandatangani di server menggunakan **Ed25519 Private Key** (`java.security.KeyPairGenerator.getInstance("Ed25519")` standar JDK 21).
   - Desktop Client hanya memiliki **Ed25519 Public Key** untuk verifikasi tanda tangan offline selama *grace period*, dan memverifikasi status pencabutan (*revocation*) ke server saat online.
3. **RBAC + Isolasi Cabang**:
   - Otorisasi dicek pada setiap endpoint server menggunakan izin granular dan daftar `branchIds` yang melekat pada identitas pengguna di database.
