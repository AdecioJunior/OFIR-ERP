ALTER TABLE infra.empresas ADD COLUMN versao bigint NOT NULL DEFAULT 1;
ALTER TABLE infra.estabelecimentos ADD COLUMN versao bigint NOT NULL DEFAULT 1;
ALTER TABLE infra.auditoria ADD COLUMN origem varchar(12) NOT NULL DEFAULT 'UI';
ALTER TABLE infra.auditoria ADD COLUMN correlacao_id uuid NOT NULL DEFAULT gen_random_uuid();
UPDATE infra.acessos SET permissoes=array_append(permissoes,'cadastros.gerir')
WHERE 'organizacao.gerir'=ANY(permissoes) AND NOT 'cadastros.gerir'=ANY(permissoes);

CREATE TABLE est.unidades (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
 codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''), nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),
 ativo boolean NOT NULL DEFAULT true, versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,codigo)
);
CREATE TABLE est.produtos (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL REFERENCES infra.empresas(id),
 codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''), nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),
 unidade_id uuid NOT NULL, controla_lote boolean NOT NULL DEFAULT false,
 ativo boolean NOT NULL DEFAULT true, versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,codigo),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE est.depositos (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, estabelecimento_id uuid NOT NULL,
 codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''), nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),
 controla_endereco boolean NOT NULL DEFAULT false, ativo boolean NOT NULL DEFAULT true, versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,estabelecimento_id,codigo),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id)
);
CREATE TABLE est.enderecos (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, deposito_id uuid NOT NULL,
 codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''), nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),
 padrao boolean NOT NULL DEFAULT false, ativo boolean NOT NULL DEFAULT true, versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,deposito_id,id), UNIQUE(empresa_id,deposito_id,codigo),
 FOREIGN KEY(empresa_id,deposito_id) REFERENCES est.depositos(empresa_id,id)
);
CREATE UNIQUE INDEX ux_endereco_padrao ON est.enderecos(empresa_id,deposito_id) WHERE padrao;
CREATE TABLE est.lotes (
 id uuid PRIMARY KEY, empresa_id uuid NOT NULL, produto_id uuid NOT NULL,
 codigo varchar(20) NOT NULL CHECK(btrim(codigo)<>''), nome varchar(120) NOT NULL CHECK(btrim(nome)<>''),
 padrao boolean NOT NULL DEFAULT false, ativo boolean NOT NULL DEFAULT true, versao bigint NOT NULL DEFAULT 1,
 UNIQUE(empresa_id,id), UNIQUE(empresa_id,produto_id,id), UNIQUE(empresa_id,produto_id,codigo),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id)
);
CREATE UNIQUE INDEX ux_lote_padrao ON est.lotes(empresa_id,produto_id) WHERE padrao;
