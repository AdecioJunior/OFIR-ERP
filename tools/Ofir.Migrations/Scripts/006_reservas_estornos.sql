CREATE TABLE est.reservas (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,
 deposito_id uuid NOT NULL,produto_id uuid NOT NULL,lote_id uuid NOT NULL,endereco_id uuid NOT NULL,
 titular_id uuid NOT NULL REFERENCES infra.usuarios(id),
 referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 consumida numeric(20,6) NOT NULL DEFAULT 0 CHECK(consumida>=0),
 liberada numeric(20,6) NOT NULL DEFAULT 0 CHECK(liberada>=0),
 criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 CHECK(consumida+liberada<=quantidade),
 UNIQUE(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,deposito_id,produto_id,lote_id,endereco_id)
  REFERENCES est.saldos_estoque(empresa_id,deposito_id,produto_id,lote_id,endereco_id)
);
CREATE INDEX ix_reservas_titular ON est.reservas(empresa_id,estabelecimento_id,titular_id,criada_utc DESC,id DESC);
REVOKE UPDATE,DELETE,TRUNCATE ON est.reservas FROM ofir_app;
GRANT UPDATE(consumida,liberada) ON est.reservas TO ofir_app;

ALTER TABLE est.movimentos ADD COLUMN movimento_origem_id uuid;
ALTER TABLE est.movimentos ADD COLUMN reserva_id uuid;
ALTER TABLE est.movimentos ADD CONSTRAINT uq_movimento_posicao UNIQUE(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,id);
ALTER TABLE est.movimentos ADD CONSTRAINT uq_movimento_quantidade UNIQUE(empresa_id,estabelecimento_id,id,quantidade);
ALTER TABLE est.movimentos ADD CONSTRAINT fk_movimento_origem FOREIGN KEY
 (empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,movimento_origem_id)
 REFERENCES est.movimentos(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,id);
ALTER TABLE est.movimentos ADD CONSTRAINT ck_movimento_origem CHECK(movimento_origem_id IS NULL OR movimento_origem_id<>id);
ALTER TABLE est.movimentos ADD CONSTRAINT fk_movimento_reserva FOREIGN KEY
 (empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,reserva_id)
 REFERENCES est.reservas(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,id);
CREATE INDEX ix_movimentos_origem ON est.movimentos(empresa_id,movimento_origem_id) WHERE movimento_origem_id IS NOT NULL;

-- Controle mutável separado: o movimento original continua imutável para a aplicação.
CREATE TABLE est.controles_estorno (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,movimento_id uuid NOT NULL,
 quantidade_original numeric(20,6) NOT NULL,
 quantidade_estornada numeric(20,6) NOT NULL DEFAULT 0,
 PRIMARY KEY(empresa_id,movimento_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,movimento_id,quantidade_original)
  REFERENCES est.movimentos(empresa_id,estabelecimento_id,id,quantidade),
 CHECK(quantidade_estornada>=0 AND quantidade_estornada<=quantidade_original)
);
REVOKE UPDATE,DELETE,TRUNCATE ON est.controles_estorno FROM ofir_app;
GRANT UPDATE(quantidade_estornada) ON est.controles_estorno TO ofir_app;

CREATE TABLE est.reserva_eventos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,
 deposito_id uuid NOT NULL,produto_id uuid NOT NULL,lote_id uuid NOT NULL,endereco_id uuid NOT NULL,
 reserva_id uuid NOT NULL,tipo char(1) NOT NULL CHECK(tipo IN ('R','L','C','E')),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),operacao_id uuid NOT NULL,
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,operacao_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,reserva_id)
  REFERENCES est.reservas(empresa_id,estabelecimento_id,deposito_id,produto_id,lote_id,endereco_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON est.reserva_eventos FROM ofir_app;
