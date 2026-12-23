-- =============================================================================
-- NERP Enterprise — V009: Operational RBAC Roles & System Config Defaults
-- 1. Seed system_configs `require_active_license` agar tampil di UI konfigurasi.
-- 2. Tambah role sistem `HR_STAFF` untuk modul HRM & Payroll.
-- 3. Lengkapi izin operasional yang kurang pada `FINANCE_STAFF` & `SALES_STAFF`.
-- =============================================================================

INSERT INTO system_configs (config_key, config_value, description)
VALUES ('require_active_license', 'false', 'Jika true, penambahan cabang/pengguna mewajibkan lisensi Ed25519 aktif terpasang')
ON CONFLICT (config_key) DO NOTHING;

INSERT INTO roles (id, code, name, description, is_system)
VALUES ('00000000-0000-4000-9000-000000000006', 'HR_STAFF', 'HR & Payroll Staff', 'Mengelola data karyawan, jabatan, kehadiran, cuti, penilaian kinerja, dan payroll', TRUE)
ON CONFLICT (code) DO NOTHING;

INSERT INTO role_permissions (role_id, permission_id)
SELECT r.id, p.id
FROM roles r, permissions p
WHERE r.code = 'HR_STAFF'
  AND p.code IN (
      'hrm:employee:view',
      'hrm:employee:manage',
      'admin:branch:view'
  )
ON CONFLICT DO NOTHING;

-- Lengkapi izin Finance Staff agar bisa melihat pelanggan/supplier untuk AR/AP dan menutup periode
INSERT INTO role_permissions (role_id, permission_id)
SELECT r.id, p.id
FROM roles r, permissions p
WHERE r.code = 'FINANCE_STAFF'
  AND p.code IN (
      'master:customer:view',
      'master:supplier:view',
      'finance:period:close'
  )
ON CONFLICT DO NOTHING;

-- Lengkapi izin Sales Staff agar bisa melihat stok tersedia & KPI penjualan
INSERT INTO role_permissions (role_id, permission_id)
SELECT r.id, p.id
FROM roles r, permissions p
WHERE r.code = 'SALES_STAFF'
  AND p.code IN (
      'inventory:stock:view',
      'kpi:sales:view'
  )
ON CONFLICT DO NOTHING;
