-- A unidade é validada também pelo banco; saldo em trânsito terá estrutura própria.
ALTER TABLE est.depositos ADD CONSTRAINT uq_deposito_estabelecimento UNIQUE(empresa_id,estabelecimento_id,id);

CREATE TABLE est.saldos_estoque (
 empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL,
 deposito_id uuid NOT NULL, produto_id uuid NOT NULL, lote_id uuid NOT NULL, endereco_id uuid NOT NULL,
 saldo_atual numeric(20,6) NOT NULL DEFAULT 0,
 saldo_reservado numeric(20,6) NOT NULL DEFAULT 0,
 saldo_bloqueado numeric(20,6) NOT NULL DEFAULT 0,
 ultima_movimentacao_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 PRIMARY KEY(empresa_id,deposito_id,produto_id,lote_id,endereco_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),
 FOREIGN KEY(empresa_id,produto_id,lote_id) REFERENCES est.lotes(empresa_id,produto_id,id),
 FOREIGN KEY(empresa_id,deposito_id,endereco_id) REFERENCES est.enderecos(empresa_id,deposito_id,id),
 CHECK(saldo_atual>=0), CHECK(saldo_reservado>=0), CHECK(saldo_bloqueado>=0),
 CHECK(saldo_reservado+saldo_bloqueado<=saldo_atual)
);
CREATE INDEX ix_saldos_unidade ON est.saldos_estoque(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id);

CREATE TABLE est.movimentos (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL,
 deposito_id uuid NOT NULL, produto_id uuid NOT NULL, lote_id uuid NOT NULL, endereco_id uuid NOT NULL,
 tipo char(1) NOT NULL CHECK(tipo IN ('E','S')),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 unidade_id uuid NOT NULL, fator_conversao numeric(20,6) NOT NULL DEFAULT 1 CHECK(fator_conversao=1),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 operacao_id uuid NOT NULL, usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,operacao_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,deposito_id,produto_id,lote_id,endereco_id)
   REFERENCES est.saldos_estoque(empresa_id,deposito_id,produto_id,lote_id,endereco_id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE INDEX ix_movimentos_extrato ON est.movimentos(empresa_id,estabelecimento_id,instante_utc DESC,id DESC);
REVOKE UPDATE,DELETE,TRUNCATE ON est.movimentos FROM ofir_app;

CREATE TABLE infra.operacoes_idempotentes (
 empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
 tipo_operacao varchar(80) NOT NULL,
 operacao_id uuid NOT NULL,
 estabelecimento_id uuid NOT NULL,
 hash_comando char(64) NOT NULL CHECK(hash_comando ~ '^[a-f0-9]{64}$'),
 resultado_id uuid NOT NULL,
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 PRIMARY KEY(empresa_id,tipo_operacao,operacao_id),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON infra.operacoes_idempotentes FROM ofir_app;
