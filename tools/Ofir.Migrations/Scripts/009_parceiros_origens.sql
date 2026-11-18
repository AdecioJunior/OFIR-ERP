CREATE TABLE infra.parceiros (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
 codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''),
 nome varchar(150) NOT NULL CHECK(btrim(nome)<>''),nome_fantasia varchar(150),
 fornecedor boolean NOT NULL DEFAULT true,fabricante boolean NOT NULL DEFAULT false,
 ativo boolean NOT NULL DEFAULT true,versao bigint NOT NULL DEFAULT 1 CHECK(versao>0),
 CHECK(fornecedor OR fabricante),UNIQUE(empresa_id,id),UNIQUE(empresa_id,codigo),
 UNIQUE(empresa_id,id,fornecedor),UNIQUE(empresa_id,id,fabricante)
);
CREATE INDEX ix_parceiros_nome ON infra.parceiros(empresa_id,nome,id);
REVOKE DELETE,TRUNCATE ON infra.parceiros FROM ofir_app;

-- O texto anterior permanece para conferência/migração explícita, sem gerar parceiros fictícios.
ALTER TABLE est.lotes ADD COLUMN fabricante_id uuid;
ALTER TABLE est.lotes ADD COLUMN papel_fabricante boolean NOT NULL DEFAULT true CHECK(papel_fabricante);
ALTER TABLE est.lotes ADD CONSTRAINT fk_lote_fabricante FOREIGN KEY(empresa_id,fabricante_id,papel_fabricante)
 REFERENCES infra.parceiros(empresa_id,id,fabricante);
ALTER TABLE est.lotes ADD CONSTRAINT ck_lote_padrao_fabricante CHECK(NOT padrao OR fabricante_id IS NULL);

ALTER TABLE est.movimentos ADD CONSTRAINT uq_movimento_tipo UNIQUE(empresa_id,estabelecimento_id,id,tipo);
CREATE TABLE est.entrada_origens (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,movimento_id uuid NOT NULL,
 tipo char(1) NOT NULL DEFAULT 'E' CHECK(tipo='E'),
 fornecedor_id uuid,papel_fornecedor boolean NOT NULL DEFAULT true CHECK(papel_fornecedor),
 documento_referencia varchar(120) CHECK(documento_referencia IS NULL OR btrim(documento_referencia)<>''),
 PRIMARY KEY(empresa_id,movimento_id),CHECK(fornecedor_id IS NOT NULL OR documento_referencia IS NOT NULL),
 FOREIGN KEY(empresa_id,estabelecimento_id,movimento_id,tipo) REFERENCES est.movimentos(empresa_id,estabelecimento_id,id,tipo),
 FOREIGN KEY(empresa_id,fornecedor_id,papel_fornecedor) REFERENCES infra.parceiros(empresa_id,id,fornecedor)
);
CREATE INDEX ix_entrada_origens_fornecedor ON est.entrada_origens(empresa_id,estabelecimento_id,fornecedor_id,movimento_id);
REVOKE UPDATE,DELETE,TRUNCATE ON est.entrada_origens FROM ofir_app;
