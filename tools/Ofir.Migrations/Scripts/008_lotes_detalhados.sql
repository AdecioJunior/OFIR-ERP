ALTER TABLE est.lotes
 ADD COLUMN fabricacao date,
 ADD COLUMN validade date,
 ADD COLUMN lote_fabricante varchar(80),
 ADD COLUMN fabricante varchar(120),
 ADD COLUMN observacoes varchar(1000),
 ADD COLUMN situacao_qualidade char(1) NOT NULL DEFAULT 'L' CHECK(situacao_qualidade IN ('L','Q','B','R')),
 ADD CONSTRAINT ck_lote_datas CHECK(fabricacao IS NULL OR validade IS NULL OR fabricacao<=validade),
 ADD CONSTRAINT ck_lote_padrao_metadados CHECK(NOT padrao OR
  (fabricacao IS NULL AND validade IS NULL AND lote_fabricante IS NULL AND fabricante IS NULL AND observacoes IS NULL AND situacao_qualidade='L'));

CREATE TABLE est.lote_qualidade_eventos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,lote_id uuid NOT NULL,
 estabelecimento_id uuid NOT NULL,usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
 anterior char(1) NOT NULL CHECK(anterior IN ('L','Q','B','R')),
 nova char(1) NOT NULL CHECK(nova IN ('L','Q','B','R')),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 versao_lote bigint NOT NULL CHECK(versao_lote>1),operacao_id uuid NOT NULL,
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,operacao_id),
 FOREIGN KEY(empresa_id,lote_id) REFERENCES est.lotes(empresa_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id)
);
CREATE INDEX ix_lote_qualidade_historico ON est.lote_qualidade_eventos(empresa_id,lote_id,instante_utc DESC,id DESC);
REVOKE UPDATE,DELETE,TRUNCATE ON est.lote_qualidade_eventos FROM ofir_app;
