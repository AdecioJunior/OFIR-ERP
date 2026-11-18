ALTER TABLE infra.usuarios ADD COLUMN trocar_senha boolean NOT NULL DEFAULT false;
ALTER TABLE infra.usuarios ADD COLUMN versao_sessao bigint NOT NULL DEFAULT 1;
ALTER TABLE infra.acessos ADD COLUMN versao bigint NOT NULL DEFAULT 1;
GRANT INSERT ON infra.usuarios TO ofir_app;
GRANT UPDATE (trocar_senha, versao_sessao) ON infra.usuarios TO ofir_app;
-- Nenhuma permissão administrativa é concedida implicitamente pela migration.
