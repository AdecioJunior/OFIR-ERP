CREATE TABLE infra.empresas (
    id uuid PRIMARY KEY,
    codigo varchar(20) NOT NULL UNIQUE CHECK (btrim(codigo) <> ''),
    nome varchar(120) NOT NULL CHECK (btrim(nome) <> ''),
    ativo boolean NOT NULL DEFAULT true
);
CREATE TABLE infra.estabelecimentos (
    id uuid PRIMARY KEY,
    empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
    codigo varchar(20) NOT NULL CHECK (btrim(codigo) <> ''),
    nome varchar(120) NOT NULL CHECK (btrim(nome) <> ''),
    tipo char(1) NOT NULL CHECK (tipo IN ('M', 'F')),
    matriz_id uuid,
    matriz_tipo char(1) GENERATED ALWAYS AS (CASE WHEN tipo = 'F' THEN 'M'::char(1) END) STORED,
    ativo boolean NOT NULL DEFAULT true,
    UNIQUE (empresa_id, codigo),
    UNIQUE (empresa_id, id),
    UNIQUE (empresa_id, id, tipo),
    CHECK ((tipo = 'M' AND matriz_id IS NULL) OR (tipo = 'F' AND matriz_id IS NOT NULL)),
    FOREIGN KEY (empresa_id, matriz_id, matriz_tipo) REFERENCES infra.estabelecimentos(empresa_id, id, tipo)
);
CREATE UNIQUE INDEX ux_uma_matriz_por_empresa ON infra.estabelecimentos(empresa_id) WHERE tipo = 'M';

CREATE TABLE infra.usuarios (
    id uuid PRIMARY KEY,
    login varchar(80) NOT NULL UNIQUE CHECK (btrim(login) <> ''),
    nome varchar(120) NOT NULL,
    senha_hash text NOT NULL,
    ativo boolean NOT NULL DEFAULT true,
    falhas integer NOT NULL DEFAULT 0 CHECK (falhas >= 0),
    bloqueado_ate timestamptz
);
CREATE TABLE infra.acessos (
    usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
    empresa_id uuid NOT NULL,
    estabelecimento_id uuid NOT NULL,
    permissoes text[] NOT NULL DEFAULT '{}',
    PRIMARY KEY (usuario_id, empresa_id, estabelecimento_id),
    FOREIGN KEY (empresa_id, estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id, id)
);
CREATE TABLE infra.auditoria (
    id uuid PRIMARY KEY,
    empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
    estabelecimento_id uuid NOT NULL,
    usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),
    operacao varchar(80) NOT NULL,
    instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
    dados jsonb NOT NULL,
    FOREIGN KEY (empresa_id, estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id, id)
);
REVOKE UPDATE, DELETE, TRUNCATE ON infra.auditoria FROM ofir_app;
-- A autenticação atualiza apenas o hash revalidado e as contagens de bloqueio.
REVOKE ALL ON infra.usuarios FROM ofir_app;
GRANT SELECT ON infra.usuarios TO ofir_app;
GRANT UPDATE (senha_hash, falhas, bloqueado_ate) ON infra.usuarios TO ofir_app;
