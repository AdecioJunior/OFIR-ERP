-- Trânsito é posição logística própria, nunca um depósito disponível.
CREATE TABLE est.transferencias (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL,
 origem_id uuid NOT NULL,destino_id uuid NOT NULL,
 deposito_origem_id uuid NOT NULL,endereco_origem_id uuid NOT NULL,
 deposito_destino_id uuid NOT NULL,endereco_destino_id uuid NOT NULL,
 produto_id uuid NOT NULL,lote_id uuid NOT NULL,unidade_id uuid NOT NULL,
 referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 recebida numeric(20,6) NOT NULL DEFAULT 0 CHECK(recebida>=0),
 avariada numeric(20,6) NOT NULL DEFAULT 0 CHECK(avariada>=0),
 recusada numeric(20,6) NOT NULL DEFAULT 0 CHECK(recusada>=0),
 reentregue numeric(20,6) NOT NULL DEFAULT 0 CHECK(reentregue>=0),
 retorno_recusa numeric(20,6) NOT NULL DEFAULT 0 CHECK(retorno_recusa>=0),
 retorno_avaria numeric(20,6) NOT NULL DEFAULT 0 CHECK(retorno_avaria>=0),
 retornada numeric(20,6) NOT NULL DEFAULT 0 CHECK(retornada>=0),
 liberada numeric(20,6) NOT NULL DEFAULT 0 CHECK(liberada>=0),
 liberada_retorno numeric(20,6) NOT NULL DEFAULT 0 CHECK(liberada_retorno>=0 AND liberada_retorno<=retornada),
 criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,id), CHECK(origem_id<>destino_id),
 CHECK(recebida+avariada+recusada<=quantidade+reentregue),
 CHECK(reentregue+retorno_recusa<=recusada),
 CHECK(liberada+retorno_avaria<=avariada),
 CHECK(retornada<=retorno_recusa+retorno_avaria),
 FOREIGN KEY(empresa_id,origem_id,deposito_origem_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,destino_id,deposito_destino_id) REFERENCES est.depositos(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,deposito_origem_id,endereco_origem_id) REFERENCES est.enderecos(empresa_id,deposito_id,id),
 FOREIGN KEY(empresa_id,deposito_destino_id,endereco_destino_id) REFERENCES est.enderecos(empresa_id,deposito_id,id),
 FOREIGN KEY(empresa_id,produto_id,lote_id) REFERENCES est.lotes(empresa_id,produto_id,id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE INDEX ix_transferencias_origem ON est.transferencias(empresa_id,origem_id,criada_utc DESC,id);
CREATE INDEX ix_transferencias_destino ON est.transferencias(empresa_id,destino_id,criada_utc DESC,id);
REVOKE UPDATE,DELETE,TRUNCATE ON est.transferencias FROM ofir_app;
GRANT UPDATE(recebida,avariada,recusada,reentregue,retorno_recusa,retorno_avaria,retornada,liberada,liberada_retorno) ON est.transferencias TO ofir_app;

CREATE TABLE est.transferencia_ocorrencias (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,transferencia_id uuid NOT NULL,
 tipo char(1) NOT NULL CHECK(tipo IN ('B','X','R')),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 resolvida numeric(20,6) NOT NULL DEFAULT 0 CHECK(resolvida>=0 AND resolvida<=quantidade),
 localizacao varchar(120) NOT NULL CHECK(btrim(localizacao)<>''),
 custodia varchar(20) NOT NULL CHECK(custodia IN ('ORIGEM','DESTINO','TRANSPORTADOR')),
 criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,transferencia_id,id),
 FOREIGN KEY(empresa_id,transferencia_id) REFERENCES est.transferencias(empresa_id,id)
);
REVOKE UPDATE,DELETE,TRUNCATE ON est.transferencia_ocorrencias FROM ofir_app;
GRANT UPDATE(resolvida) ON est.transferencia_ocorrencias TO ofir_app;

CREATE TABLE est.transferencia_eventos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,transferencia_id uuid NOT NULL,
 estabelecimento_id uuid NOT NULL,ocorrencia_id uuid,
 tipo varchar(24) NOT NULL CHECK(tipo IN ('Expedir','Receber','Avariar','Recusar','Reentregar','RetornarRecusa','RetornarAvaria','ReceberRetorno','LiberarAvaria','LiberarRetorno')),
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 motivo varchar(300) NOT NULL CHECK(btrim(motivo)<>''),
 localizacao varchar(120) NOT NULL,custodia varchar(20) NOT NULL CHECK(custodia IN ('ORIGEM','DESTINO','TRANSPORTADOR')),
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),operacao_id uuid NOT NULL,
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,operacao_id),
 FOREIGN KEY(empresa_id,transferencia_id) REFERENCES est.transferencias(empresa_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id),
 FOREIGN KEY(empresa_id,transferencia_id,ocorrencia_id) REFERENCES est.transferencia_ocorrencias(empresa_id,transferencia_id,id)
);
CREATE INDEX ix_transferencia_eventos ON est.transferencia_eventos(empresa_id,transferencia_id,instante_utc DESC,id);
REVOKE UPDATE,DELETE,TRUNCATE ON est.transferencia_eventos FROM ofir_app;
ALTER TABLE est.movimentos ADD COLUMN transferencia_id uuid;
ALTER TABLE est.movimentos ADD CONSTRAINT fk_movimento_transferencia FOREIGN KEY(empresa_id,transferencia_id) REFERENCES est.transferencias(empresa_id,id);
ALTER TABLE est.movimentos ADD CONSTRAINT ck_movimento_logistico CHECK(transferencia_id IS NULL OR (reserva_id IS NULL AND movimento_origem_id IS NULL));
