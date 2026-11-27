CREATE TABLE compras.requisicoes (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,
 numero bigint GENERATED ALWAYS AS IDENTITY UNIQUE,referencia varchar(80) NOT NULL CHECK(btrim(referencia)<>''),
 necessaria date NOT NULL,justificativa varchar(300) NOT NULL CHECK(btrim(justificativa)<>''),
 solicitante_id uuid NOT NULL REFERENCES infra.usuarios(id),cancelada boolean NOT NULL DEFAULT false,
 versao bigint NOT NULL DEFAULT 1 CHECK(versao>0),criado_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 UNIQUE(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id) REFERENCES infra.estabelecimentos(empresa_id,id)
);
CREATE INDEX ix_requisicao_consulta ON compras.requisicoes(empresa_id,estabelecimento_id,numero DESC);
CREATE TABLE compras.requisicao_itens (
 id uuid PRIMARY KEY,empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,requisicao_id uuid NOT NULL,
 sequencia integer NOT NULL CHECK(sequencia BETWEEN 1 AND 100),produto_id uuid NOT NULL,unidade_id uuid NOT NULL,
 quantidade numeric(20,6) NOT NULL CHECK(quantidade>0),
 UNIQUE(empresa_id,requisicao_id,sequencia),
 FOREIGN KEY(empresa_id,estabelecimento_id,requisicao_id) REFERENCES compras.requisicoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,produto_id) REFERENCES est.produtos(empresa_id,id),
 FOREIGN KEY(empresa_id,unidade_id) REFERENCES est.unidades(empresa_id,id)
);
CREATE TABLE compras.requisicao_pedidos (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,requisicao_id uuid NOT NULL,pedido_id uuid NOT NULL,
 PRIMARY KEY(empresa_id,requisicao_id),UNIQUE(empresa_id,pedido_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,requisicao_id) REFERENCES compras.requisicoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.requisicao_historico (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,requisicao_id uuid NOT NULL,versao bigint NOT NULL,
 usuario_id uuid NOT NULL REFERENCES infra.usuarios(id),instante_utc timestamptz NOT NULL DEFAULT clock_timestamp(),
 evento varchar(30) NOT NULL CHECK(evento IN ('Criada','Alterada','Cancelada','Pedido gerado')),motivo varchar(300),dados jsonb NOT NULL,
 PRIMARY KEY(empresa_id,requisicao_id,versao),
 FOREIGN KEY(empresa_id,estabelecimento_id,requisicao_id) REFERENCES compras.requisicoes(empresa_id,estabelecimento_id,id)
);
CREATE TABLE compras.requisicao_resultados (
 empresa_id uuid NOT NULL,estabelecimento_id uuid NOT NULL,resultado_id uuid NOT NULL,requisicao_id uuid NOT NULL,pedido_id uuid,
 PRIMARY KEY(empresa_id,resultado_id),
 FOREIGN KEY(empresa_id,estabelecimento_id,requisicao_id) REFERENCES compras.requisicoes(empresa_id,estabelecimento_id,id),
 FOREIGN KEY(empresa_id,estabelecimento_id,pedido_id) REFERENCES compras.pedidos(empresa_id,estabelecimento_id,id)
);
REVOKE DELETE,TRUNCATE ON compras.requisicoes FROM ofir_app;
REVOKE TRUNCATE ON compras.requisicao_itens FROM ofir_app;
REVOKE UPDATE,DELETE,TRUNCATE ON compras.requisicao_pedidos,compras.requisicao_historico,compras.requisicao_resultados FROM ofir_app;
