ALTER TABLE infra.empresas ADD COLUMN nome_fantasia varchar(120);
ALTER TABLE infra.estabelecimentos
 ADD COLUMN cnpj varchar(14) CHECK(cnpj IS NULL OR cnpj ~ '^[A-Z0-9]{12}[0-9]{2}$'),
 ADD COLUMN inscricao_estadual varchar(30),
 ADD COLUMN logradouro varchar(160), ADD COLUMN numero varchar(20),
 ADD COLUMN complemento varchar(80), ADD COLUMN bairro varchar(80),
 ADD COLUMN cidade varchar(80), ADD COLUMN uf varchar(2),
 ADD COLUMN cep varchar(8) CHECK(cep IS NULL OR cep ~ '^[0-9]{8}$'),
 ADD COLUMN email_comercial varchar(160), ADD COLUMN telefone_comercial varchar(30);
CREATE UNIQUE INDEX estabelecimentos_cnpj_empresa ON infra.estabelecimentos(empresa_id,cnpj) WHERE cnpj IS NOT NULL;
-- Campos opcionais: não inferir dados reais, conceder acessos ou reescrever aprovações.
