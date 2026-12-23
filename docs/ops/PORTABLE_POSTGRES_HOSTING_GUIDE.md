# Panduan Database Portabel PostgreSQL 16 (Supabase, VPS, RDS, Neon, & Pindah Hosting)

Seluruh skema database **NERP Enterprise V3** ditulis menggunakan **PostgreSQL 16 standar murni** tanpa fitur khusus vendor (*zero vendor lock-in*). File gabungan siap pakai tersedia di:

- [deploy/nerp-v3-portable-bootstrap.sql](file:///home/antigravity/nerp/deploy/nerp-v3-portable-bootstrap.sql) (dihasilkan otomatis oleh `bash scripts/generate-portable-sql.sh`)

---

## 1. Pasang di Supabase
1. Buka **Supabase Dashboard → SQL Editor → New Query**.
2. Copy-paste isi `deploy/nerp-v3-portable-bootstrap.sql` lalu klik **Run**.
3. Jalankan perintah berikut (ganti `<PASSWORD_KUAT>` dengan password acak Anda) untuk membuat role runtime non-superuser agar `FORCE ROW LEVEL SECURITY` aktif penuh:
   ```sql
   CREATE ROLE nerp_app LOGIN PASSWORD '<PASSWORD_KUAT>' NOSUPERUSER NOBYPASSRLS;
   GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
   GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;
   ```
4. Set `NERP_DB_CONNECTION_STRING` di `NERP.Api`:
   ```text
   Host=db.<project-ref>.supabase.co;Port=5432;Database=postgres;Username=nerp_app;Password=<PASSWORD_KUAT>;SSL Mode=Require;Trust Server Certificate=true
   ```

---

## 2. Pasang di VPS / AWS RDS / Neon / Railway / Hosting Lain
Cukup jalankan 1 perintah dari terminal ke database PostgreSQL 16 tujuan mana pun:
```bash
psql "$TARGET_DATABASE_URL" -v ON_ERROR_STOP=1 -f deploy/nerp-v3-portable-bootstrap.sql
```
Lalu buat role `nerp_app` dengan perintah `CREATE ROLE` & `GRANT` yang sama seperti di atas, dan ubah `NERP_DB_CONNECTION_STRING` di `NERP.Api` — **tanpa mengubah 1 baris pun kode aplikasi**.

---

## 3. Cara Pindah Hosting (Misal: Supabase ↔ VPS ↔ AWS RDS)
Karena semua 12 schema adalah PostgreSQL standar murni:
```bash
# 1. Export seluruh 12 schema + data dari hosting lama
pg_dump "$OLD_DATABASE_URL" \
  --schema=platform --schema=iam --schema=masterdata --schema=inventory \
  --schema=procurement --schema=sales --schema=finance --schema=wms \
  --schema=distribution --schema=sfa --schema=compliance_promo --schema=integrations_bi \
  --no-owner --no-privileges -f nerp_migration_dump.sql

# 2. Import ke hosting baru
psql "$NEW_DATABASE_URL" -v ON_ERROR_STOP=1 -f nerp_migration_dump.sql

# 3. Ubah NERP_DB_CONNECTION_STRING ke hosting baru & restart NERP.Api
```
