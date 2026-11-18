ALTER TABLE prod.outbox ADD CONSTRAINT uq_outbox_contexto UNIQUE(empresa_id,estabelecimento_id,id);
CREATE TABLE prod.outbox_entregas (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,evento_id uuid NOT NULL,destino varchar(80) NOT NULL,
 estado char(1) NOT NULL DEFAULT 'P' CHECK(estado IN ('P','L','E','F')),
 tentativas_ciclo integer NOT NULL DEFAULT 0 CHECK(tentativas_ciclo>=0),total_tentativas integer NOT NULL DEFAULT 0 CHECK(total_tentativas>=tentativas_ciclo),
 proxima_utc timestamptz NOT NULL DEFAULT clock_timestamp(),reivindicacao_id uuid,reivindicada_ate timestamptz,
 entregue_utc timestamptz,erro_codigo varchar(60),versao bigint NOT NULL DEFAULT 1 CHECK(versao>0),
 PRIMARY KEY(empresa_id,estabelecimento_id,evento_id,destino),
 FOREIGN KEY(empresa_id,estabelecimento_id,evento_id) REFERENCES prod.outbox(empresa_id,estabelecimento_id,id),
 CHECK((estado='L' AND reivindicacao_id IS NOT NULL AND reivindicada_ate IS NOT NULL) OR (estado<>'L' AND reivindicacao_id IS NULL AND reivindicada_ate IS NULL)),
 CHECK((estado='E')=(entregue_utc IS NOT NULL))
);
CREATE INDEX ix_outbox_entrega_fila ON prod.outbox_entregas(destino,proxima_utc,evento_id) WHERE estado IN ('P','L');
CREATE TABLE prod.outbox_tentativas (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,evento_id uuid NOT NULL,destino varchar(80) NOT NULL,
 total_tentativa integer NOT NULL,tipo varchar(30) NOT NULL CHECK(tipo IN ('REIVINDICADA','RECEBIDA','FALHA','EXPIRADA','REPROCESSADA')),
 instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),codigo varchar(60),
 FOREIGN KEY(empresa_id,estabelecimento_id,evento_id,destino) REFERENCES prod.outbox_entregas(empresa_id,estabelecimento_id,evento_id,destino)
);
CREATE INDEX ix_outbox_tentativas_evento ON prod.outbox_tentativas(empresa_id,estabelecimento_id,evento_id,destino,instante_utc DESC,id);
CREATE TABLE prod.integracao_recebimentos (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,evento_id uuid NOT NULL,destino varchar(80) NOT NULL,
 hash_evento char(64) NOT NULL CHECK(hash_evento ~ '^[a-f0-9]{64}$'),recebida_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 duplicatas integer NOT NULL DEFAULT 0 CHECK(duplicatas>=0),
 PRIMARY KEY(empresa_id,estabelecimento_id,evento_id,destino),
 FOREIGN KEY(empresa_id,estabelecimento_id,evento_id,destino) REFERENCES prod.outbox_entregas(empresa_id,estabelecimento_id,evento_id,destino)
);
REVOKE UPDATE,DELETE,TRUNCATE ON prod.outbox_tentativas FROM ofir_app;
REVOKE UPDATE,DELETE,TRUNCATE ON prod.outbox_entregas,prod.integracao_recebimentos FROM ofir_app;
GRANT UPDATE(estado,tentativas_ciclo,total_tentativas,proxima_utc,reivindicacao_id,reivindicada_ate,entregue_utc,erro_codigo,versao) ON prod.outbox_entregas TO ofir_app;
GRANT UPDATE(duplicatas) ON prod.integracao_recebimentos TO ofir_app;
