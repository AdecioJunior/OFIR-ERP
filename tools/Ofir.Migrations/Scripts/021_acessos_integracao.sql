CREATE TABLE infra.integracao_acessos (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
 emissor varchar(300) NOT NULL CHECK(btrim(emissor)<>''),sujeito varchar(200) NOT NULL CHECK(btrim(sujeito)<>''),
 descricao varchar(120) NOT NULL CHECK(btrim(descricao)<>''),permissoes text[] NOT NULL,
 conta_versao_sessao bigint NOT NULL CHECK(conta_versao_sessao>0),ativo boolean NOT NULL DEFAULT true,
 validade_utc timestamptz NOT NULL,criada_utc timestamptz NOT NULL DEFAULT clock_timestamp(),versao bigint NOT NULL DEFAULT 1 CHECK(versao>0),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id),
 UNIQUE(empresa_id,estabelecimento_id,emissor,sujeito),
 CHECK(cardinality(permissoes)>0 AND permissoes <@ ARRAY['producao.consultar','producao.apontar']::text[])
);
REVOKE UPDATE,DELETE,TRUNCATE ON infra.integracao_acessos FROM ofir_app;
GRANT UPDATE(ativo,versao) ON infra.integracao_acessos TO ofir_app;
