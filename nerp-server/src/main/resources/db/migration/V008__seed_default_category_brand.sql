-- =============================================================================
-- NERP Enterprise — V008: Default Category & Brand Seed (UX Out-of-the-Box)
-- Memastikan instalasi baru langsung memiliki minimal 1 Kategori & 1 Brand
-- sehingga pengguna bisa langsung menambahkan produk tanpa perlu setup manual.
-- =============================================================================

INSERT INTO categories (id, code, name)
VALUES ('00000000-0000-4000-e000-000000000001', 'UMUM', 'Umum')
ON CONFLICT (code) DO NOTHING;

INSERT INTO brands (id, code, name)
VALUES ('00000000-0000-4000-f000-000000000001', 'UMUM', 'Umum / Non-Merek')
ON CONFLICT (code) DO NOTHING;
