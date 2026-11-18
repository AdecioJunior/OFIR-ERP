CREATE TABLE infra.politicas_privacidade (
    id uuid PRIMARY KEY,
    empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
    categoria varchar(20) NOT NULL CHECK (categoria IN ('CONTAS','PARCEIROS','OPERACOES','AUDITORIA','LOGS','BACKUPS')),
    responsavel_id uuid NOT NULL REFERENCES infra.usuarios(id),
    finalidade varchar(500) NOT NULL DEFAULT '',
    fundamento varchar(500) NOT NULL DEFAULT '',
    inicio_contagem varchar(300) NOT NULL DEFAULT '',
    prazo_dias integer CHECK (prazo_dias>0),
    criterio varchar(500) NOT NULL DEFAULT '',
    destinacao varchar(20) NOT NULL DEFAULT 'AVALIAR' CHECK (destinacao IN ('AVALIAR','ELIMINAR','ANONIMIZAR','RESTRINGIR')),
    referencia_cliente varchar(300) NOT NULL DEFAULT '',
    validada boolean NOT NULL DEFAULT false,
    atualizada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
    versao bigint NOT NULL DEFAULT 1 CHECK (versao>0),
    UNIQUE (empresa_id,categoria),
    UNIQUE (empresa_id,id),
    CHECK (NOT validada OR (btrim(finalidade)<>'' AND btrim(fundamento)<>'' AND btrim(inicio_contagem)<>''
        AND (prazo_dias IS NOT NULL OR btrim(criterio)<>'') AND btrim(referencia_cliente)<>''))
);
CREATE TABLE infra.politicas_privacidade_historico (
    id uuid PRIMARY KEY,
    empresa_id uuid NOT NULL,
    politica_id uuid NOT NULL,
    versao bigint NOT NULL CHECK (versao>0),
    executor_id uuid NOT NULL REFERENCES infra.usuarios(id),
    instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
    definicao jsonb NOT NULL,
    UNIQUE (empresa_id,politica_id,versao),
    FOREIGN KEY (empresa_id,politica_id) REFERENCES infra.politicas_privacidade(empresa_id,id)
);
REVOKE DELETE, TRUNCATE ON infra.politicas_privacidade FROM ofir_app;
REVOKE UPDATE, DELETE, TRUNCATE ON infra.politicas_privacidade_historico FROM ofir_app;
-- Permissão nova é atribuída explicitamente; a migration não promove contas.
