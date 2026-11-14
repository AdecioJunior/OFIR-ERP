CREATE SCHEMA infra;
CREATE SCHEMA prod;
CREATE SCHEMA est;
CREATE SCHEMA qual;
CREATE SCHEMA compras;
CREATE SCHEMA fin;

-- A conta de execução acessa os schemas, mas não cria objetos.
GRANT USAGE ON SCHEMA infra, prod, est, qual, compras, fin TO ofir_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA infra, prod, est, qual, compras, fin
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO ofir_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA infra, prod, est, qual, compras, fin
    GRANT USAGE, SELECT ON SEQUENCES TO ofir_app;
-- Tabelas de auditoria futuras revogarão UPDATE/DELETE explicitamente.
