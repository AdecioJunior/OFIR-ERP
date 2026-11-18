-- Recebimento imutável com movimentos individuais; entradas anteriores permanecem preservadas.
CREATE TABLE est.recebimentos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,
 numero bigint GENERATED ALWAYS AS IDENTITY UNIQUE,
 deposito_padrao_id uuid NOT NULL,fornecedor_id uuid,
 papel_fornecedor boolean NOT NULL DEFAULT true CHECK(papel_fornecedor),
 documento_referencia varchar(120) CHECK(documento_referencia IS NULL OR btrim(documento_referencia)<>''),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 operacao_id uuid NOT NULL,usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,estabelecimento_id,id),UNIQUE(empresa_id,operacao_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_padrao_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,fornecedor_id,papel_fornecedor) REFERENCES infra.parceiros(empresa_id,id,fornecedor)
);
CREATE TABLE est.recebimento_itens (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,recebimento_id uuid NOT NULL,
 sequencia integer NOT NULL CHECK(sequencia BETWEEN 1 AND 100),movimento_id uuid NOT NULL,
 tipo char(1) NOT NULL DEFAULT 'E' CHECK(tipo='E'),
 PRIMARY KEY(empresa_id,recebimento_id,sequencia),UNIQUE(empresa_id,movimento_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,recebimento_id) REFERENCES est.recebimentos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,movimento_id,tipo) REFERENCES est.movimentos(empresa_id,estabelecimento_id,id,tipo)
);
CREATE INDEX ix_recebimentos_unidade ON est.recebimentos(empresa_id,estabelecimento_id,numero DESC);
REVOKE UPDATE,DELETE,TRUNCATE ON est.recebimentos,est.recebimento_itens FROM ofir_app;
